using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>The values a program may return, as the verifier checks them.</summary>
internal readonly record struct ReturnRange(long Low, long High)
{
    public override string ToString() => Low == High ? $"{Low}" : High == Low + 1 ? $"{Low} or {High}" : $"a value from {Low} to {High}";
}

/// <summary>What one kind of program takes and returns.</summary>
/// <param name="Attribute">How the attribute is written: <c>[CgroupSkb]</c>.</param>
/// <param name="Context">The type of its one parameter, in <c>Nbpf.Kernel</c>; null for a netfilter program, which takes the hook's two pointers.</param>
/// <param name="Verdict">The enum it may return besides an int.</param>
internal sealed record ProgramType(string Attribute, string? Context, string? Verdict = null);

/// <summary>
/// The program types on sockets, cgroups, tunnels and netfilter: the section each attribute puts a program in (libbpf's names, which the loader reads), its context,
/// what it returns and, where the verifier checks it, which values.
/// </summary>
internal static class ProgramTypes
{
    internal static readonly string[] CgroupSkbSections = ["cgroup_skb/ingress", "cgroup_skb/egress"];
    internal static readonly string[] CgroupSockSections = ["cgroup/sock_create", "cgroup/sock_release", "cgroup/post_bind4", "cgroup/post_bind6"];

    internal static readonly string[] CgroupSockAddrSections =
    [
        "cgroup/bind4", "cgroup/bind6", "cgroup/connect4", "cgroup/connect6", "cgroup/connect_unix", "cgroup/sendmsg4", "cgroup/sendmsg6", "cgroup/sendmsg_unix",
        "cgroup/recvmsg4", "cgroup/recvmsg6", "cgroup/recvmsg_unix", "cgroup/getpeername4", "cgroup/getpeername6", "cgroup/getpeername_unix",
        "cgroup/getsockname4", "cgroup/getsockname6", "cgroup/getsockname_unix",
    ];

    internal static readonly string[] CgroupSockoptSections = ["cgroup/getsockopt", "cgroup/setsockopt"];
    internal static readonly string[] SkSkbSections = ["sk_skb/stream_parser", "sk_skb/stream_verdict", "sk_skb/verdict"];
    internal static readonly string[] LwtSections = ["lwt_in", "lwt_out", "lwt_xmit", "lwt_seg6local"];

    /// <summary>
    /// What is wrong with an attribute given a hook its enum does not have (a cast number), or null. Such a program still gets a section from
    /// <see cref="Of(ClrAttribute)"/>, the first hook's, so that the rest of it is checked; this is what keeps it from being compiled.
    /// </summary>
    internal static string? UnknownHook(ClrAttribute attribute)
    {
        var (sections, hooks) = attribute.TypeName switch
        {
            "Nbpf.Kernel.CgroupSkbAttribute" => (CgroupSkbSections, "CgroupSkbHook"),
            "Nbpf.Kernel.CgroupSockAttribute" => (CgroupSockSections, "CgroupSockHook"),
            "Nbpf.Kernel.CgroupSockAddrAttribute" => (CgroupSockAddrSections, "CgroupSockAddrHook"),
            "Nbpf.Kernel.CgroupSockoptAttribute" => (CgroupSockoptSections, "CgroupSockoptHook"),
            "Nbpf.Kernel.SkSkbAttribute" => (SkSkbSections, "SkSkbHook"),
            "Nbpf.Kernel.LwtAttribute" => (LwtSections, "LwtHook"),
            _ => (null, ""),
        };
        return sections is not null && attribute.FixedArguments[0].Value is int hook && (hook < 0 || hook >= sections.Length)
            ? $"{hooks} has no value {hook}: its hooks are {string.Join(", ", sections)}."
            : null;
    }

