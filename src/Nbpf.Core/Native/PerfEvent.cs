using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

/// <summary>
/// perf_event_open(2) and the two ioctls that put a BPF program on a perf event, the
/// pre-bpf_link way to attach tracepoint, kprobe and uprobe programs (docs/attach/tracepoints-kprobes-uprobes.md).
/// Their perf events are opened here.
/// </summary>
internal static unsafe partial class PerfEvent
{
    // linux/perf_event.h
    private const uint PERF_TYPE_TRACEPOINT = 2;
    private const uint PERF_FLAG_FD_CLOEXEC = 8;

    /// <summary>_IO('$', 0): start counting, i.e. start running the program.</summary>
    internal const nuint PERF_EVENT_IOC_ENABLE = 0x2400;

    /// <summary>_IOW('$', 8, __u32): attach the BPF program whose fd is the argument.</summary>
    internal const nuint PERF_EVENT_IOC_SET_BPF = 0x40042408;

    // __NR_perf_event_open differs per architecture, like __NR_bpf.
    private static readonly long PerfEventOpenNr = RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => 298,
        Architecture.Arm64 => 241,
        _ => -1,
    };

    /// <summary>
    /// struct perf_event_attr as of PERF_ATTR_SIZE_VER1 (72 bytes, Linux 2.6.39), the
    /// first size with config2, which kprobe events need. Later fields read as zero,
    /// which is what an event for BPF wants: no sampling, enabled from the start.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PerfEventAttr
    {
        public uint Type;
        public uint Size;
        public ulong Config;        // for PERF_TYPE_TRACEPOINT: the tracepoint id
        public ulong SamplePeriod;
        public ulong SampleType;
        public ulong ReadFormat;
        public ulong Flags;         // disabled, inherit, ... bitfield; all clear
        public uint WakeupEvents;
        public uint BpType;
        public ulong Config1;       // kprobe/uprobe: pointer to the function name / binary path
        public ulong Config2;       // kprobe/uprobe: offset into the function / file
    }

    [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static partial long Syscall(long number, PerfEventAttr* attr, int pid, int cpu, int groupFd, ulong flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int fd, nuint request, nint argument);

    /// <summary>
    /// Opens a perf event on tracepoint <paramref name="tracepointId"/>: the new fd,
    /// or the negated errno. Like libbpf it uses pid -1 and cpu 0: for a tracepoint
    /// carrying a BPF program, that one event runs the program on every CPU and in
    /// every process.
    /// </summary>
    internal static int TryOpenTracepoint(uint tracepointId)
    {
        if (PerfEventOpenNr < 0)
            throw new PlatformNotSupportedException(
                $"No __NR_perf_event_open known for {RuntimeInformation.ProcessArchitecture}.");

        var attr = new PerfEventAttr
        {
            Type = PERF_TYPE_TRACEPOINT,
            Size = (uint)sizeof(PerfEventAttr),
            Config = tracepointId,
        };
        long result = Syscall(PerfEventOpenNr, &attr, pid: -1, cpu: 0, groupFd: -1, PERF_FLAG_FD_CLOEXEC);
        return result >= 0 ? (int)result : -Marshal.GetLastPInvokeError();
    }

    /// <summary>
    /// A dynamic-probe PMU's perf event type, and the config bit that makes a probe a
    /// return probe. <paramref name="pmu"/> is "kprobe" or "uprobe" (4.17+): its sysfs
    /// directory's "type" file holds the type, and format/retprobe reads "config:&lt;bit&gt;"
    /// (bit 0 on every kernel so far).
    /// </summary>
    internal static (uint Type, int RetprobeBit) ProbePmu(string pmu)
    {
        string directory = $"/sys/bus/event_source/devices/{pmu}";
        string typePath = Path.Combine(directory, "type");
        if (!File.Exists(typePath))
            throw new BpfFeatureUnsupportedException(
                $"the perf {pmu} PMU ({directory}; needs CONFIG_{pmu.ToUpperInvariant()}_EVENTS)", "4.17", errno: 2);

        uint type = uint.Parse(File.ReadAllText(typePath).Trim(), System.Globalization.CultureInfo.InvariantCulture);

        int bit = 0;
        string retprobePath = Path.Combine(directory, "format", "retprobe");
        if (File.Exists(retprobePath))
        {
            string format = File.ReadAllText(retprobePath).Trim(); // "config:0"
            if (!format.StartsWith("config:", StringComparison.Ordinal) ||
                !int.TryParse(format["config:".Length..], out bit) || bit is < 0 or > 63)
                throw new InvalidDataException($"Unexpected {pmu} retprobe format '{format}' in {retprobePath}.");
        }
        return (type, bit);
    }

    /// <summary>
    /// Opens a probe perf event through a dynamic-probe PMU: the new fd, or the negated
    /// errno. For kprobes, <paramref name="target"/> is the kernel function and
    /// <paramref name="offset"/> the offset into it; for uprobes, the binary's path and the
    /// file offset of the probed instruction. <paramref name="config"/> carries the retprobe
    /// bit for a return probe. The kernel creates the probe itself; nothing is written to
    /// tracefs. <paramref name="pid"/> -1 means every process (and, as for tracepoints,
    /// cpu 0); otherwise only that process, on any cpu.
    /// </summary>
    internal static int TryOpenProbe(uint pmuType, ulong config, string target, ulong offset, int pid = -1)
    {
        if (PerfEventOpenNr < 0)
            throw new PlatformNotSupportedException(
                $"No __NR_perf_event_open known for {RuntimeInformation.ProcessArchitecture}.");

        // On the heap: a target is as long as its caller makes it. The last byte stays 0.
        var name = new byte[System.Text.Encoding.UTF8.GetByteCount(target) + 1];
        System.Text.Encoding.UTF8.GetBytes(target, name);

        fixed (byte* namePtr = name)
        {
            var attr = new PerfEventAttr
            {
                Type = pmuType,
                Size = (uint)sizeof(PerfEventAttr),
                Config = config,
                Config1 = (ulong)namePtr,
                Config2 = offset,
            };
            long result = Syscall(PerfEventOpenNr, &attr, pid, cpu: pid == -1 ? 0 : -1, groupFd: -1, PERF_FLAG_FD_CLOEXEC);
            return result >= 0 ? (int)result : -Marshal.GetLastPInvokeError();
        }
    }

    /// <summary>One ioctl on a perf event fd: 0, or the negated errno.</summary>
    internal static int TryIoctl(PerfEventHandle perfEvent, nuint request, nint argument)
    {
        int result = ioctl(perfEvent.Fd, request, argument);
        return result >= 0 ? result : -Marshal.GetLastPInvokeError();
    }
}

/// <summary>A perf event's file descriptor. Closing it removes the event, and with
/// it any BPF program attached through PERF_EVENT_IOC_SET_BPF.</summary>
internal sealed class PerfEventHandle : BpfFdHandle { }
