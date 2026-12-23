using System.Diagnostics;
using Xunit.Sdk;

namespace Nbpf.Core.Tests;

/// <summary>
/// For tests that check a probe stops firing once its attachment is disposed. Closing the file
/// descriptor starts the detach, but on some kernels it is not finished when close returns: 6.18's
/// uprobe link kept counting for a moment (the second five calls were counted, 10 against 5), the
/// same as closing an XDP link on 5.15. What can be asserted is that it does stop, so this
/// keeps making the call until three in a row go uncounted, and fails if that takes seconds.
/// </summary>
internal static class DetachSettle
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    /// <summary>Calls <paramref name="call"/> until <paramref name="read"/> stops changing for
    /// three calls running, and returns the count it settled at.</summary>
    public static ulong Settle(Action call, Func<ulong> read)
    {
        var clock = Stopwatch.StartNew();
        ulong last = read();
        int quiet = 0;
        while (clock.Elapsed < Limit)
        {
            call();
            ulong now = read();
            quiet = now == last ? quiet + 1 : 0;
            last = now;
            if (quiet >= 3) return now;
            Thread.Sleep(10);
        }

        throw new XunitException($"The probe was still counting {Limit.TotalSeconds} seconds after it was detached (count {last}).");
    }

    /// <summary>
    /// Waits for <paramref name="done"/>, which is something the kernel does when the last reference to what was disposed is dropped. That is not
    /// always when <c>Dispose</c> returns, nor when the program stops running: a process another test is starting holds copies of this one's file
    /// descriptors until it runs its program, and the kernel gives a probe's semaphore back after it has detached the program.
    /// </summary>
    public static void Until(Func<bool> done, string otherwise)
    {
        var clock = Stopwatch.StartNew();
        while (!done())
        {
            if (clock.Elapsed > Limit)
                throw new XunitException($"{Limit.TotalSeconds} seconds after it was detached, {otherwise}.");
            Thread.Sleep(1);
        }
    }
}
