using Nbpf.Core.Native;
using Playground.Host;

// dotnet run -c Release                 self-test the XDP programs, then watch the scheduler and KVM for 5 seconds
// dotnet run -c Release -- --watch 30   watch for 30 seconds (start a VM meanwhile to see KVM numbers)
// dotnet run -c Release -- --xdp eth0   attach the Wire observer to an interface and print UDP datagrams until Ctrl-C
// Needs root (or CAP_BPF, CAP_PERFMON and CAP_NET_ADMIN) on Linux 5.15 or newer. Tracing wants tracefs mounted.

if (!OperatingSystem.IsLinux())
{
    Console.WriteLine("The programs build anywhere (Loops.bpf.o and the others are next to this assembly), but loading them needs Linux.");
    return 2;
}

var seconds = 5.0;
string? xdp = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--watch" when i + 1 < args.Length && double.TryParse(args[i + 1], out var s): seconds = s; i++; break;
        case "--xdp" when i + 1 < args.Length: xdp = args[++i]; break;
        default:
            Console.WriteLine("usage: Playground [--watch SECONDS] [--xdp INTERFACE]");
            return 2;
    }
}

try
{
    if (xdp is not null)
    {
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
        Console.WriteLine($"Wire, live on {xdp}");
        WireCheck.Live(xdp, cts.Token);
        return 0;
    }

    Console.WriteLine("Loops: bounded loops, run by BPF_PROG_TEST_RUN and compared with C#");
    var ok = LoopsCheck.Run();

    Console.WriteLine("\nWire: XDP on hand-made packets");
    ok &= WireCheck.Run();

    Console.WriteLine("\nTracing: scheduler and KVM tracepoints");
    Watch.Run(TimeSpan.FromSeconds(seconds));

    return ok ? 0 : 1;
}
catch (BpfPermissionException e)
{
    Console.WriteLine($"Not allowed: {e.Message}\nRun as root, or give the process CAP_BPF, CAP_PERFMON and CAP_NET_ADMIN.");
    return 3;
}
