using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

/// <summary>
/// perf_event_open(2) and the two ioctls that put a BPF program on a perf event, the
/// pre-bpf_link way to attach tracepoint programs (DESIGN §4.6). Only tracepoint
/// events are opened here.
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
    /// struct perf_event_attr as of PERF_ATTR_SIZE_VER0 (64 bytes), the first and
    /// smallest size every kernel accepts. Later fields read as zero, which is what a
    /// tracepoint event for BPF wants: no sampling, enabled from the start.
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
        public ulong Config1;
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