    /// <summary>The kind and section of a program marked with one of these attributes, or null for any other attribute.</summary>
    internal static (ProgramKind Kind, string Section)? Of(ClrAttribute attribute)
    {
        // The hook an attribute was given, an enum, and the section of that hook.
        string Hooked(string[] sections) =>
            attribute.FixedArguments[0].Value is int hook && hook >= 0 && hook < sections.Length ? sections[hook] : sections[0];
        return attribute.TypeName switch
        {
            "Nbpf.Kernel.CgroupSkbAttribute" => (ProgramKind.CgroupSkb, Hooked(CgroupSkbSections)),
            "Nbpf.Kernel.CgroupSockAttribute" => (ProgramKind.CgroupSock, Hooked(CgroupSockSections)),
            "Nbpf.Kernel.CgroupSockAddrAttribute" => (ProgramKind.CgroupSockAddr, Hooked(CgroupSockAddrSections)),
            "Nbpf.Kernel.CgroupDeviceAttribute" => (ProgramKind.CgroupDevice, "cgroup/dev"),
            "Nbpf.Kernel.CgroupSysctlAttribute" => (ProgramKind.CgroupSysctl, "cgroup/sysctl"),
            "Nbpf.Kernel.CgroupSockoptAttribute" => (ProgramKind.CgroupSockopt, Hooked(CgroupSockoptSections)),
            "Nbpf.Kernel.SockOpsAttribute" => (ProgramKind.SockOps, "sockops"),
            "Nbpf.Kernel.SkMsgAttribute" => (ProgramKind.SkMsg, "sk_msg"),
            "Nbpf.Kernel.SkSkbAttribute" => (ProgramKind.SkSkb, Hooked(SkSkbSections)),
            "Nbpf.Kernel.SkReuseportAttribute" => (ProgramKind.SkReuseport,
                attribute.NamedArguments.FirstOrDefault(n => n.Name == "Migrate").Value is true ? "sk_reuseport/migrate" : "sk_reuseport"),
            "Nbpf.Kernel.SkLookupAttribute" => (ProgramKind.SkLookup, "sk_lookup"),
            "Nbpf.Kernel.FlowDissectorAttribute" => (ProgramKind.FlowDissector, "flow_dissector"),
            "Nbpf.Kernel.SocketFilterAttribute" => (ProgramKind.SocketFilter, "socket"),
            "Nbpf.Kernel.LwtAttribute" => Hooked(LwtSections) switch
            {
                "lwt_in" => (ProgramKind.LwtIn, "lwt_in"),
                "lwt_out" => (ProgramKind.LwtOut, "lwt_out"),
                "lwt_xmit" => (ProgramKind.LwtXmit, "lwt_xmit"),
                var seg6 => (ProgramKind.LwtSeg6Local, seg6),
            },
            "Nbpf.Kernel.LircMode2Attribute" => (ProgramKind.LircMode2, "lirc_mode2"),
            "Nbpf.Kernel.NetfilterAttribute" => (ProgramKind.Netfilter, "netfilter"),
            _ => null,
        };
    }

    /// <summary>What a program of this kind takes and returns, or null for the kinds <see cref="RestrictionChecker"/> has rules of its own for.</summary>
    internal static ProgramType? Of(ProgramKind kind) => kind switch
    {
        ProgramKind.CgroupSkb => new("[CgroupSkb]", "SkBuffContext"),
        ProgramKind.CgroupSock => new("[CgroupSock]", "SockContext"),
        ProgramKind.CgroupSockAddr => new("[CgroupSockAddr]", "SockAddrContext"),
        ProgramKind.CgroupDevice => new("[CgroupDevice]", "CgroupDevContext"),
        ProgramKind.CgroupSysctl => new("[CgroupSysctl]", "SysctlContext"),
        ProgramKind.CgroupSockopt => new("[CgroupSockopt]", "SockoptContext"),
        ProgramKind.SockOps => new("[SockOps]", "SockOpsContext"),
        ProgramKind.SkMsg => new("[SkMsg]", "SkMsgContext", "SkAction"),
        ProgramKind.SkSkb => new("[SkSkb]", "SkBuffContext", "SkAction"),
        ProgramKind.SkReuseport => new("[SkReuseport]", "SkReuseportContext", "SkAction"),
        ProgramKind.SkLookup => new("[SkLookup]", "SkLookupContext", "SkAction"),
        ProgramKind.FlowDissector => new("[FlowDissector]", "SkBuffContext", "BpfRetCode"),
        ProgramKind.SocketFilter => new("[SocketFilter]", "SkBuffContext"),
        ProgramKind.LwtIn or ProgramKind.LwtOut or ProgramKind.LwtXmit or ProgramKind.LwtSeg6Local => new("[Lwt]", "SkBuffContext", "BpfRetCode"),
        ProgramKind.LircMode2 => new("[LircMode2]", "LircContext"),
        ProgramKind.Netfilter => new("[Netfilter]", null, "NfVerdict"),
        _ => null,
    };

    /// <summary>The values the verifier lets this program return, or null where it takes any.</summary>
    internal static ReturnRange? Returns(ProgramInfo program) => program.Kind switch
    {
        ProgramKind.CgroupSkb => program.Section == "cgroup_skb/egress" ? new ReturnRange(0, 3) : new ReturnRange(0, 1),
        ProgramKind.CgroupSockAddr when program.Section.Contains("recvmsg", StringComparison.Ordinal) || program.Section.Contains("name", StringComparison.Ordinal) => new ReturnRange(1, 1),
        ProgramKind.CgroupSockAddr when program.Section.StartsWith("cgroup/bind", StringComparison.Ordinal) => new ReturnRange(0, 3),
        ProgramKind.CgroupSockAddr or ProgramKind.CgroupSock or ProgramKind.CgroupDevice or ProgramKind.CgroupSysctl or ProgramKind.CgroupSockopt
            or ProgramKind.SockOps or ProgramKind.SkLookup or ProgramKind.Netfilter => new ReturnRange(0, 1),
        // A session program's 1 on entry skips the run on return.
        ProgramKind.Kprobe when program.Section.Split('/')[0].EndsWith(".session", StringComparison.Ordinal) => new ReturnRange(0, 1),
        ProgramKind.Fentry or ProgramKind.Fexit => new ReturnRange(0, 0),
        _ when TracingProgramTypes.Returns(program) is { } range => range,
        _ => null,
    };
}
