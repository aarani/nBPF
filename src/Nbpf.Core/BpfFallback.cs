namespace Nbpf.Core;

/// <summary>What the loader did in place of what it tries first (see <see cref="BpfFallback"/>).</summary>
public enum BpfFallbackKind
{
    /// <summary>An XDP or tc program attached over netlink, not with a bpf_link. The attachment belongs to the interface and outlives the process.</summary>
    NetlinkAttach,

    /// <summary>A cgroup, sockmap or flow dissector program attached with <c>BPF_PROG_ATTACH</c>, not with a bpf_link. The attachment outlives the process.</summary>
    ProgAttach,

    /// <summary>A program put on a perf event with an ioctl, not with a perf-event bpf_link.</summary>
    PerfEventIoctl,

    /// <summary>A program attached with a probe for each function, not with one multi-probe link.</summary>
    ProbePerFunction,

    /// <summary>A struct_ops implementation registered by its map alone, not with a bpf_link.</summary>
    StructOpsWithoutLink,

    /// <summary>An freplace program attached with <c>BPF_RAW_TRACEPOINT_OPEN</c>, not with a link that names its target.</summary>
    FreplaceWithoutLink,

    /// <summary>A netlink or <c>BPF_PROG_ATTACH</c> attachment replaced or removed without the kernel checking which program was there.</summary>
    UncheckedReplace,

    /// <summary>A USDT probe's arguments found by the probe's address, as the kernel has no BPF cookies to find them by.</summary>
    UsdtWithoutCookies,

    /// <summary>A program of a multi-probe section loaded as a plain kprobe program, as the kernel has no multi-probe link for it.</summary>
    PlainKprobeLoad,

    /// <summary>A helper call rewritten to an older helper that does the same (<c>bpf_probe_read_kernel</c> to <c>bpf_probe_read</c>).</summary>
    HelperReplaced,

    /// <summary>The object's BTF rewritten for a kernel that does not know some of its records.</summary>
    BtfRewritten,

    /// <summary>The object loaded without its BTF, which the kernel refused: no source lines in the verifier's log, and no types on maps.</summary>
    BtfNotLoaded,

    /// <summary>A <c>.percpu</c> section's map not made, as the kernel has no per-CPU global data.</summary>
    PerCpuDataNotCreated,

    /// <summary>A global-data section not mapped into this process, so that its globals are read and written through map syscalls.</summary>
    GlobalsNotMapped,

    /// <summary>An arena's global variables put at the start of the arena, not at its end.</summary>
    ArenaDataAtStart,

    /// <summary>A kernel function found by the name it had before 7.0 (with an <c>_impl</c> suffix).</summary>
    KfuncImplName,

    /// <summary>A weak <c>__ksym</c> or <c>__kconfig</c> symbol the kernel does not have, left zero for the program's own check to skip.</summary>
    WeakSymbolMissing,

    /// <summary>A map's batch operations done one key at a time, as the kernel has no batch command for the map.</summary>
    MapOperationsOneByOne,
}

/// <summary>
/// One fallback the loader took: what it did because the kernel has not what it tries first. Reported to <see cref="ObjectFile.BpfLoadOptions.OnFallback"/>,
/// for a load and for what is done later with the programs and maps of the loaded object, so that an application can log it without the loader depending on a
/// logging library.
/// </summary>
/// <param name="Kind">Which fallback.</param>
/// <param name="Subject">The program, map or struct_ops implementation it was taken for, by its name in the object; null when it is about the object as a whole.</param>
/// <param name="Message">A sentence that says what was done instead of what, and why.</param>
public sealed record BpfFallback(BpfFallbackKind Kind, string? Subject, string Message);
