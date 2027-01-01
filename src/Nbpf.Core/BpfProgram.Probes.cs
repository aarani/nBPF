using Nbpf.Core.Insns;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>Kprobe-type programs that attach to many functions at once, or to USDT probes.</summary>
public sealed partial class BpfProgram
{
    /// <summary>The object's maps that USDT programs find their arguments by; null when the object has none.</summary>
    internal UsdtMaps? Usdt { get; init; }

    /// <summary>
    /// Loads a hand-assembled kprobe program to be attached to many kernel functions with <see cref="AttachKprobeMulti(IReadOnlyList{string}, IReadOnlyList{ulong}?, MultiProbeMechanism)"/>,
    /// as a <c>SEC("kprobe.multi")</c> object load does: for a kprobe_multi link where the kernel has them (Linux 5.18, CONFIG_FPROBE), and as a
    /// plain kprobe program, attached to each function by itself, where not.
    /// </summary>
    /// <remarks>The license is what the kernel is told the program has, and decides whether it may call GPL-only helpers: leaving <c>license</c> out declares the program GPL.</remarks>
    public static BpfProgram LoadKprobeMulti(ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null)
        => LoadProbe(BpfAttachFeature.KprobeMulti, BpfAttachType.TraceKprobeMulti, insns, license, name);

    /// <summary>
    /// Loads a hand-assembled kprobe-type program to be attached as uprobes to many places with
    /// <see cref="AttachUprobeMulti(string, string, int?, MultiProbeMechanism)"/> or to a USDT probe with
    /// <see cref="AttachUsdt(string, string, string, int?, ulong, MultiProbeMechanism)"/>, as a <c>SEC("uprobe.multi")</c> object load does: for a
    /// uprobe_multi link where the kernel has them (Linux 6.6), and as a plain kprobe program, attached to each place by itself, where not.
    /// </summary>
    /// <remarks>The license is what the kernel is told the program has, and decides whether it may call GPL-only helpers: leaving <c>license</c> out declares the program GPL.</remarks>
    public static BpfProgram LoadUprobeMulti(ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null)
        => LoadProbe(BpfAttachFeature.UprobeMulti, BpfAttachType.TraceUprobeMulti, insns, license, name);

    /// <summary>
    /// Loads a hand-assembled kprobe session program (Linux 6.12), as a <c>SEC("kprobe.session")</c> object load does: attached with
    /// <see cref="AttachKprobeMulti(string, MultiProbeMechanism)"/>, it runs on entry to each function and again on its return, and returning 1 on entry skips
    /// the second run.
    /// </summary>
    /// <remarks>The license is what the kernel is told the program has, and decides whether it may call GPL-only helpers: leaving <c>license</c> out declares the program GPL.</remarks>
    public static BpfProgram LoadKprobeSession(ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null)
        => LoadSession(BpfAttachFeature.KprobeSession, BpfAttachType.TraceKprobeSession, "6.12", insns, license, name);

    /// <summary>The same on user-space code (Linux 6.13): attached with <see cref="AttachUprobeMulti(string, string, int?, MultiProbeMechanism)"/>.</summary>
    /// <remarks>The license is what the kernel is told the program has, and decides whether it may call GPL-only helpers: leaving <c>license</c> out declares the program GPL.</remarks>
    public static BpfProgram LoadUprobeSession(ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null)
        => LoadSession(BpfAttachFeature.UprobeSession, BpfAttachType.TraceUprobeSession, "6.13", insns, license, name);

    private static BpfProgram LoadSession(
        BpfAttachFeature feature, BpfAttachType attachType, string since, ReadOnlySpan<BpfInsn> insns, string license, string? name)
    {
        if (!KernelFeatures.Running.HasAttachFeature(feature))
            throw new BpfFeatureUnsupportedException($"{feature} programs", since, errno: 22);
        var handle = BpfSyscall.LoadProgram(BpfProgType.Kprobe, insns, license, name, expectedAttachType: (uint)attachType);
        return new BpfProgram(handle, BpfProgType.Kprobe) { LoadedForMulti = true, SessionAttach = attachType };
    }

