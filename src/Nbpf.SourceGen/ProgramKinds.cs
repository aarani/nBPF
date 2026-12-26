namespace Nbpf.SourceGen;

/// <summary>
/// The typed wrapper (<c>Nbpf.Core.XdpProgram</c> and the others) a program gets in the generated class, chosen by the section it is in: the section is what says what kind of program it
/// is, and so how it attaches. A section no wrapper is for stays a plain <c>BpfProgram</c>. The names are those of libbpf's section conventions, as the loader reads them (its <c>ProgSections</c>).
/// </summary>
internal static class ProgramKinds
{
    /// <summary>The simple name of the wrapper in <c>Nbpf.Core</c> for a program in <paramref name="section"/>, or null when it has none.</summary>
    internal static string? WrapperFor(string section)
    {
        bool Is(string name) => section == name || section.StartsWith(name + "/", StringComparison.Ordinal);

        // A program of a device or CPU map is not attached: it is named where the map's entry is set.
        if (section is "xdp/devmap" or "xdp/cpumap" or "xdp.frags/devmap" or "xdp.frags/cpumap") return null;
        if (Is("xdp") || Is("xdp.frags")) return "XdpProgram";
        if (Is("tc") || Is("tcx") || section == "classifier") return "TcProgram";
        if (Is("netkit")) return "NetkitProgram";
        if (Is("tracepoint") || Is("tp")) return "TracepointProgram";
        if (Is("kprobe") || Is("kretprobe")) return "KprobeProgram";
        if (Is("uprobe") || Is("uretprobe")) return "UprobeProgram";
        if (Is("kprobe.multi") || Is("kretprobe.multi") || Is("kprobe.session")) return "KprobeMultiProgram";
        if (Is("uprobe.multi") || Is("uretprobe.multi") || Is("uprobe.session")) return "UprobeMultiProgram";
        if (Is("usdt")) return "UsdtProgram";
        if (Is("fentry") || Is("fentry.s") || Is("fexit") || Is("fexit.s") || Is("fmod_ret") || Is("fmod_ret.s") || Is("tp_btf")) return "TracingProgram";
        if (Is("freplace")) return "FreplaceProgram";
        if (Is("raw_tp") || Is("raw_tracepoint") || Is("raw_tp.w") || Is("raw_tracepoint.w")) return "RawTracepointProgram";
        if (Is("lsm") || Is("lsm.s")) return "LsmProgram";
        if (Is("lsm_cgroup")) return "CgroupProgram";
        if (Is("iter") || Is("iter.s")) return "IteratorProgram";
        if (section == "syscall") return "SyscallProgram";
        if (section == "perf_event") return "PerfEventProgram";
        // cgroup_skb/ingress, cgroup/connect4 and the rest: every cgroup hook starts with cgroup.
        if (section.StartsWith("cgroup", StringComparison.Ordinal) || Is("sockops")) return "CgroupProgram";
        if (Is("socket")) return "SocketFilterProgram";
        if (Is("sk_reuseport")) return "SkReuseportProgram";
        if (Is("sk_msg") || Is("sk_skb")) return "SockMapProgram";
        if (Is("flow_dissector")) return "FlowDissectorProgram";
        if (Is("sk_lookup")) return "SkLookupProgram";
        if (Is("netfilter")) return "NetfilterProgram";
        if (Is("lwt_in") || Is("lwt_out") || Is("lwt_xmit") || Is("lwt_seg6local")) return "LwtProgram";
        if (Is("lirc_mode2")) return "LircProgram";
        return null;
    }
}
