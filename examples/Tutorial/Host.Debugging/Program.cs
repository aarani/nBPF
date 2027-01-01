using Host;
using Nbpf.Core.Native;

try
{
    using var debugging = DebuggingSkeleton.Load();
    using var attachment = debugging.OnExec.Attach();

    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    Console.WriteLine("Attached. In another terminal: sudo cat /sys/kernel/tracing/trace_pipe");
    stop.Token.WaitHandle.WaitOne();
}
catch (BpfVerifierException e)
{
    // The kernel refused the program. The message begins with the line of your C# and what to change there;
    // the kernel's own log follows it.
    Console.WriteLine($"The verifier refused {e.ProgramName}:");
    Console.WriteLine(e.Message);
}
catch (BpfPermissionException)
{
    Console.WriteLine("Not allowed to load BPF programs. Run as root.");
}
