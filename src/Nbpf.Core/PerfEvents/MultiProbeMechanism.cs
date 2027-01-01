namespace Nbpf.Core;

/// <summary>How a program is attached to many functions at once (docs/attach/kprobe-multi-and-uprobe-multi.md).</summary>
public enum MultiProbeMechanism
{
    /// <summary>One multi-probe link where the program was loaded for it and the kernel has it, a probe for each function otherwise.</summary>
    Auto = 0,

    /// <summary>One kprobe_multi (Linux 5.18) or uprobe_multi (6.6) link, for a program loaded from a <c>.multi</c> section.</summary>
    Link,

    /// <summary>A probe of its own for each function, as AttachKprobe and AttachUprobe make them.</summary>
    PerProbe,
}