    private static BpfProgram LoadProbe(
        BpfAttachFeature feature, BpfAttachType attachType, ReadOnlySpan<BpfInsn> insns, string license, string? name)
    {
        var multi = KernelFeatures.Running.HasAttachFeature(feature);
        var handle = BpfSyscall.LoadProgram(BpfProgType.Kprobe, insns, license, name, expectedAttachType: multi ? (uint)attachType : 0);
        return new BpfProgram(handle, BpfProgType.Kprobe) { LoadedForMulti = multi };
    }

    /// <summary>
    /// Attaches this kprobe program to the kernel functions its section names, as libbpf's auto-attach does:
    /// <c>SEC("kprobe.multi/vfs_*")</c> to the entry of every function that matches, <c>SEC("kretprobe.multi/vfs_*")</c> to their returns.
    /// </summary>
    /// <exception cref="InvalidOperationException">The section names no functions, as plain <c>SEC("kprobe.multi")</c>.</exception>
    public KprobeMultiAttachment AttachKprobeMulti(MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
    {
        var (pattern, returnProbe) = KprobeMultiAttachment.ParseSection(SectionOr("the functions", "AttachKprobeMulti or AttachKretprobeMulti"));
        return KprobeMultiAttachment.Attach(this, pattern, returnProbe, mechanism).Of(this);
    }

    /// <summary>
    /// Attaches this kprobe program to the entry of every kernel function that matches <paramref name="pattern"/> (<c>*</c> and <c>?</c>), among
    /// those tracefs lists as traceable, or to the one function a name without them is. With <see cref="MultiProbeMechanism.Auto"/> it is one
    /// kprobe_multi link where the program was loaded for one (Linux 5.18), and a kprobe for each function otherwise.
    /// </summary>
    public KprobeMultiAttachment AttachKprobeMulti(string pattern, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => KprobeMultiAttachment.Attach(this, pattern, returnProbe: false, mechanism).Of(this);

    /// <summary>
    /// Attaches this kprobe program to the entry of <paramref name="functions"/>; see <see cref="AttachKprobeMulti(string, MultiProbeMechanism)"/>.
    /// <paramref name="cookies"/>, one for each function, are what <c>bpf_get_attach_cookie</c> gives the program there (Linux 5.15).
    /// </summary>
    public KprobeMultiAttachment AttachKprobeMulti(
        IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => KprobeMultiAttachment.Attach(this, functions, cookies, returnProbe: false, mechanism).Of(this);

    /// <summary>Attaches this kprobe program to the returns of the kernel functions that match <paramref name="pattern"/>; see
    /// <see cref="AttachKprobeMulti(string, MultiProbeMechanism)"/>.</summary>
    public KprobeMultiAttachment AttachKretprobeMulti(string pattern, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => KprobeMultiAttachment.Attach(this, pattern, returnProbe: true, mechanism).Of(this);

    /// <summary>Attaches this kprobe program to the returns of <paramref name="functions"/>; see
    /// <see cref="AttachKprobeMulti(IReadOnlyList{string}, IReadOnlyList{ulong}?, MultiProbeMechanism)"/>.</summary>
    public KprobeMultiAttachment AttachKretprobeMulti(
        IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => KprobeMultiAttachment.Attach(this, functions, cookies, returnProbe: true, mechanism).Of(this);

    /// <summary>
    /// Attaches this kprobe-type program as the uprobes its section names, as libbpf's auto-attach does:
    /// <c>SEC("uprobe.multi/usr/lib/libc.so.6:pthread_*")</c> to the entry of every function of that file that matches,
    /// <c>SEC("uretprobe.multi/…")</c> to their returns.
    /// </summary>
    /// <exception cref="InvalidOperationException">The section names no binary and functions, as plain <c>SEC("uprobe.multi")</c>.</exception>
    public UprobeMultiAttachment AttachUprobeMulti(MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
    {
        var (path, pattern, returnProbe) = UprobeMultiAttachment.ParseSection(SectionOr("the binary and functions", "AttachUprobeMulti or AttachUretprobeMulti"));
        return UprobeMultiAttachment.Attach(this, path, pattern, returnProbe, processId: null, mechanism).Of(this);
    }

    /// <summary>
    /// Attaches this kprobe-type program as a uprobe on every function of <paramref name="binaryPath"/> that matches <paramref name="pattern"/>
    /// (<c>*</c> and <c>?</c>; its symbol tables say what it has), or on the one function a name without them is. It fires in every process that
    /// maps the file, or only in <paramref name="processId"/>. With <see cref="MultiProbeMechanism.Auto"/> it is one uprobe_multi link where the
    /// program was loaded for one (Linux 6.6), and a uprobe for each function otherwise.
    /// </summary>
    public UprobeMultiAttachment AttachUprobeMulti(
        string binaryPath, string pattern, int? processId = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => UprobeMultiAttachment.Attach(this, binaryPath, pattern, returnProbe: false, processId, mechanism).Of(this);

    /// <summary>
    /// Attaches this kprobe-type program as a uprobe on <paramref name="functions"/> of <paramref name="binaryPath"/>; see
    /// <see cref="AttachUprobeMulti(string, string, int?, MultiProbeMechanism)"/>. <paramref name="cookies"/>, one for each function, are what
    /// <c>bpf_get_attach_cookie</c> gives the program there (Linux 5.15).
    /// </summary>
    public UprobeMultiAttachment AttachUprobeMulti(
        string binaryPath, IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, int? processId = null,
        MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => UprobeMultiAttachment.Attach(this, binaryPath, functions, cookies, returnProbe: false, processId, mechanism).Of(this);

    /// <summary>Attaches this kprobe-type program as a uretprobe on the functions that match <paramref name="pattern"/>; see
    /// <see cref="AttachUprobeMulti(string, string, int?, MultiProbeMechanism)"/>.</summary>
    public UprobeMultiAttachment AttachUretprobeMulti(
        string binaryPath, string pattern, int? processId = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => UprobeMultiAttachment.Attach(this, binaryPath, pattern, returnProbe: true, processId, mechanism).Of(this);

    /// <summary>Attaches this kprobe-type program as a uretprobe on <paramref name="functions"/>; see
    /// <see cref="AttachUprobeMulti(string, IReadOnlyList{string}, IReadOnlyList{ulong}?, int?, MultiProbeMechanism)"/>.</summary>
    public UprobeMultiAttachment AttachUretprobeMulti(
        string binaryPath, IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, int? processId = null,
        MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => UprobeMultiAttachment.Attach(this, binaryPath, functions, cookies, returnProbe: true, processId, mechanism).Of(this);

    /// <summary>
    /// Attaches this kprobe-type program to the USDT probe its section names, as libbpf's auto-attach does:
    /// <c>SEC("usdt/usr/lib/libc.so.6:libc:setjmp")</c>, in every process or only in <paramref name="processId"/>. <paramref name="cookie"/> is what
    /// the program reads as its USDT cookie. The optional parameters are those of
    /// <see cref="AttachUsdt(string, string, string, int?, ulong, MultiProbeMechanism)"/>, in its order.
    /// </summary>
    /// <exception cref="InvalidOperationException">The section names no probe, as plain <c>SEC("usdt")</c>.</exception>
    public UsdtAttachment AttachUsdt(int? processId = null, ulong cookie = 0, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
    {
        var (path, provider, name) = UsdtAttachment.ParseSection(SectionOr("the probe", "AttachUsdt"));
        return UsdtAttachment.Attach(this, path, provider, name, processId, cookie, mechanism).Of(this);
    }

    /// <summary>
    /// Attaches this kprobe-type program to the USDT probe <paramref name="provider"/>:<paramref name="name"/> of the executable or shared
    /// library <paramref name="binaryPath"/>, at every place it is in, in every process or only in <paramref name="processId"/>. Its arguments
    /// reach the program where the object declares libbpf's USDT maps, as libbpf's <c>usdt.bpf.h</c> and a C# program's <c>[Usdt]</c> do.
    /// </summary>
    public UsdtAttachment AttachUsdt(
        string binaryPath, string provider, string name, int? processId = null, ulong cookie = 0,
        MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => UsdtAttachment.Attach(this, binaryPath, provider, name, processId, cookie, mechanism).Of(this);

    private string SectionOr(string what, string instead) => SectionName
        ?? throw new InvalidOperationException($"This program has no section name to take {what} from; pass them to {instead}.");
}
