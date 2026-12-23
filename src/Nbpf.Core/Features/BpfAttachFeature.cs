namespace Nbpf.Core;

/// <summary>A way of loading or attaching a program that not every kernel has (DESIGN §4.5).</summary>
public enum BpfAttachFeature
{
    /// <summary>A kprobe_multi link: one program on many kernel functions (Linux 5.18, CONFIG_FPROBE).</summary>
    KprobeMulti,

    /// <summary>A uprobe_multi link: one program on many places in a binary (Linux 6.6), with a process filter that takes a whole process.</summary>
    UprobeMulti,

    /// <summary>A bpf_link on a perf event that gives its program a cookie (Linux 5.15).</summary>
    PerfLinkCookie,

    /// <summary>XDP programs that take packets in several buffers, <c>xdp.frags</c> (Linux 5.18).</summary>
    XdpFrags,
}
