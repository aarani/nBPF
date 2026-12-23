using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A cycle counter of the calling thread whose samples carry the branches it took, which the loader's <c>PerfEventOptions</c> does not ask for. Only a CPU
/// with branch records can open one (Intel's LBR, and like it); virtual machines usually have none.
/// </summary>
internal static class BranchSamplingEvent
{
    // linux/perf_event.h: PERF_ATTR_SIZE_VER2 (up to branch_sample_type), PERF_SAMPLE_BRANCH_STACK, PERF_SAMPLE_BRANCH_USER and _ANY, PERF_FLAG_FD_CLOEXEC.
    private const int AttrSize = 80;
    private const ulong SampleBranchStack = 1 << 11, BranchUser = 1 << 0, BranchAny = 1 << 3, FdCloexec = 1 << 3;

    /// <summary>The event's fd, or the negated errno.</summary>
    internal static int Open()
    {
        var attr = new byte[AttrSize]; // type PERF_TYPE_HARDWARE and config PERF_COUNT_HW_CPU_CYCLES are both 0
        BinaryPrimitives.WriteUInt32LittleEndian(attr.AsSpan(4), AttrSize);
        BinaryPrimitives.WriteUInt64LittleEndian(attr.AsSpan(16), 100_000); // sample_period
        BinaryPrimitives.WriteUInt64LittleEndian(attr.AsSpan(24), SampleBranchStack);
        BinaryPrimitives.WriteUInt64LittleEndian(attr.AsSpan(72), BranchUser | BranchAny); // branch_sample_type
        var number = RuntimeInformation.ProcessArchitecture switch { Architecture.X64 => 298L, Architecture.Arm64 => 241L, var other => throw new PlatformNotSupportedException($"{other}") };
        var fd = syscall(number, attr, pid: 0, cpu: -1, groupFd: -1, FdCloexec);
        return fd >= 0 ? (int)fd : -Marshal.GetLastPInvokeError();
    }

    /// <summary>Why this machine cannot sample branches, or null if it can.</summary>
    internal static string? SkipReason()
    {
        if (!OperatingSystem.IsLinux())
            return "perf_event_open requires Linux";
        var fd = Open();
        if (fd < 0)
            return $"this machine cannot sample branches (perf_event_open: errno {-fd}): it needs a CPU with branch records, which virtual machines usually lack";
        _ = close(fd);
        return null;
    }

    [DllImport("libc", SetLastError = true)]
    private static extern long syscall(long number, byte[] attr, int pid, int cpu, int groupFd, ulong flags);

    [DllImport("libc")]
    private static extern int close(int fd);
}
