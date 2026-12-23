using System.Diagnostics;
using System.Runtime.InteropServices;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;

namespace Nbpf.Core.Tests;

/// <summary>
/// The entry point of this test assembly, for tests that need a process of their own: <c>dotnet exec Nbpf.Core.Tests.dll &lt;command&gt;</c>. The test
/// runner never calls it. A child reports what happened as lines of <c>name=value</c>.
/// </summary>
internal static class TestChildProcess
{
    internal const string OpenUnprivileged = "open-unprivileged";

    /// <summary>The user and group "nobody" has.</summary>
    private const uint Nobody = 65534;

    public static int Main(string[] args)
    {
        if (args is not [OpenUnprivileged, var map, var privateMap, var program])
            return 2;

        // Everything runs once as root first, so that what it needs is loaded before the privileges go (nobody may not read the checkout).
        Report("warmup", map, privateMap, program, print: false);
        if (setgroups(0, IntPtr.Zero) != 0 || setresgid(Nobody, Nobody, Nobody) != 0 || setresuid(Nobody, Nobody, Nobody) != 0)
        {
            Console.WriteLine($"setuid={Marshal.GetLastPInvokeError()}");
            return 1;
        }

        Report("child", map, privateMap, program, print: true);
        return 0;
    }

    /// <summary>Runs the child and returns what it reported.</summary>
    internal static Dictionary<string, string> Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList = { "exec", typeof(TestChildProcess).Assembly.Location },
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"The child process exited with {process.ExitCode}: {output} {errors.Result}");
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
    }

    private static void Report(string who, string mapPath, string privatePath, string programPath, bool print)
    {
        void Try(string name, Func<string> attempt)
        {
            string result;
            try
            {
                result = attempt();
            }
            catch (BpfException e)
            {
                result = $"errno {e.Errno}: {e.Message.ReplaceLineEndings(" ")}";
            }

            if (print)
                Console.WriteLine($"{name}={result}");
        }

        Try("read", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(mapPath, BpfMapAccess.ReadOnly);
            return $"{map[0]}";
        });
        Try("write", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(mapPath);
            if (who == "child")
                map[0] = 43;
            return "written";
        });
        Try("private", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(privatePath, BpfMapAccess.ReadOnly);
            return "opened";
        });
        Try("program", () =>
        {
            using var program = BpfProgram.Open(programPath);
            return $"{program.Type}";
        });
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int setgroups(nint size, IntPtr list);

    [DllImport("libc", SetLastError = true)]
    private static extern int setresgid(uint real, uint effective, uint saved);

    [DllImport("libc", SetLastError = true)]
    private static extern int setresuid(uint real, uint effective, uint saved);
}
