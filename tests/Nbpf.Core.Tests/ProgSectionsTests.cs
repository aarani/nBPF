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
    [InlineData("tc/forward")]
    [InlineData("fmod_ret/do_unlinkat")]
    [InlineData("fentry.s/do_unlinkat")]
    [InlineData("tcx")]
    [InlineData("")]
    public void Unknown_section_names_are_rejected(string section)
    {
        Assert.False(ProgSections.TryResolve(section, out _));
    }

    [Fact]
    public void Supported_name_lists_name_every_entry_once()
    {
        Assert.Equal("'tracepoint/', 'tp/', 'kprobe/', 'kretprobe/', 'uprobe/', 'uretprobe/', 'fentry/', 'fexit/', 'xdp/'",
            ProgSections.SupportedPrefixes);
        Assert.Equal(
            "'xdp', 'cgroup_skb/ingress', 'cgroup_skb/egress', 'tc/ingress', 'tc/egress', " +
            "'tcx/ingress', 'tcx/egress', 'tc', 'classifier', 'uprobe', 'uretprobe'",
            ProgSections.SupportedFixedNames);
    }
}
