using System.ComponentModel;
using System.Diagnostics;

namespace Nbpf.Tool.Projects;

/// <summary>Runs the <c>dotnet</c> the tool itself runs on.</summary>
internal static class Dotnet
{
    public static string Path => Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host && File.Exists(host) ? host : "dotnet";

    /// <returns>The exit code, the standard output, and both streams as one for a message.</returns>
    public static async Task<(int ExitCode, string Output, string All)> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        var start = new ProcessStartInfo(Path)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["MSBUILDTERMINALLOGGER"] = "off";

        try
        {
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return (process.ExitCode, await output, await output + await error);
        }
        catch (Win32Exception e)
        {
            throw new ToolException($"Can't run dotnet: {e.Message}", e);
        }
    }
}
