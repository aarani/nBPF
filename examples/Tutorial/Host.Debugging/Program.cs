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
    // The kernel refused the program. Its log says which instruction, and why.
    Console.WriteLine($"The verifier refused {e.ProgramName}:");
    Console.WriteLine(e.VerifierLog);
}
catch (BpfPermissionException)
{
    Console.WriteLine("Not allowed to load BPF programs. Run as root.");
}
