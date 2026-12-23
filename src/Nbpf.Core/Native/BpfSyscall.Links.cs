using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

/// <summary>Attr for BPF_LINK_UPDATE.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LinkUpdateAttr
{
    public uint LinkFd;
    public uint NewProgFd;
    public uint Flags;      // BPF_F_REPLACE: only if OldProgFd is what the link runs
    public uint OldProgFd;
}

/// <summary>Attr for BPF_PROG_ATTACH with BPF_F_REPLACE (5.6).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ProgReplaceAttr
{
    public uint TargetFd;
    public uint AttachBpfFd;
    public uint AttachType;
    public uint AttachFlags;
    public uint ReplaceBpfFd;
}

/// <summary>Attr for BPF_LINK_CREATE on a perf event with a cookie (5.15).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PerfLinkCreateAttr
{
    public uint ProgFd;
    public uint TargetFd;
    public uint AttachType;
    public uint Flags;
    public ulong BpfCookie;
}

/// <summary>Attr for BPF_LINK_CREATE of a kprobe_multi link (5.18).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct KprobeMultiLinkAttr
{
    public uint ProgFd;
    public uint TargetFd;
    public uint AttachType;
    public uint Flags;
    public uint MultiFlags; // BPF_F_KPROBE_MULTI_RETURN
    public uint Count;
    public ulong Symbols;   // user-space array of pointers to names
    public ulong Addresses;
    public ulong Cookies;
}

/// <summary>Attr for BPF_LINK_CREATE of a uprobe_multi link (6.6).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UprobeMultiLinkAttr
{
    public uint ProgFd;
    public uint TargetFd;
    public uint AttachType;
    public uint Flags;
    public ulong Path;
    public ulong Offsets;
    public ulong RefCtrOffsets;
    public ulong Cookies;
    public uint Count;
    public uint MultiFlags; // BPF_F_UPROBE_MULTI_RETURN
    public uint Pid;
}

internal static unsafe partial class BpfSyscall
{
    private const uint ReturnProbeFlag = 1; // BPF_F_KPROBE_MULTI_RETURN and BPF_F_UPROBE_MULTI_RETURN
    private const uint ReplaceFlag = 1u << 2; // BPF_F_REPLACE

    /// <summary>BPF_LINK_UPDATE, replacing whatever the link runs, or only <paramref name="expected"/>: 0, or the negated errno.</summary>
    internal static int TryLinkUpdate(BpfLinkHandle link, BpfProgHandle program, BpfProgHandle? expected)
    {
        var attr = new LinkUpdateAttr
        {
            LinkFd = (uint)link.Fd,
            NewProgFd = (uint)program.Fd,
            Flags = expected is null ? 0 : ReplaceFlag,
            OldProgFd = expected is null ? 0 : (uint)expected.Fd,
        };
        return Invoke(BpfCmd.LinkUpdate, ref attr);
    }

    /// <summary>BPF_PROG_ATTACH that replaces <paramref name="old"/> in place: 0, or the negated errno.</summary>
    internal static int TryProgReplace(int targetFd, BpfProgHandle program, BpfProgHandle old, BpfAttachType attachType, uint flags)
    {
        var attr = new ProgReplaceAttr
        {
            TargetFd = (uint)targetFd,
            AttachBpfFd = (uint)program.Fd,
            AttachType = (uint)attachType,
            AttachFlags = flags | ReplaceFlag,
            ReplaceBpfFd = (uint)old.Fd,
        };
        return Invoke(BpfCmd.ProgAttach, ref attr);
    }

    /// <summary>A link on a perf event that gives the program <paramref name="cookie"/> (bpf_get_attach_cookie): the new fd, or the negated errno.</summary>
    internal static int TryCreatePerfLink(BpfProgHandle program, int perfEventFd, ulong cookie)
    {
        var attr = new PerfLinkCreateAttr
        {
            ProgFd = (uint)program.Fd,
            TargetFd = (uint)perfEventFd,
            AttachType = (uint)BpfAttachType.PerfEvent,
            BpfCookie = cookie,
        };
        return Invoke(BpfCmd.LinkCreate, ref attr);
    }

