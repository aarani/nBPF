using System.Runtime.InteropServices;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>enum perf_type_id: the kinds of event perf_event_open knows by number. A PMU of the machine has a type of its own, in its sysfs directory.</summary>
public enum PerfEventType : uint
{
    Hardware = 0,
    Software = 1,
    HardwareCache = 3,
    Raw = 4,
}

/// <summary>
/// The perf event a perf_event program samples: what is counted, how often the program runs, and where. Give <see cref="SamplePeriod"/> or
/// <see cref="SampleFrequency"/>. With neither <see cref="ThreadId"/> nor <see cref="Cpu"/>, every online CPU is sampled.
/// </summary>
public sealed record PerfEventOptions
{
    public PerfEventType Type { get; init; } = PerfEventType.Software;

    /// <summary>The event of that type: a <see cref="PerfSoftwareEvent"/>, a <see cref="PerfHardwareEvent"/>, or what the type's own encoding says.</summary>
    public ulong Config { get; init; } = (ulong)PerfSoftwareEvent.CpuClock;

    /// <summary>Run the program every this many events.</summary>
    public ulong SamplePeriod { get; init; }

    /// <summary>Run the program about this many times a second, the kernel adjusting the period (kernel.perf_event_max_sample_rate caps it).</summary>
    public ulong SampleFrequency { get; init; }

    /// <summary>Only this thread (perf_event_open's <c>pid</c>: a process's id is its main thread), on whichever CPU it runs.</summary>
    public int? ThreadId { get; init; }

    /// <summary>Only this CPU.</summary>
    public int? Cpu { get; init; }

    /// <summary>A profiler's event: every CPU, <paramref name="frequency"/> times a second.</summary>
    public static PerfEventOptions CpuClock(ulong frequency = 99) => new() { SampleFrequency = frequency };

    /// <summary>One of the kernel's events, every <paramref name="period"/> of them.</summary>
    public static PerfEventOptions Software(PerfSoftwareEvent e, ulong period = 1) => new() { Config = (ulong)e, SamplePeriod = period };

    /// <summary>One of the CPU's events, about <paramref name="frequency"/> times a second.</summary>
    public static PerfEventOptions Hardware(PerfHardwareEvent e, ulong frequency = 99) =>
        new() { Type = PerfEventType.Hardware, Config = (ulong)e, SampleFrequency = frequency };
}

/// <summary>
/// A perf_event program on the perf events it was given: one, or one on each CPU. <see cref="Dispose"/> closes them, which detaches it; so does
/// the process ending.
/// </summary>
public sealed class PerfEventProgramAttachment : BpfAttachment
{
    private readonly List<(PerfEventHandle Event, BpfLinkHandle? Link)> _events;

    /// <summary>How the program was put on the events: never <see cref="PerfEventAttachMechanism.Auto"/>.</summary>
    public PerfEventAttachMechanism Mechanism { get; }

    /// <summary>How many events carry the program: the CPUs sampled, or 1.</summary>
    public int EventCount => _events.Count;

    /// <summary>Detached when any of the events' links has lost the program; an event an ioctl put it on has it while it is open.</summary>
    public override BpfAttachmentState QueryState()
    {
        if (_events.Count == 0)
            return BpfAttachmentState.Detached;
        foreach (var (perfEvent, link) in _events)
        {
            var state = link is not null ? LinkState(link) : perfEvent.IsClosed ? BpfAttachmentState.Detached : BpfAttachmentState.Attached;
            if (state != BpfAttachmentState.Attached)
                return state;
        }
        return BpfAttachmentState.Attached;
    }

    // One link is one thing to pin; with a link per CPU there is none that holds the attachment.
    internal override BpfLinkHandle? LinkHandle => _events is [(_, var link)] ? link : null;

    private protected override string WhyNotPinnable => _events.Count == 1
        ? PerfEventAttach.NotPinnable
        : $"This attachment is on {_events.Count} perf events, one for each CPU, and there is no one link to pin: attach on one CPU or thread to pin it.";

    private PerfEventProgramAttachment(List<(PerfEventHandle, BpfLinkHandle?)> events, PerfEventAttachMechanism mechanism)
    {
        _events = events;
        Mechanism = mechanism;
    }

    private static void Require(BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.PerfEvent)
            throw new ArgumentException($"Only perf_event programs sample perf events; this one is {program.Type}.", nameof(program));
    }

    internal static PerfEventProgramAttachment Attach(BpfProgram program, PerfEventOptions options, PerfEventAttachMechanism mechanism)
    {
        Require(program);
        ArgumentNullException.ThrowIfNull(options);
        if ((options.SamplePeriod == 0) == (options.SampleFrequency == 0))
            throw new ArgumentException("Give a sample period or a sample frequency, one of the two.", nameof(options));

        // A thread is followed wherever it runs; without one, an event counts one CPU, so there is one for each.
        int[] cpus = options.Cpu is { } one ? [one] : options.ThreadId is not null ? [-1] : [.. PerfEvent.OnlineCpus()];
        var events = new List<(PerfEventHandle, BpfLinkHandle?)>(cpus.Length);
        var used = PerfEventAttachMechanism.Auto;
        try
        {
            foreach (var cpu in cpus)
            {
                var target = $"perf event {options.Type}/{options.Config}" + (cpu >= 0 ? $" on CPU {cpu}" : "");
                int fd = PerfEvent.TryOpenSampling(
                    (uint)options.Type, options.Config, options.SamplePeriod, options.SampleFrequency, options.ThreadId ?? -1, cpu);
                if (fd < 0)
                    throw PerfEventAttach.OpenError(-fd, target,
                        -fd is 2 or 19 or 95 ? "This machine has no such event; hardware events need a PMU, which virtual machines often lack." : null);

                var handle = new PerfEventHandle();
                handle.SetFd(fd);
                try
                {
                    var (how, link) = PerfEventAttach.Attach(program, handle, mechanism, target);
                    events.Add((handle, link));
                    used = mechanism = how;
                }
                catch
                {
                    handle.Dispose();
                    throw;
                }
            }

            return new PerfEventProgramAttachment(events, used);
        }
        catch
        {
            Close(events);
            throw;
        }
    }

    internal static PerfEventProgramAttachment Attach(BpfProgram program, int perfEventFd, PerfEventAttachMechanism mechanism)
    {
        Require(program);
        ArgumentOutOfRangeException.ThrowIfNegative(perfEventFd);
        var handle = new PerfEventHandle();
        handle.SetFd(perfEventFd);
        try
        {
            var (how, link) = PerfEventAttach.Attach(program, handle, mechanism, $"perf event fd {perfEventFd}");
            // The caller's event may have been opened disabled; a link does not start it.
            if (link is not null)
                PerfEvent.TryIoctl(handle, PerfEvent.PERF_EVENT_IOC_ENABLE, 0);
            return new PerfEventProgramAttachment([(handle, link)], how);
        }
        catch
        {
            handle.SetHandleAsInvalid(); // still the caller's
            throw;
        }
    }

    private static void Close(List<(PerfEventHandle Event, BpfLinkHandle? Link)> events)
    {
        foreach (var (perfEvent, link) in events)
        {
            link?.Dispose();
            perfEvent.Dispose();
        }
    }

    public override void Dispose()
    {
        Close(_events);
        _events.Clear();
    }
}

