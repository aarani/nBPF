using System.Text;
using Nbpf.Core.Native;

namespace Nbpf.Core;

public sealed partial class BpfLink
{
    private const int InvalidArgument = 22;

    /// <summary>What the kernel says of this link (Linux 5.8).</summary>
    public BpfLinkInfo GetInfo() => Describe(Handle);

    /// <summary>The ids of the links there are now, of anyone (needs CAP_SYS_ADMIN, Linux 5.8).</summary>
    public static IReadOnlyList<uint> ListIds() => KernelObjects.ListIds(KernelObjects.Links);

    /// <summary>What the kernel says of every link there is now, of anyone, in the order of their ids (needs CAP_SYS_ADMIN, Linux 5.8).</summary>
    public static IReadOnlyList<BpfLinkInfo> List() => KernelObjects.List(KernelObjects.Links, () => new BpfLinkHandle(), Describe);

    /// <summary>Opens the link with id <paramref name="id"/> (needs CAP_SYS_ADMIN, Linux 5.8).</summary>
    public static BpfLink OpenById(uint id) => new(KernelObjects.Open(KernelObjects.Links, id, new BpfLinkHandle()));

    /// <summary>What the link is, asked twice where its description has a name or a list whose length the first answer gives.</summary>
    internal static unsafe BpfLinkInfo Describe(BpfLinkHandle handle)
    {
        var info = new KernelLinkInfo();
        int result = BpfSyscall.TryGetInfo(handle, new Span<byte>(&info, sizeof(KernelLinkInfo)), out int filled);
        if (result == -InvalidArgument)
            throw new BpfFeatureUnsupportedException("bpf_link information (BPF_OBJ_GET_INFO_BY_FD on a link)", "5.8", -result);
        if (result < 0)
            throw BpfSyscall.TranslateError(-result, "BPF_OBJ_GET_INFO_BY_FD");

        var type = (BpfLinkType)info.Type;
        uint id = info.Id, programId = info.ProgId;
        switch (type)
        {
            case BpfLinkType.Tcx:
                return new BpfLinkInfo { Id = id, Type = type, ProgramId = programId, AttachType = (BpfAttachType)info.Tcx.AttachType, InterfaceIndex = (int)info.Tcx.Ifindex };
            case BpfLinkType.Netkit:
                return new BpfLinkInfo { Id = id, Type = type, ProgramId = programId, AttachType = (BpfAttachType)info.Netkit.AttachType, InterfaceIndex = (int)info.Netkit.Ifindex };
            case BpfLinkType.Xdp:
                return new BpfLinkInfo { Id = id, Type = type, ProgramId = programId, AttachType = BpfAttachType.Xdp, InterfaceIndex = (int)info.Xdp.Ifindex };
            case BpfLinkType.Cgroup:
                return new BpfCgroupLinkInfo { Id = id, Type = type, ProgramId = programId, AttachType = (BpfAttachType)info.Cgroup.AttachType, CgroupId = info.Cgroup.CgroupId };
            case BpfLinkType.Netns:
                return new BpfNetnsLinkInfo { Id = id, Type = type, ProgramId = programId, AttachType = (BpfAttachType)info.Netns.AttachType, NetnsInode = info.Netns.NetnsIno };
            case BpfLinkType.Tracing:
                return new BpfTracingLinkInfo
                {
                    Id = id, Type = type, ProgramId = programId, AttachType = (BpfAttachType)info.Tracing.AttachType,
                    TargetObjectId = info.Tracing.TargetObjId, TargetBtfId = info.Tracing.TargetBtfId, Cookie = info.Tracing.Cookie,
                };
            case BpfLinkType.StructOps:
                return new BpfStructOpsLinkInfo { Id = id, Type = type, ProgramId = programId, AttachType = BpfAttachType.StructOps, MapId = info.StructOps.MapId };
            case BpfLinkType.Sockmap:
                return new BpfSockMapLinkInfo { Id = id, Type = type, ProgramId = programId, AttachType = (BpfAttachType)info.Sockmap.AttachType, MapId = info.Sockmap.MapId };
            case BpfLinkType.Netfilter:
                return new BpfNetfilterLinkInfo
                {
                    Id = id, Type = type, ProgramId = programId, AttachType = BpfAttachType.Netfilter,
                    Family = (NetfilterFamily)info.Netfilter.Pf, Hook = (NetfilterHook)info.Netfilter.Hooknum,
                    Priority = info.Netfilter.Priority, Flags = info.Netfilter.Flags,
                };
            case BpfLinkType.RawTracepoint:
                {
                    var buffer = new byte[info.RawTracepoint.TpNameLen];
                    fixed (byte* name = buffer)
                    {
                        if (buffer.Length > 0)
                        {
                            var request = new KernelLinkInfo { RawTracepoint = { TpName = (ulong)name, TpNameLen = (uint)buffer.Length } };
                            KernelObjects.ReadInfoInto(handle, ref request, filled);
                        }
                    }

                    return new BpfRawTracepointLinkInfo { Id = id, Type = type, ProgramId = programId, TracepointName = ObjectInfo.Name(buffer), Cookie = info.RawTracepoint.Cookie };
                }
            case BpfLinkType.Iter:
                return DescribeIterator(handle, info, filled);
            case BpfLinkType.KprobeMulti:
                return DescribeKprobeMulti(handle, info, filled);
            case BpfLinkType.UprobeMulti:
                return DescribeUprobeMulti(handle, info, filled);
            case BpfLinkType.PerfEvent:
                return DescribePerfEvent(handle, info, filled);
            default:
                return new BpfLinkInfo { Id = id, Type = type, ProgramId = programId };
        }
    }

