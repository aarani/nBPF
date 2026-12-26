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

    /// <summary>A kprobe_multi program that runs on entry to a function and again on its return, <c>kprobe.session</c> (Linux 6.12).</summary>
    KprobeSession,

    /// <summary>The same on user-space code, <c>uprobe.session</c> (Linux 6.13).</summary>
    UprobeSession,

    /// <summary>The kernel says which module a BTF object is of, so that types and functions of modules are found and programs attach to them (Linux 5.11).</summary>
    ModuleBtf,

    /// <summary>A program calls a kfunc of a kernel module (Linux 5.16).</summary>
    ModuleKfunc,

    /// <summary>A struct_ops map implements a structure of a kernel module (Linux 6.9).</summary>
    ModuleStructOps,
}
