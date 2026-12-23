using Nbpf.Core.Native;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// The section names of the tracing program types, as libbpf spells them (see <see cref="ProgSections"/>): raw tracepoints, the BTF-typed programs
/// (<c>tp_btf</c>, <c>fmod_ret</c>, iterators, LSM), syscall, perf_event, struct_ops and freplace programs.
/// </summary>
internal static class TracingSections
{
    internal static readonly (string Prefix, BpfProgType Type)[] Prefixes =
    [
        ("raw_tp/", BpfProgType.RawTracepoint),
        ("raw_tracepoint/", BpfProgType.RawTracepoint),
        ("raw_tp.w/", BpfProgType.RawTracepointWritable),
        ("raw_tracepoint.w/", BpfProgType.RawTracepointWritable),
        ("tp_btf/", BpfProgType.Tracing),
        ("fmod_ret/", BpfProgType.Tracing),
        ("fmod_ret.s/", BpfProgType.Tracing),
        ("iter/", BpfProgType.Tracing),
        ("iter.s/", BpfProgType.Tracing),
        ("lsm/", BpfProgType.Lsm),
        ("lsm.s/", BpfProgType.Lsm),
        ("lsm_cgroup/", BpfProgType.Lsm),
        ("struct_ops/", BpfProgType.StructOps),
        ("struct_ops.s/", BpfProgType.StructOps),
        ("freplace/", BpfProgType.Ext),
    ];

    internal static readonly (string Name, BpfProgType Type)[] Fixed =
    [
        ("raw_tp", BpfProgType.RawTracepoint),
        ("raw_tracepoint", BpfProgType.RawTracepoint),
        ("raw_tp.w", BpfProgType.RawTracepointWritable),
        ("raw_tracepoint.w", BpfProgType.RawTracepointWritable),
        ("syscall", BpfProgType.Syscall),
        ("perf_event", BpfProgType.PerfEvent),
        ("struct_ops", BpfProgType.StructOps),
        ("struct_ops.s", BpfProgType.StructOps),
        ("freplace", BpfProgType.Ext),
    ];
}
