using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The entry point of this test assembly, for tests that need a process of their own: <c>dotnet exec Nbpf.Core.Tests.dll &lt;command&gt;</c>. The test
/// runner never calls it. A child reports what happened as lines of <c>name=value</c>.
/// </summary>
internal static class TestChildProcess
{
    internal const string OpenUnprivileged = "open-unprivileged";

    /// <summary>Takes two sets of map descriptors over a Unix socket, then uses the second without privileges.</summary>
    internal const string OpenPassed = "open-passed";

    /// <summary>The user and group "nobody" has.</summary>
    private const uint Nobody = 65534;

    public static int Main(string[] args)
    {
        // Everything runs once as root first, so that what it needs is loaded before the privileges go (nobody may not read the checkout).
        Action<bool> run;
        switch (args)
        {
            case [OpenUnprivileged, var map, var privateMap, var program]:
                run = asNobody => Report(asNobody ? "child" : "warmup", map, privateMap, program, print: asNobody);
                break;
            case [OpenPassed, var socketPath, var count]:
                var (warmup, passed) = ReceiveSets(socketPath, int.Parse(count));
                run = asNobody => Use(asNobody ? passed : warmup, print: asNobody);
                break;
            default:
                return 2;
        }

        run(false);
        if (setgroups(0, IntPtr.Zero) != 0 || setresgid(Nobody, Nobody, Nobody) != 0 || setresuid(Nobody, Nobody, Nobody) != 0)
        {
            Console.WriteLine($"setuid={Marshal.GetLastPInvokeError()}");
            return 1;
        }

        run(true);
        return 0;
    }

    private static (SafeFileHandle[] Warmup, SafeFileHandle[] Passed) ReceiveSets(string socketPath, int count)
    {
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Connect(new UnixDomainSocketEndPoint(socketPath));
        var all = PassedDescriptors.Receive(socket, 2 * count);
        return (all[..count], all[count..]);
    }

    /// <summary>A set of passed descriptors: a hash map, a per-CPU array, a queue, a read-only array, and a ring buffer on a kernel that has them.</summary>
    private static void Use(SafeFileHandle[] set, bool print)
    {
        // The batch probe asks of no map, so it must answer without privileges too: -9 (EBADF) with the commands, -22 (EINVAL) without.
        if (print)
            Console.WriteLine($"probe={BpfSyscall.TryMapBatchOnNoMap()}");

        Try(print, "object", () =>
        {
            using var map = BpfObjectMap.Open(set[0]);
            return $"{map.Type} {map.Name} {map.KeySize} {map.ValueSize} {map.MaxEntries}";
        });
        Try(print, "hash", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(set[0]);
            var read = map[1];
            map[2] = read + 1;
            var deleted = map.Delete(3);
            map.UpdateMany([new(4, 40), new(5, 50)]);
            var batch = map.ReadAll(batchSize: 2);
            var walked = map.Enumerate().Count();
            var removed = map.DeleteMany([4, 6]);
            return $"{read} {deleted} {batch.Count} {walked} {removed}";
        });
        Try(print, "percpu", () =>
        {
            using var map = BpfPerCpuMap<uint, ulong>.Open(set[1]);
            var read = map[0][0];
            map.UpdateAll(1, read + 1);
            return $"{read} {map.ReadAll().Count}";
        });
        Try(print, "queue", () =>
        {
            using var queue = BpfSequenceMap<ulong>.Open(set[2]);
            Assert.True(queue.TryPop(out var first));
            queue.Push(first + 1);
            return $"{first}";
        });
        Try(print, "readonly-read", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(set[3]);
            return $"{map[0]} {map.ReadAll().Count}";
        });
        Try(print, "readonly-write", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(set[3]);
            map[0] = 1;
            return "written";
        });
        if (set.Length > 4)
        {
            Try(print, "ring", () =>
            {
                using var ring = BpfRingBuf<ulong>.Open(set[4]);
                var seen = new List<ulong>();
                using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                ring.Consume((scoped ref readonly ulong e) =>
                {
                    seen.Add(e);
                    if (seen.Count == 3)
                        cancel.Cancel();
                }, cancel.Token);
                return string.Join(' ', seen);
            });
        }
    }

    private static void Try(bool print, string name, Func<string> attempt)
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
        Try(print, "read", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(mapPath, BpfMapAccess.ReadOnly);
            return $"{map[0]}";
        });
        Try(print, "write", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(mapPath);
            if (who == "child")
                map[0] = 43;
            return "written";
        });
        Try(print, "private", () =>
        {
            using var map = BpfMap<uint, ulong>.Open(privatePath, BpfMapAccess.ReadOnly);
            return "opened";
        });
        Try(print, "program", () =>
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
