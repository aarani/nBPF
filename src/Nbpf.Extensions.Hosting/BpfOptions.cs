using Nbpf.Core;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Extensions.Hosting;

/// <summary>
/// What the host does with one object: what is set in it before it is loaded, what is attached where, and what is pinned. Bound from a configuration
/// section whose keys are the names of these properties, and set in code with <see cref="BpfBuilder{TSkeleton}.Configure(Action{BpfOptions})"/>, which runs after the binding.
/// </summary>
public sealed class BpfOptions
{
    /// <summary>
    /// Values of the object's read-only globals (<c>static readonly</c> fields in C#), by name, as text: "9999", "0x270f", "true". Each is checked against the
    /// global's type, and one that does not fit fails the host's start.
    /// </summary>
    public IDictionary<string, string> Globals { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>What to do with each program, by its name in the object. A program that is not here is loaded and not attached.</summary>
    public IDictionary<string, BpfProgramOptions> Programs { get; } = new Dictionary<string, BpfProgramOptions>(StringComparer.OrdinalIgnoreCase);

    /// <summary>What to do with each map, by its name in the object.</summary>
    public IDictionary<string, BpfMapOptions> Maps { get; } = new Dictionary<string, BpfMapOptions>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Where the maps the object pins by name are pinned (<see cref="BpfLoadOptions.PinRootPath"/>); <c>/sys/fs/bpf</c> when null.</summary>
    public string? PinRootPath { get; set; }

    /// <summary>
    /// Whether the pins the host makes stay when it stops. False, the default, removes them, so that a stopped host leaves nothing in the kernel. True keeps
    /// them: a pinned map keeps its contents for the next start, and an attachment whose link is pinned stays attached, which the next start takes over.
    /// A start that fails removes what it pinned either way.
    /// </summary>
    public bool KeepPins { get; set; }

    /// <summary>
    /// The loader's own options: the BTF to relocate against, the kernel's features, attach targets, and <see cref="BpfLoadOptions.Constants"/>, to which
    /// <see cref="Globals"/> are added. Set in code only.
    /// </summary>
    public BpfLoadOptions? Load { get; set; }
}

/// <summary>What the host does with one program.</summary>
public sealed class BpfProgramOptions
{
    /// <summary>
    /// Whether to attach it. Null attaches it when something says where (<see cref="Interface"/>, <see cref="Cgroup"/>, <see cref="NetworkNamespace"/>,
    /// <see cref="LinkPinPath"/>). A program whose section names its target (a tracepoint, a kprobe, an fentry or LSM program) needs <c>true</c>.
    /// </summary>
    public bool? Attach { get; set; }

    /// <summary>The network interface of an XDP, tc or netkit program.</summary>
    public string? Interface { get; set; }

    /// <summary>The cgroup v2 directory of a cgroup program.</summary>
    public string? Cgroup { get; set; }

    /// <summary>The network namespace of a flow dissector or sk_lookup program (a file of it, such as <c>/proc/1/ns/net</c>); the process's own when null.</summary>
    public string? NetworkNamespace { get; set; }

    /// <summary>Where on the receive path an XDP program runs.</summary>
    public XdpAttachMode? Mode { get; set; }

    /// <summary>
    /// How it is attached, by the name of the kind's mechanism: for XDP <c>Link</c> or <c>Netlink</c>, for tc <c>Tcx</c> or <c>Netlink</c>, for a cgroup
    /// <c>Link</c> or <c>ProgAttach</c>, for a tracepoint, kprobe or uprobe <c>Link</c> or <c>Ioctl</c>, for a multi-probe program <c>Link</c> or
    /// <c>PerProbe</c>. Null or <c>Auto</c> takes what the kernel has.
    /// </summary>
    public string? Mechanism { get; set; }

    /// <summary>For tc, <c>Ingress</c> or <c>Egress</c>; for netkit, <c>Primary</c> or <c>Peer</c>. Null takes what the section names.</summary>
    public string? Direction { get; set; }

    /// <summary>The cgroup hook, for a program whose section does not name one.</summary>
    public CgroupAttachType? AttachType { get; set; }

    /// <summary>Where the program is pinned once loaded (<see cref="BpfLoadOptions.ProgramPinPaths"/>).</summary>
    public string? PinPath { get; set; }

    /// <summary>
    /// Where the attachment's bpf_link is pinned. With <see cref="BpfOptions.KeepPins"/> the program then stays attached while the service restarts, and the
    /// next start replaces it in the link in one step.
    /// </summary>
    public string? LinkPinPath { get; set; }
}

/// <summary>What the host does with one map.</summary>
public sealed class BpfMapOptions
{
    /// <summary>Where the map is pinned; a map pinned there already is used in place of a new one (<see cref="BpfLoadOptions.MapPinPaths"/>).</summary>
    public string? PinPath { get; set; }
}
