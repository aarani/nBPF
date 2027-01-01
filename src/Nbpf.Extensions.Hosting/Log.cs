using Microsoft.Extensions.Logging;
using Nbpf.Core;

namespace Nbpf.Extensions.Hosting;

/// <summary>
/// Everything the package logs, in the category <see cref="Category"/>. The event ids are part of the package's interface: the how-to page on hosting lists
/// them, and they do not change meaning.
/// </summary>
internal static partial class Log
{
    internal const string Category = "Nbpf.Extensions.Hosting";

    [LoggerMessage(1, LogLevel.Information, "Loaded {Object}: {Programs} program(s), {Maps} map(s)", EventName = "Loaded")]
    internal static partial void Loaded(ILogger logger, string @object, int programs, int maps);

    // No exception: the reason is the exception's message, whole, and the host logs the exception itself as it fails to start.
    [LoggerMessage(2, LogLevel.Error, "The kernel refused program {Program} of {Object}: {Reason}", EventName = "ProgramRefused")]
    internal static partial void ProgramRefused(ILogger logger, string program, string @object, string reason);

    [LoggerMessage(3, LogLevel.Error, "Loading {Object} failed: {Reason}", EventName = "LoadFailed")]
    internal static partial void LoadFailed(ILogger logger, string @object, string reason);

    [LoggerMessage(4, LogLevel.Information, "Attached {Program} of {Object} to {Target}", EventName = "Attached")]
    internal static partial void Attached(ILogger logger, string program, string @object, string target);

    [LoggerMessage(5, LogLevel.Information, "Took over the link pinned at {Path}: {Program} of {Object} runs on {Target} in it now", EventName = "TookOver")]
    internal static partial void TookOver(ILogger logger, string path, string program, string @object, string target);

    [LoggerMessage(6, LogLevel.Error, "Attaching {Program} of {Object} failed: {Reason}", EventName = "AttachFailed")]
    internal static partial void AttachFailed(ILogger logger, string program, string @object, string reason);

    [LoggerMessage(7, LogLevel.Information, "Detached {Program} of {Object} from {Target}", EventName = "Detached")]
    internal static partial void Detached(ILogger logger, string program, string @object, string target);

    [LoggerMessage(8, LogLevel.Information, "Left {Program} of {Object} attached to {Target}: its link is pinned at {Path}", EventName = "LeftAttached")]
    internal static partial void LeftAttached(ILogger logger, string program, string @object, string target, string path);

    [LoggerMessage(9, LogLevel.Error, "Could not clean up {What} of {Object}", EventName = "CleanupFailed")]
    internal static partial void CleanupFailed(ILogger logger, string what, string @object, Exception exception);

    [LoggerMessage(10, LogLevel.Information, "Unloaded {Object}", EventName = "Unloaded")]
    internal static partial void Unloaded(ILogger logger, string @object);

    [LoggerMessage(11, LogLevel.Debug, "Removed the pin {Path}", EventName = "PinRemoved")]
    internal static partial void PinRemoved(ILogger logger, string path);

    [LoggerMessage(12, LogLevel.Warning, "{Object}: {Message} ({Kind})", EventName = "Fallback")]
    internal static partial void Fallback(ILogger logger, string @object, string message, BpfFallbackKind kind);

    [LoggerMessage(13, LogLevel.Information, "{Object}: {Message} ({Kind})", EventName = "Adaptation")]
    internal static partial void Adaptation(ILogger logger, string @object, string message, BpfFallbackKind kind);

    [LoggerMessage(14, LogLevel.Debug, "Reading the events of map {Map} of {Object}", EventName = "ReadingEvents")]
    internal static partial void ReadingEvents(ILogger logger, string map, string @object);

    [LoggerMessage(15, LogLevel.Information, "Stopped reading the events of map {Map} of {Object}, after {Count} of them", EventName = "StoppedReading")]
    internal static partial void StoppedReading(ILogger logger, string map, string @object, long count);

    [LoggerMessage(16, LogLevel.Error, "The handler of the events of map {Map} of {Object} threw ({Suppressed} more failures were not logged since the last one)", EventName = "HandlerFailed")]
    internal static partial void HandlerFailed(ILogger logger, string map, string @object, long suppressed, Exception exception);

    [LoggerMessage(17, LogLevel.Warning, "{Lost} events of map {Map} of {Object} were lost, {Total} so far: they are written faster than they are read", EventName = "EventsLost")]
    internal static partial void EventsLost(ILogger logger, string map, string @object, long lost, long total);

    [LoggerMessage(18, LogLevel.Critical, "Reading the events of map {Map} of {Object} failed, and stops", EventName = "ConsumerFailed")]
    internal static partial void ConsumerFailed(ILogger logger, string map, string @object, Exception exception);

    [LoggerMessage(19, LogLevel.Critical, "Stopping the host, as the handler of the events of map {Map} of {Object} threw", EventName = "StoppingHost")]
    internal static partial void StoppingHost(ILogger logger, string map, string @object);

    /// <summary>A fallback that changes how long an attachment lasts, or what can be seen of it, is a warning; one that does the same another way is not.</summary>
    internal static void Report(ILogger logger, string @object, BpfFallback fallback)
    {
        switch (fallback.Kind)
        {
            case BpfFallbackKind.NetlinkAttach or BpfFallbackKind.ProgAttach or BpfFallbackKind.StructOpsWithoutLink or BpfFallbackKind.UncheckedReplace
                or BpfFallbackKind.BtfNotLoaded or BpfFallbackKind.PerCpuDataNotCreated or BpfFallbackKind.WeakSymbolMissing:
                Fallback(logger, @object, fallback.Message, fallback.Kind);
                break;
            default:
                Adaptation(logger, @object, fallback.Message, fallback.Kind);
                break;
        }
    }
}
