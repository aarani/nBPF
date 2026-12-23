using Host;

using var timing = TimingSkeleton.Load();
using var enter = timing.Enter.Attach();
using var exit = timing.Return.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Timing kernel_clone. Press Ctrl-C to stop.");

while (!stop.Token.WaitHandle.WaitOne(2000))
{
    var made = timing.Processes + timing.Threads - timing.Failures;
    var average = made == 0 ? 0 : timing.TotalNanos / made / 1000;
    Console.WriteLine($"{timing.Processes} processes, {timing.Threads} threads, {timing.Failures} failed, {average} microseconds each");
}
