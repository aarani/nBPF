namespace Nbpf.Extensions.Hosting;

/// <summary>
/// What the application does with the events of a ring or perf buffer. Register one with
/// <see cref="BpfBuilder{TSkeleton}.AddRingBuffer{TEvent, THandler}(Func{TSkeleton, Nbpf.Core.BpfRingBuf{TEvent}}, Func{TSkeleton, ulong}, Action{BpfEventOptions})"/>
/// or <see cref="BpfBuilder{TSkeleton}.AddPerfBuffer{TEvent, THandler}(Func{TSkeleton, Nbpf.Core.ObjectFile.BpfObjectMap}, Action{BpfEventOptions})"/>; it is a
/// singleton of the container.
/// </summary>
/// <typeparam name="TEvent">The event the program writes.</typeparam>
public interface IBpfEventHandler<TEvent> where TEvent : unmanaged
{
    /// <summary>
    /// Handles one event. The events of a buffer come one at a time, in the order they are read; a handler that is slow fills the buffer, and what does not
    /// fit is lost. <paramref name="cancellationToken"/> is cancelled only when the host's shutdown runs out of time: stopping the host takes no more events,
    /// and lets the one in hand finish.
    /// </summary>
    ValueTask HandleAsync(TEvent bpfEvent, CancellationToken cancellationToken);
}

/// <summary>What to do when a handler throws. Either way the failure is logged and counted (<see cref="BpfMetrics.HandlerErrors"/>).</summary>
public enum BpfHandlerErrorBehavior
{
    /// <summary>Go on with the next event. The one that failed is not handled again.</summary>
    Continue,

    /// <summary>Stop the host.</summary>
    StopHost,
}

/// <summary>How the events of one buffer are read.</summary>
public sealed class BpfEventOptions
{
    /// <summary>What to do when the handler throws; <see cref="BpfHandlerErrorBehavior.Continue"/> by default.</summary>
    public BpfHandlerErrorBehavior OnHandlerError { get; set; }

    /// <summary>The size of each CPU's perf buffer, in pages, a power of two. A ring buffer's size is the program's.</summary>
    public int PerfBufferPagesPerCpu { get; set; } = 8;
}
