using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

internal static unsafe partial class PerfEvent
{
    /// <summary>perf_event_attr's freq bit: sample_period holds a frequency.</summary>
    private const ulong AttrFreq = 1UL << 10;

    /// <summary>Opens a sampling event, enabled: the new fd, or the negated errno.</summary>
    internal static int TryOpenSampling(uint type, ulong config, ulong period, ulong frequency, int pid, int cpu)
    {
        if (PerfEventOpenNr < 0)
            throw new PlatformNotSupportedException(
                $"No __NR_perf_event_open known for {RuntimeInformation.ProcessArchitecture}.");

        var attr = new PerfEventAttr
        {
            Type = type,
            Size = (uint)sizeof(PerfEventAttr),
            Config = config,
            SamplePeriod = frequency != 0 ? frequency : period,
            Flags = frequency != 0 ? AttrFreq : 0,
        };
        long result = Syscall(PerfEventOpenNr, &attr, pid, cpu, groupFd: -1, PERF_FLAG_FD_CLOEXEC);
        return result >= 0 ? (int)result : -Marshal.GetLastPInvokeError();
    }
}
