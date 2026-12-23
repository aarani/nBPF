using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

internal static unsafe partial class PerfEvent
{
    internal const uint TypeHardware = 0, TypeSoftware = 1;

    /// <summary>PERF_SAMPLE_RAW: a sample is the bytes a program wrote.</summary>
    private const ulong SampleRaw = 1u << 10;

    /// <summary>PERF_COUNT_SW_BPF_OUTPUT: the event bpf_perf_event_output writes into.</summary>
    private const ulong BpfOutput = 10;

    /// <summary>The event of <paramref name="type"/> and <paramref name="config"/> on one CPU, for every process.</summary>
    internal static PerfEventHandle OpenCounter(uint type, ulong config, int cpu)
    {
        var attr = new PerfEventAttr { Type = type, Size = (uint)sizeof(PerfEventAttr), Config = config };
        return Open(&attr, cpu);
    }

    /// <summary>An event programs write records to, that wakes its reader at every one.</summary>
    internal static PerfEventHandle OpenOutput(int cpu)
    {
        var attr = new PerfEventAttr
        {
            Type = TypeSoftware,
            Size = (uint)sizeof(PerfEventAttr),
            Config = BpfOutput,
            SamplePeriod = 1,
            SampleType = SampleRaw,
            WakeupEvents = 1,
        };
        return Open(&attr, cpu);
    }

    private static PerfEventHandle Open(PerfEventAttr* attr, int cpu)
    {
        if (PerfEventOpenNr < 0)
            throw new PlatformNotSupportedException($"No __NR_perf_event_open known for {RuntimeInformation.ProcessArchitecture}.");

        long result = Syscall(PerfEventOpenNr, attr, pid: -1, cpu, groupFd: -1, PERF_FLAG_FD_CLOEXEC);
        if (result < 0)
        {
            int errno = Marshal.GetLastPInvokeError();
            throw BpfSyscall.TranslateError(errno, $"perf_event_open (type {attr->Type}, config {attr->Config}, CPU {cpu})");
        }

        var handle = new PerfEventHandle();
        handle.SetFd((int)result);
        return handle;
    }

    /// <summary>The CPUs that are online, from sysfs ("0-3,5").</summary>
    internal static List<int> OnlineCpus()
    {
        var cpus = new List<int>();
        foreach (var range in File.ReadAllText("/sys/devices/system/cpu/online").Trim().Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var ends = range.Split('-');
            var first = int.Parse(ends[0], System.Globalization.CultureInfo.InvariantCulture);
            var last = ends.Length == 2 ? int.Parse(ends[1], System.Globalization.CultureInfo.InvariantCulture) : first;
            for (var cpu = first; cpu <= last; cpu++)
                cpus.Add(cpu);
        }

        return cpus;
    }
}
