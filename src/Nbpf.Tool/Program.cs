using Nbpf.Tool;
using Nbpf.Tool.Guest;
using Nbpf.Tool.Kernels;
using Nbpf.Tool.Projects;
using Nbpf.Tool.Registry;
using Nbpf.Tool.Run;

// The two commands that are not the user's: the half that runs in the guest, and the compiler's own command line, for objects that name no compiler.
if (args is ["guest", var job] && OperatingSystem.IsLinux())
    return GuestAgent.Run(job);
if (args is ["compiler", .. var rest])
    return Nbpf.Compiler.Cli.Run(rest, Console.Out, Console.Error);

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    // Once: the machine is stopped and what was started is cleaned up. A second time ends the process.
    e.Cancel = !cancellation.IsCancellationRequested;
    cancellation.Cancel();
};

try
{
    if (args is [] or ["-h" or "--help" or "help", ..])
    {
        (args.Length == 0 ? Console.Error : Console.Out).WriteLine(CommandLine.Usage);
        return args.Length == 0 ? 2 : 0;
    }

    var (command, options) = CommandLine.Parse(args);
    return command switch
    {
        "test" => await Commands.TestAsync(options, Console.Out, cancellation.Token),
        "verify" => await Commands.VerifyAsync(options, Console.Out, cancellation.Token),
        "kernels" => await Commands.KernelsAsync(options, Console.Out, cancellation.Token),
        _ => throw new UsageException($"unknown command '{command}'"),
    };
}
catch (UsageException e)
{
    Console.Error.WriteLine($"dotnet-nbpf: {e.Message}");
    Console.Error.WriteLine(CommandLine.Usage);
    return 2;
}
catch (ToolException e)
{
    // In MSBuild's error format, so a build that runs the tool shows it as an error of the build.
    Console.Error.WriteLine($"dotnet-nbpf : error NBPFQEMU0: {e.Message}");
    return 1;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or HttpRequestException)
{
    Console.Error.WriteLine($"dotnet-nbpf : error NBPFQEMU0: {e.Message}");
    return 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("dotnet-nbpf: cancelled");
    return 130;
}