    private static unsafe BpfIteratorLinkInfo DescribeIterator(BpfLinkHandle handle, KernelLinkInfo info, int filled)
    {
        var buffer = new byte[info.Iter.TargetNameLen];
        // The fields the target fills come with the name: asking for them again keeps one request.
        var request = new KernelLinkInfo();
        fixed (byte* name = buffer)
        {
            if (buffer.Length > 0)
            {
                request.Iter.TargetName = (ulong)name;
                request.Iter.TargetNameLen = (uint)buffer.Length;
                KernelObjects.ReadInfoInto(handle, ref request, filled);
            }
        }

        var target = ObjectInfo.Name(buffer);
        var described = new BpfIteratorLinkInfo { Id = info.Id, Type = BpfLinkType.Iter, ProgramId = info.ProgId, TargetName = target };
        return target switch
        {
            "bpf_map_elem" or "bpf_sk_storage_map" or "sockmap" => described with { MapId = request.Iter.Map.MapId },
            "cgroup" => described with { CgroupId = request.Iter.Cgroup.CgroupId, Order = (CgroupIteratorOrder)request.Iter.Cgroup.Order },
            "task" or "task_file" or "task_vma" => described with { ThreadId = request.Iter.Task.Tid, ProcessId = request.Iter.Task.Pid },
            _ => described,
        };
    }

    private static unsafe BpfKprobeMultiLinkInfo DescribeKprobeMulti(BpfLinkHandle handle, KernelLinkInfo info, int filled)
    {
        var addresses = new ulong[info.KprobeMulti.Count];
        var cookies = new ulong[addresses.Length];
        if (addresses.Length > 0)
        {
            fixed (ulong* into = addresses)
            fixed (ulong* cookiesInto = cookies)
            {
                var request = new KernelLinkInfo { KprobeMulti = { Addrs = (ulong)into, Cookies = (ulong)cookiesInto, Count = (uint)addresses.Length } };
                KernelObjects.ReadInfoInto(handle, ref request, filled);
            }
        }

        return new BpfKprobeMultiLinkInfo
        {
            Id = info.Id, Type = BpfLinkType.KprobeMulti, ProgramId = info.ProgId,
            Count = info.KprobeMulti.Count, Flags = info.KprobeMulti.Flags, Missed = info.KprobeMulti.Missed,
            Addresses = addresses, Cookies = cookies,
        };
    }

