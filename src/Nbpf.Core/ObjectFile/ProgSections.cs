using Nbpf.Core.Native;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Maps ELF section names (the SEC() annotation) to program types, following libbpf's
/// conventions. Most families are matched by prefix ("tracepoint/...", "xdp/..."); a
/// bare name with no suffix ("xdp") must match exactly, so look-alikes are rejected rather
/// than silently loaded as something else. What a name asks of the load beyond its type
/// (a flag, an expected_attach_type) is here too. Each new attach family adds an entry here plus tests.
/// </summary>
internal static class ProgSections
{
    private static readonly (string Prefix, BpfProgType Type)[] Prefixes =
    [
        ("tracepoint/", BpfProgType.Tracepoint),
        ("tp/", BpfProgType.Tracepoint),
        ("kprobe/", BpfProgType.Kprobe),
        ("kretprobe/", BpfProgType.Kprobe),
        ("uprobe/", BpfProgType.Kprobe),
        ("uretprobe/", BpfProgType.Kprobe),
        ("kprobe.multi/", BpfProgType.Kprobe),
        ("kretprobe.multi/", BpfProgType.Kprobe),
        ("uprobe.multi/", BpfProgType.Kprobe),
        ("uretprobe.multi/", BpfProgType.Kprobe),
        ("usdt/", BpfProgType.Kprobe),
        ("fentry/", BpfProgType.Tracing),
        ("fentry.s/", BpfProgType.Tracing),
        ("fexit/", BpfProgType.Tracing),
        ("fexit.s/", BpfProgType.Tracing),
        ("xdp/", BpfProgType.Xdp),
        ("xdp.frags/", BpfProgType.Xdp),
    ];

    private static readonly (string Name, BpfProgType Type)[] Fixed =
    [
        ("xdp", BpfProgType.Xdp),
        ("xdp.frags", BpfProgType.Xdp),
        ("tc/ingress", BpfProgType.SchedCls),
        ("tc/egress", BpfProgType.SchedCls),
        ("tcx/ingress", BpfProgType.SchedCls),
        ("tcx/egress", BpfProgType.SchedCls),
        ("tc", BpfProgType.SchedCls),
        ("classifier", BpfProgType.SchedCls),
        ("kprobe", BpfProgType.Kprobe),
        ("kretprobe", BpfProgType.Kprobe),
        ("uprobe", BpfProgType.Kprobe),
        ("uretprobe", BpfProgType.Kprobe),
        ("kprobe.multi", BpfProgType.Kprobe),
        ("kretprobe.multi", BpfProgType.Kprobe),
        ("uprobe.multi", BpfProgType.Kprobe),
        ("uretprobe.multi", BpfProgType.Kprobe),
        ("usdt", BpfProgType.Kprobe),
        // cgroup_skb/ingress, cgroup/connect4 and the rest: one per hook.
        .. CgroupAttachment.Sections.Select(c => (c.Section, CgroupAttachment.ProgramTypeFor(c.AttachType))),
    ];

    internal static bool TryResolve(string sectionName, out BpfProgType type)
    {
        foreach (var (prefix, candidate) in Prefixes)
        {
            if (sectionName.StartsWith(prefix, StringComparison.Ordinal))
            {
                type = candidate;
                return true;
            }
        }

        foreach (var (name, candidate) in Fixed)
        {
            if (sectionName.Equals(name, StringComparison.Ordinal))
            {
                type = candidate;
                return true;
            }
        }

        type = default;
        return false;
    }

    /// <summary>A program that takes packets in several buffers: it is loaded with BPF_F_XDP_HAS_FRAGS.</summary>
    internal static bool IsXdpFrags(string sectionName) => Is(sectionName, "xdp.frags");

    /// <summary>A program for many kernel functions at once, loaded for a kprobe_multi link where the kernel has them.</summary>
    internal static bool IsKprobeMulti(string sectionName) => Is(sectionName, "kprobe.multi") || Is(sectionName, "kretprobe.multi");

    /// <summary>
    /// A program for many places in a binary at once, loaded for a uprobe_multi link where the kernel has them. A USDT probe is often in several
    /// places, so its programs are loaded so too (as libbpf does).
    /// </summary>
    internal static bool IsUprobeMulti(string sectionName) => Is(sectionName, "uprobe.multi") || Is(sectionName, "uretprobe.multi") || Is(sectionName, "usdt");

    /// <summary>The name itself, or the name followed by "/" and more.</summary>
    private static bool Is(string sectionName, string name) =>
        sectionName.StartsWith(name, StringComparison.Ordinal) && (sectionName.Length == name.Length || sectionName[name.Length] == '/');

    /// <summary>
    /// The expected_attach_type of an XDP program that runs where a device or CPU map sends a frame, rather than on an interface: <c>xdp/devmap</c> and
    /// <c>xdp/cpumap</c>, and their multi-buffer <c>xdp.frags/…</c> forms, as libbpf names them. 0 for any other section.
    /// </summary>
    internal static uint XdpAttachType(string sectionName) => sectionName switch
    {
        "xdp/devmap" or "xdp.frags/devmap" => (uint)BpfAttachType.XdpDevMap,
        "xdp/cpumap" or "xdp.frags/cpumap" => (uint)BpfAttachType.XdpCpuMap,
        _ => 0,
    };

    internal static string SupportedPrefixes { get; } =
        string.Join(", ", Prefixes.Select(p => $"'{p.Prefix}'").Distinct());

    internal static string SupportedFixedNames { get; } =
        string.Join(", ", Fixed.Select(p => $"'{p.Name}'").Distinct());
}
