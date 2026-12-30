using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

[InlineArray(100)]
public struct SelftestStackTrace
{
    private ulong _first;
}

/// <summary>A <c>struct bpf_stack_build_id</c>: 32 bytes.</summary>
public struct SelftestBuildIdEntry
{
    public ulong Status, BuildIdLow, BuildIdHigh, OffsetOrIp;
}

[InlineArray(100)]
public struct SelftestBuildIdTrace
{
    private SelftestBuildIdEntry _first;
}

/// <summary>The selftest's <c>struct stack_trace_t</c>.</summary>
public struct SelftestStacks
{
    public int Pid;
    public int KernelStackSize;
    public int UserStackSize;
    public int UserStackBuildIdSize;
    public SelftestStackTrace KernelStack;
    public SelftestStackTrace UserStack;
    public SelftestBuildIdTrace UserStackBuildId;
}

/// <summary>
/// <c>test_get_stack_rawtp.c</c> (<c>bpf_prog1</c>), at Linux v6.12: stacks written by a helper into parts of a large map value, each part's address and size
/// checked against the value's bounds by the verifier, and the whole value sent to the host. The selftest's second half, which writes a second buffer at the
/// offset the first stack's length gives, is not here: the compiler has no variable offsets into a map value.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SelftestGetStack
{
    [MaxEntries(2)] static PerfEventArray perfmap;
    [MaxEntries(1)] static PerCpuArrayMap<uint, SelftestStacks> stackdata;

    [RawTracepoint("sys_enter")]
    public static int Collect(RawTracepointContext ctx)
    {
        var data = stackdata.Lookup(0);
        if (data.IsNull)
            return 0;

        data.Value.Pid = (int)Bpf.GetCurrentPidTgid();
        data.Value.KernelStackSize = (int)Bpf.GetStack(ctx, ref data.Value.KernelStack, 0);
        data.Value.UserStackSize = (int)Bpf.GetStack(ctx, ref data.Value.UserStack, GetStackFlags.UserStack);
        data.Value.UserStackBuildIdSize = (int)Bpf.GetStack(ctx, ref data.Value.UserStackBuildId, GetStackFlags.UserStack | GetStackFlags.UserBuildId);
        perfmap.Output(ctx, in data.Value);
        return 0;
    }
}
