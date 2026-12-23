using Host;

// Load the program into the kernel, then attach it to its tracepoint.
using var hello = HelloSkeleton.Load();
using var attachment = hello.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Counting new programs. Press Ctrl-C to stop.");

// Once a second, read the program's global variable.
while (!stop.Token.WaitHandle.WaitOne(1000))
    Console.WriteLine($"{hello.Execs} programs started");
