using Host;

using var counter = CounterSkeleton.Load();
using var attachment = counter.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Counting new programs by user. Press Ctrl-C to stop.");

while (!stop.Token.WaitHandle.WaitOne(2000))
{
    Console.WriteLine("user id   programs started");
    foreach (var (uid, count) in counter.ByUser.Enumerate())
        Console.WriteLine($"{uid,7}   {count}");
}