    private static unsafe BpfUprobeMultiLinkInfo DescribeUprobeMulti(BpfLinkHandle handle, KernelLinkInfo info, int filled)
    {
        int count = (int)info.UprobeMulti.Count;
        var path = new byte[info.UprobeMulti.PathSize];
        var offsets = new ulong[count];
        var counters = new ulong[count];
        var cookies = new ulong[count];
        fixed (byte* pathInto = path)
        fixed (ulong* offsetsInto = offsets)
        fixed (ulong* countersInto = counters)
        fixed (ulong* cookiesInto = cookies)
        {
            var request = new KernelLinkInfo
            {
                UprobeMulti =
                {
                    Path = (ulong)pathInto, PathSize = (uint)path.Length, Offsets = (ulong)offsetsInto, RefCtrOffsets = (ulong)countersInto,
                    Cookies = (ulong)cookiesInto, Count = (uint)count,
                },
            };
            if (path.Length > 0 || count > 0)
                KernelObjects.ReadInfoInto(handle, ref request, filled);
        }

        return new BpfUprobeMultiLinkInfo
        {
            Id = info.Id, Type = BpfLinkType.UprobeMulti, ProgramId = info.ProgId, Path = ObjectInfo.Name(path),
            Flags = info.UprobeMulti.Flags, ProcessId = (int)info.UprobeMulti.Pid, Offsets = offsets, ReferenceCounterOffsets = counters, Cookies = cookies,
        };
    }

    private static unsafe BpfPerfEventLinkInfo DescribePerfEvent(BpfLinkHandle handle, KernelLinkInfo info, int filled)
    {
        var event_ = info.PerfEvent;
        var kind = (BpfLinkPerfEventKind)event_.Type;
        var described = new BpfPerfEventLinkInfo { Id = info.Id, Type = BpfLinkType.PerfEvent, ProgramId = info.ProgId };
        if (kind == BpfLinkPerfEventKind.Unspec)
            return described;
        described = described with { Kind = kind };

        var request = new KernelLinkInfo { PerfEvent = { Type = event_.Type } };
        uint length = kind switch
        {
            BpfLinkPerfEventKind.Kprobe or BpfLinkPerfEventKind.Kretprobe => event_.Kprobe.NameLen,
            BpfLinkPerfEventKind.Uprobe or BpfLinkPerfEventKind.Uretprobe => event_.Uprobe.NameLen,
            BpfLinkPerfEventKind.Tracepoint => event_.Tracepoint.NameLen,
            _ => 0,
        };
        var buffer = new byte[length];
        fixed (byte* name = buffer)
        {
            if (buffer.Length > 0)
            {
                switch (kind)
                {
                    case BpfLinkPerfEventKind.Kprobe or BpfLinkPerfEventKind.Kretprobe:
                        request.PerfEvent.Kprobe.FuncName = (ulong)name;
                        request.PerfEvent.Kprobe.NameLen = length;
                        break;
                    case BpfLinkPerfEventKind.Uprobe or BpfLinkPerfEventKind.Uretprobe:
                        request.PerfEvent.Uprobe.FileName = (ulong)name;
                        request.PerfEvent.Uprobe.NameLen = length;
                        break;
                    default:
                        request.PerfEvent.Tracepoint.TpName = (ulong)name;
                        request.PerfEvent.Tracepoint.NameLen = length;
                        break;
                }

                KernelObjects.ReadInfoInto(handle, ref request, filled);
            }
        }

        var text = ObjectInfo.Name(buffer);
        return kind switch
        {
            BpfLinkPerfEventKind.Kprobe or BpfLinkPerfEventKind.Kretprobe => described with
            {
                Name = text, Offset = event_.Kprobe.Offset, Address = event_.Kprobe.Addr, Cookie = event_.Kprobe.Cookie,
            },
            BpfLinkPerfEventKind.Uprobe or BpfLinkPerfEventKind.Uretprobe => described with
            {
                Name = text, Offset = event_.Uprobe.Offset, ReferenceCounterOffset = event_.Uprobe.RefCtrOffset, Cookie = event_.Uprobe.Cookie,
            },
            BpfLinkPerfEventKind.Tracepoint => described with { Name = text, Cookie = event_.Tracepoint.Cookie },
            BpfLinkPerfEventKind.Event => described with { EventType = event_.Event.Type, EventConfig = event_.Event.Config, Cookie = event_.Event.Cookie },
            _ => described,
        };
    }

    /// <summary>The link's type, id and program, or null on a kernel that pins links (5.7) and cannot yet describe them.</summary>
    private static unsafe (BpfLinkType Type, uint Id, uint ProgramId)? TryReadBasic(BpfLinkHandle handle)
    {
        var info = new KernelLinkInfo();
        if (BpfSyscall.TryGetInfo(handle, new Span<byte>(&info, sizeof(KernelLinkInfo)), out _) < 0)
            return null;
        return ((BpfLinkType)info.Type, info.Id, info.ProgId);
    }
}
