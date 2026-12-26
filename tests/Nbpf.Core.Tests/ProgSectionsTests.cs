using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Section-name → program-type resolution. Pure string matching, so these run anywhere.
/// The rejected cases matter as much as the accepted ones: a name the loader doesn't
/// recognize must fail the link, never be guessed into the nearest program type.
/// </summary>
public class ProgSectionsTests
{
    [Theory]
    [InlineData("tracepoint/syscalls/sys_enter_execve", BpfProgType.Tracepoint)]
    [InlineData("tp/sched/sched_switch", BpfProgType.Tracepoint)]
    [InlineData("kprobe/do_sys_openat2", BpfProgType.Kprobe)]
    [InlineData("kretprobe/do_sys_openat2", BpfProgType.Kprobe)]
    [InlineData("uprobe/usr/lib/libc.so.6:malloc", BpfProgType.Kprobe)]
    [InlineData("uretprobe/usr/lib/libc.so.6:malloc", BpfProgType.Kprobe)]
    [InlineData("uprobe", BpfProgType.Kprobe)]
    [InlineData("uretprobe", BpfProgType.Kprobe)]
    [InlineData("fentry/do_unlinkat", BpfProgType.Tracing)]
    [InlineData("fexit/do_unlinkat", BpfProgType.Tracing)]
    // A bare SEC("xdp") is an exact name; "xdp/<anything>" is the prefix form.
    [InlineData("xdp", BpfProgType.Xdp)]
    [InlineData("xdp/", BpfProgType.Xdp)]
    [InlineData("xdp/drop_udp", BpfProgType.Xdp)]
    [InlineData("cgroup_skb/ingress", BpfProgType.CgroupSkb)]
    [InlineData("cgroup_skb/egress", BpfProgType.CgroupSkb)]
    [InlineData("cgroup/skb", BpfProgType.CgroupSkb)]
    [InlineData("cgroup/sock_create", BpfProgType.CgroupSock)]
    [InlineData("cgroup/sock", BpfProgType.CgroupSock)]
    [InlineData("cgroup/post_bind4", BpfProgType.CgroupSock)]
    [InlineData("cgroup/post_bind6", BpfProgType.CgroupSock)]
    [InlineData("cgroup/dev", BpfProgType.CgroupDevice)]
    [InlineData("cgroup/sysctl", BpfProgType.CgroupSysctl)]
    [InlineData("cgroup/bind4", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/bind6", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/connect4", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/connect6", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/sendmsg4", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/sendmsg6", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/recvmsg4", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/recvmsg6", BpfProgType.CgroupSockAddr)]
    [InlineData("tc/ingress", BpfProgType.SchedCls)]
    [InlineData("tcx/egress", BpfProgType.SchedCls)]
    [InlineData("tc", BpfProgType.SchedCls)]
    [InlineData("classifier", BpfProgType.SchedCls)]
    [InlineData("netkit/primary", BpfProgType.SchedCls)]
    [InlineData("netkit/peer", BpfProgType.SchedCls)]
    [InlineData("xdp.frags", BpfProgType.Xdp)]
    [InlineData("xdp.frags/drop_udp", BpfProgType.Xdp)]
    [InlineData("cgroup/sock_release", BpfProgType.CgroupSock)]
    [InlineData("cgroup/getpeername4", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getpeername6", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockname4", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockname6", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/connect_unix", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/sendmsg_unix", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/recvmsg_unix", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getpeername_unix", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockname_unix", BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockopt", BpfProgType.CgroupSockopt)]
    [InlineData("cgroup/setsockopt", BpfProgType.CgroupSockopt)]
    [InlineData("kprobe", BpfProgType.Kprobe)]
    [InlineData("kretprobe", BpfProgType.Kprobe)]
    [InlineData("kprobe.multi/do_unlinkat", BpfProgType.Kprobe)]
    [InlineData("kretprobe.multi/tcp_*", BpfProgType.Kprobe)]
    [InlineData("kprobe.multi", BpfProgType.Kprobe)]
    [InlineData("uprobe.multi/usr/lib/libc.so.6:malloc*", BpfProgType.Kprobe)]
    [InlineData("uretprobe.multi", BpfProgType.Kprobe)]
    [InlineData("usdt/usr/lib/libc.so.6:libc:setjmp", BpfProgType.Kprobe)]
    [InlineData("usdt", BpfProgType.Kprobe)]
    [InlineData("sockops", BpfProgType.SockOps)]
    [InlineData("socket", BpfProgType.SocketFilter)]
    [InlineData("sk_msg", BpfProgType.SkMsg)]
    [InlineData("sk_skb", BpfProgType.SkSkb)]
    [InlineData("sk_skb/stream_parser", BpfProgType.SkSkb)]
    [InlineData("sk_skb/stream_verdict", BpfProgType.SkSkb)]
    [InlineData("sk_skb/verdict", BpfProgType.SkSkb)]
    [InlineData("sk_reuseport", BpfProgType.SkReuseport)]
    [InlineData("sk_reuseport/migrate", BpfProgType.SkReuseport)]
    [InlineData("sk_lookup", BpfProgType.SkLookup)]
    [InlineData("flow_dissector", BpfProgType.FlowDissector)]
    [InlineData("lwt_in", BpfProgType.LwtIn)]
    [InlineData("lwt_out", BpfProgType.LwtOut)]
    [InlineData("lwt_xmit", BpfProgType.LwtXmit)]
    [InlineData("lwt_seg6local", BpfProgType.LwtSeg6Local)]
    [InlineData("lirc_mode2", BpfProgType.LircMode2)]
    [InlineData("netfilter", BpfProgType.Netfilter)]
    [InlineData("raw_tp/sched_process_exec", BpfProgType.RawTracepoint)]
    [InlineData("raw_tracepoint/sched_process_exec", BpfProgType.RawTracepoint)]
    [InlineData("raw_tp", BpfProgType.RawTracepoint)]
    [InlineData("raw_tp.w/bpf_test_finish", BpfProgType.RawTracepointWritable)]
    [InlineData("raw_tracepoint.w", BpfProgType.RawTracepointWritable)]
    [InlineData("tp_btf/sched_process_exec", BpfProgType.Tracing)]
    [InlineData("fmod_ret/security_file_open", BpfProgType.Tracing)]
    [InlineData("fmod_ret.s/security_file_open", BpfProgType.Tracing)]
    [InlineData("iter/task", BpfProgType.Tracing)]
    [InlineData("iter.s/task_file", BpfProgType.Tracing)]
    [InlineData("lsm/file_open", BpfProgType.Lsm)]
    [InlineData("lsm.s/file_open", BpfProgType.Lsm)]
    [InlineData("lsm_cgroup/socket_bind", BpfProgType.Lsm)]
    [InlineData("syscall", BpfProgType.Syscall)]
    [InlineData("perf_event", BpfProgType.PerfEvent)]
    [InlineData("struct_ops/nbpf_init", BpfProgType.StructOps)]
    [InlineData("struct_ops.s/nbpf_init", BpfProgType.StructOps)]
    [InlineData("struct_ops", BpfProgType.StructOps)]
    [InlineData("struct_ops.s", BpfProgType.StructOps)]
    [InlineData("kprobe.session/do_unlinkat", BpfProgType.Kprobe)]
    [InlineData("kprobe.session", BpfProgType.Kprobe)]
    [InlineData("uprobe.session/usr/lib/libc.so.6:malloc", BpfProgType.Kprobe)]
    public void Known_section_names_resolve_to_their_program_type(string section, BpfProgType expected)
    {
        Assert.True(ProgSections.TryResolve(section, out var type));
        Assert.Equal(expected, type);
    }

    [Theory]
    // Look-alikes of the exact names and of the prefixes.
    [InlineData("xdp.fragsfoo")]
    [InlineData("kprobes")]
    [InlineData("usdtfoo")]
    [InlineData("xdpfoo")]
    [InlineData("xdp_drop")]
    [InlineData("tracepoint")]
    [InlineData("tp")]
    // Matching is ordinal: libbpf section names are case-sensitive.
    [InlineData("XDP")]
    [InlineData("Tracepoint/syscalls/sys_enter_execve")]
    // Families nBPF doesn't load yet.
    [InlineData("cgroup_skb")]
    [InlineData("cgroup_skb/forward")]
    [InlineData("cgroup")]
    [InlineData("cgroup/connect")]
    // Program types nBPF does not load yet, and look-alikes of the ones it does.
    [InlineData("sockops/")]
    [InlineData("sk_skb/stream")]
    [InlineData("tc/forward")]
    // The BTF-typed ones are nothing without what they attach to.
    [InlineData("fmod_ret")]
    [InlineData("tp_btf")]
    [InlineData("lsm")]
    [InlineData("iter")]
    [InlineData("syscall/bpf")]
    [InlineData("perf_event/cpu")]
    [InlineData(".struct_ops")]
    [InlineData("freplace.s/packet_verdict")]
    [InlineData("tcx")]
    [InlineData("")]
    public void Unknown_section_names_are_rejected(string section)
    {
        Assert.False(ProgSections.TryResolve(section, out _));
    }

    [Theory]
    [InlineData("sk_lookup", (uint)BpfAttachType.SkLookup)]
    [InlineData("netkit/primary", (uint)BpfAttachType.NetkitPrimary)]
    [InlineData("netkit/peer", (uint)BpfAttachType.NetkitPeer)]
    [InlineData("netfilter", (uint)BpfAttachType.Netfilter)]
    [InlineData("sk_reuseport/migrate", (uint)BpfAttachType.SkReuseportSelectOrMigrate)]
    // The kernel fills in the plain reuseport one, and the parts of a sockmap and a cgroup_skb with no direction are named where they are attached.
    [InlineData("sk_reuseport", 0u)]
    [InlineData("sk_skb", 0u)]
    [InlineData("cgroup/skb", 0u)]
    public void A_section_that_needs_an_attach_type_at_load_says_which(string section, uint expected)
    {
        Assert.Equal(expected, ProgSections.ExpectedAttachType(section));
    }

    [Fact]
    public void Supported_name_lists_name_every_entry_once()
    {
        Assert.Equal("'tracepoint/', 'tp/', 'kprobe/', 'kretprobe/', 'uprobe/', 'uretprobe/', 'kprobe.multi/', 'kprobe.session/', 'uprobe.session/', 'kretprobe.multi/', 'uprobe.multi/', " +
            "'uretprobe.multi/', 'usdt/', 'fentry/', 'fentry.s/', 'fexit/', 'fexit.s/', 'xdp/', 'xdp.frags/', " +
            "'raw_tp/', 'raw_tracepoint/', 'raw_tp.w/', 'raw_tracepoint.w/', 'tp_btf/', 'fmod_ret/', 'fmod_ret.s/', 'iter/', 'iter.s/', " +
            "'lsm/', 'lsm.s/', 'lsm_cgroup/', 'struct_ops/', 'struct_ops.s/', 'freplace/'",
            ProgSections.SupportedPrefixes);
        Assert.Equal(
            "'xdp', 'xdp.frags', 'tc/ingress', 'tc/egress', 'tcx/ingress', 'tcx/egress', 'tc', 'classifier', 'netkit/primary', 'netkit/peer', " +
            "'kprobe', 'kretprobe', 'uprobe', 'uretprobe', 'kprobe.multi', 'kprobe.session', 'uprobe.session', 'kretprobe.multi', 'uprobe.multi', 'uretprobe.multi', 'usdt', " +
            "'socket', 'sk_msg', 'sk_skb', 'sk_skb/stream_parser', 'sk_skb/stream_verdict', 'sk_skb/verdict', 'sk_reuseport', 'sk_reuseport/migrate', " +
            "'sk_lookup', 'flow_dissector', 'lwt_in', 'lwt_out', 'lwt_xmit', 'lwt_seg6local', 'lirc_mode2', 'netfilter', 'cgroup/skb', " +
            "'cgroup_skb/ingress', 'cgroup_skb/egress', 'cgroup/sock_create', " +
            "'cgroup/sock', 'cgroup/post_bind4', 'cgroup/post_bind6', 'cgroup/dev', 'sockops', 'cgroup/sysctl', " +
            "'cgroup/bind4', 'cgroup/bind6', 'cgroup/connect4', 'cgroup/connect6', 'cgroup/sendmsg4', " +
            "'cgroup/sendmsg6', 'cgroup/recvmsg4', 'cgroup/recvmsg6', 'cgroup/sock_release', 'cgroup/getpeername4', " +
            "'cgroup/getpeername6', 'cgroup/getsockname4', 'cgroup/getsockname6', 'cgroup/connect_unix', 'cgroup/sendmsg_unix', " +
            "'cgroup/recvmsg_unix', 'cgroup/getpeername_unix', 'cgroup/getsockname_unix', 'cgroup/getsockopt', 'cgroup/setsockopt', " +
            "'raw_tp', 'raw_tracepoint', 'raw_tp.w', 'raw_tracepoint.w', 'syscall', 'perf_event', 'struct_ops', 'struct_ops.s', 'freplace'",
            ProgSections.SupportedFixedNames);
    }
}