    /// <summary>A kprobe_multi link on the named functions: the new fd, or the negated errno.</summary>
    internal static int TryCreateKprobeMultiLink(
        BpfProgHandle program, IReadOnlyList<string> functions, ReadOnlySpan<ulong> cookies, bool returnProbe, BpfAttachType attachType = BpfAttachType.TraceKprobeMulti)
    {
        // The names, NUL-terminated, in one buffer, and an array of pointers into it.
        var offsets = new int[functions.Count];
        var length = 0;
        for (var i = 0; i < functions.Count; i++)
        {
            offsets[i] = length;
            length += System.Text.Encoding.UTF8.GetByteCount(functions[i]) + 1;
        }

        var names = GC.AllocateArray<byte>(length, pinned: true);
        var pointers = GC.AllocateArray<ulong>(functions.Count, pinned: true);
        fixed (byte* namesPtr = names)
        {
            for (var i = 0; i < functions.Count; i++)
            {
                System.Text.Encoding.UTF8.GetBytes(functions[i], names.AsSpan(offsets[i]));
                pointers[i] = (ulong)(namesPtr + offsets[i]);
            }

            fixed (ulong* symbolsPtr = pointers)
            fixed (ulong* cookiesPtr = cookies)
            {
                var attr = new KprobeMultiLinkAttr
                {
                    ProgFd = (uint)program.Fd,
                    AttachType = (uint)attachType,
                    MultiFlags = returnProbe ? ReturnProbeFlag : 0,
                    Count = (uint)functions.Count,
                    Symbols = (ulong)symbolsPtr,
                    Cookies = (ulong)cookiesPtr,
                };
                return Invoke(BpfCmd.LinkCreate, ref attr);
            }
        }
    }

    /// <summary>A kprobe_multi link on the functions at <paramref name="addresses"/>, as a pattern's are given: the new fd, or the negated errno.</summary>
    internal static int TryCreateKprobeMultiLinkAt(BpfProgHandle program, ReadOnlySpan<ulong> addresses, bool returnProbe, BpfAttachType attachType = BpfAttachType.TraceKprobeMulti)
    {
        fixed (ulong* addressesPtr = addresses)
        {
            var attr = new KprobeMultiLinkAttr
            {
                ProgFd = (uint)program.Fd,
                AttachType = (uint)attachType,
                MultiFlags = returnProbe ? ReturnProbeFlag : 0,
                Count = (uint)addresses.Length,
                Addresses = (ulong)addressesPtr,
            };
            return Invoke(BpfCmd.LinkCreate, ref attr);
        }
    }

    /// <summary>A uprobe_multi link on file offsets of <paramref name="path"/>, in process <paramref name="pid"/> or (0) in every one: the new fd, or the negated errno.</summary>
    internal static int TryCreateUprobeMultiLink(
        BpfProgHandle program, string path, ReadOnlySpan<ulong> offsets, ReadOnlySpan<ulong> refCounterOffsets, ReadOnlySpan<ulong> cookies,
        bool returnProbe, int pid, BpfAttachType attachType = BpfAttachType.TraceUprobeMulti)
    {
        fixed (byte* pathPtr = NulTerminated(path))
        fixed (ulong* offsetsPtr = offsets)
        fixed (ulong* refCounterPtr = refCounterOffsets)
        fixed (ulong* cookiesPtr = cookies)
        {
            var attr = new UprobeMultiLinkAttr
            {
                ProgFd = (uint)program.Fd,
                AttachType = (uint)attachType,
                Path = (ulong)pathPtr,
                Offsets = (ulong)offsetsPtr,
                RefCtrOffsets = (ulong)refCounterPtr,
                Cookies = (ulong)cookiesPtr,
                Count = (uint)offsets.Length,
                MultiFlags = returnProbe ? ReturnProbeFlag : 0,
                Pid = unchecked((uint)pid),
            };
            return Invoke(BpfCmd.LinkCreate, ref attr);
        }
    }
}
