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
    public void Known_section_names_resolve_to_their_program_type(string section, BpfProgType expected)
    {
        Assert.True(ProgSections.TryResolve(section, out var type));
        Assert.Equal(expected, type);
    }

    [Theory]
    // Multi-buffer XDP: loading it as plain XDP would drop the BPF_F_XDP_HAS_FRAGS
    // flag it needs, so until frags are supported it must be refused, not matched by
    // the "xdp" name.
    [InlineData("xdp.frags")]
    [InlineData("xdp.frags/drop_udp")]
    // Look-alikes of the exact name and of the prefixes.
    [InlineData("xdpfoo")]
    [InlineData("xdp_drop")]
    [InlineData("tracepoint")]
    [InlineData("tp")]
    // Matching is ordinal: libbpf section names are case-sensitive.
    [InlineData("XDP")]
    [InlineData("Tracepoint/syscalls/sys_enter_execve")]
    // Families nBPF doesn't load yet.
    [InlineData("usdt/usr/lib/libc.so.6:libc:setjmp")]
    [InlineData("kprobe")]
    [InlineData("cgroup_skb")]
    [InlineData("cgroup_skb/forward")]
    [InlineData("cgroup")]
    [InlineData("cgroup/connect")]
    // cgroup hooks newer than 5.4, nBPF's floor, aren't loaded yet.
    [InlineData("cgroup/sock_release")]
    [InlineData("cgroup/getpeername4")]
    [InlineData("cgroup/connect_unix")]
    // Cgroup program types nBPF doesn't load yet.
    [InlineData("cgroup/getsockopt")]
    [InlineData("sockops")]
    [InlineData("tc/forward")]
    [InlineData("fmod_ret/do_unlinkat")]
    [InlineData("kprobe.multi/do_unlinkat")]
    [InlineData("tcx")]
    [InlineData("")]
    public void Unknown_section_names_are_rejected(string section)
    {
        Assert.False(ProgSections.TryResolve(section, out _));
    }

    [Fact]
    public void Supported_name_lists_name_every_entry_once()
    {
        Assert.Equal("'tracepoint/', 'tp/', 'kprobe/', 'kretprobe/', 'uprobe/', 'uretprobe/', 'fentry/', 'fentry.s/', 'fexit/', 'fexit.s/', 'xdp/'",
            ProgSections.SupportedPrefixes);
        Assert.Equal(
            "'xdp', 'tc/ingress', 'tc/egress', 'tcx/ingress', 'tcx/egress', 'tc', 'classifier', " +
            "'uprobe', 'uretprobe', 'cgroup_skb/ingress', 'cgroup_skb/egress', 'cgroup/sock_create', " +
            "'cgroup/sock', 'cgroup/post_bind4', 'cgroup/post_bind6', 'cgroup/dev', 'cgroup/sysctl', " +
            "'cgroup/bind4', 'cgroup/bind6', 'cgroup/connect4', 'cgroup/connect6', 'cgroup/sendmsg4', " +
            "'cgroup/sendmsg6', 'cgroup/recvmsg4', 'cgroup/recvmsg6'",
            ProgSections.SupportedFixedNames);
    }
}
