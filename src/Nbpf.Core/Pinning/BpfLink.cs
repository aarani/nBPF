using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>What kind of bpf_link it is (<c>enum bpf_link_type</c>).</summary>
public enum BpfLinkType : uint
{
    /// <summary>The kernel does not say: before 5.8 a link has no description.</summary>
    Unspecified = 0,
    RawTracepoint = 1,
    Tracing = 2,
    Cgroup = 3,
    Iter = 4,
    Netns = 5,
    Xdp = 6,
    PerfEvent = 7,
    KprobeMulti = 8,
    StructOps = 9,
    Netfilter = 10,
    Tcx = 11,
    UprobeMulti = 12,
    Netkit = 13,
    Sockmap = 14,
}

/// <summary>
/// A bpf_link this process holds a file descriptor of, without having attached it: one opened from its pin. The link, and so the program's attachment,
/// lasts while something holds it, a pin included; disposing this only gives up this process's hold.
/// </summary>
public sealed class BpfLink : IDisposable
{
    private const int EINVAL = 22, EOPNOTSUPP = 95;

    public BpfLinkHandle Handle { get; }

    /// <summary>What it is, or <see cref="BpfLinkType.Unspecified"/> on a kernel before 5.8.</summary>
    public BpfLinkType Type { get; }

    /// <summary>The kernel's id of the link; 0 before 5.8.</summary>
    public uint Id { get; }

    /// <summary>The id of the program the link runs; 0 before 5.8.</summary>
    public uint ProgramId => BpfLinkInfo.TryRead(Handle)?.ProgramId ?? 0;

    private BpfLink(BpfLinkHandle handle)
    {
        Handle = handle;
        if (BpfLinkInfo.TryRead(handle) is { } info)
        {
            Type = info.Type;
            Id = info.Id;
        }
    }

    /// <summary>Opens the link pinned at <paramref name="path"/> (Linux 5.7).</summary>
    public static BpfLink Open(string path)
    {
        var handle = BpfFs.Get(path, BpfObjectKind.Link, new BpfLinkHandle());
        return new BpfLink(handle);
    }

    /// <summary>Pins the link at another place too; see <see cref="BpfFs"/>.</summary>
    public void Pin(string path) => BpfFs.Pin(Handle, path);

    /// <summary>
    /// Detaches the program now, whoever else holds the link (BPF_LINK_DETACH, Linux 5.9); the link itself, and its pins, stay, attached to nothing.
    /// The kernel does this for cgroup, XDP, TCX, netns and struct_ops links. Others (perf-event, tracing and probe links) end only when the last
    /// hold on them does: <see cref="BpfFs.Unpin"/> and dispose.
    /// </summary>
    public void Detach()
    {
        int result = BpfSyscall.TryLinkDetach(Handle);
        if (result >= 0)
            return;

        int errno = -result;
        throw errno switch
        {
            EINVAL => new BpfFeatureUnsupportedException("BPF_LINK_DETACH", "5.9", errno),
            EOPNOTSUPP => new BpfException(
                $"The kernel cannot force this link ({Type}) to detach: it ends when nothing holds it, so unpin it and dispose every handle.", errno),
            _ => BpfSyscall.TranslateError(errno, "BPF_LINK_DETACH"),
        };
    }

    /// <summary>
    /// Makes the link run <paramref name="program"/> instead (BPF_LINK_UPDATE, Linux 5.7), in one step, for every holder of the link. With
    /// <paramref name="expected"/>, only if that is what it runs now (BPF_F_REPLACE).
    /// </summary>
    public void Update(BpfProgram program, BpfProgram? expected = null) => LinkUpdate.Apply(Handle, program, expected);

    public void Dispose() => Handle.Dispose();
}
