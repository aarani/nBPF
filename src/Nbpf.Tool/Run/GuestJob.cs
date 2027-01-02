using Nbpf.Tool.Guest;
using Nbpf.Tool.Projects;

namespace Nbpf.Tool.Run;

/// <summary>The job of one boot and the host files its initramfs carries.</summary>
/// <param name="Files">Each a file or a directory of the host and where it goes in the guest, without the leading slash.</param>
internal sealed record GuestPlan(Job Job, IReadOnlyList<(string Guest, string Host)> Files);

/// <summary>The directories the tool takes what it sends to the guest from.</summary>
/// <param name="Tool">This tool's own.</param>
/// <param name="TestRunner">vstest's, or null when there are no tests.</param>
internal sealed record ToolDirectories(string Tool, string? TestRunner);

internal static class GuestJob
{
    public const string VerifyStep = "verify";

    public static string TestStep(int index) => $"tests-{index}";

    /// <summary>
    /// Where a host file is in the guest: at the same path, so that what a program's line information and a test's PDB name is there. A Windows path
    /// <c>C:\a\b</c> is <c>/c/a/b</c>.
    /// </summary>
    public static string PathOf(string hostPath)
    {
        var path = hostPath.Replace('\\', '/');
        if (path.Length >= 2 && path[1] == ':' && char.IsAsciiLetter(path[0]))
            path = "/" + char.ToLowerInvariant(path[0]) + path[2..];
        else if (path.StartsWith("//", StringComparison.Ordinal))
            path = "/unc" + path[1..];
        return path.TrimEnd('/');
    }

    public static GuestPlan Create(
        IReadOnlyList<ProgramObject> programs,
        IReadOnlyList<TestAssembly> tests,
        RunOptions options,
        ToolDirectories directories,
        Func<string, string> fullPath)
    {
        var job = new Job();
        var files = new List<(string Guest, string Host)> { ("nbpf/tool", directories.Tool) };

        job.Environment["PATH"] = "/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin";
        job.Environment["DOTNET_ROOT"] = "/usr/share/dotnet";
        job.Environment["HOME"] = "/tmp/home";
        job.Environment["DOTNET_CLI_HOME"] = "/tmp/home";
        job.Environment["TMPDIR"] = "/tmp";
        job.Environment["LANG"] = "C.UTF-8";
        job.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        job.Environment["DOTNET_NOLOGO"] = "1";
        job.Environment["TESTINGPLATFORM_TELEMETRY_OPTOUT"] = "1";
        job.Environment["TESTINGPLATFORM_NOBANNER"] = "1";
        job.Environment["NBPF_RESULTS"] = Job.Results;
        foreach (var (name, value) in options.Environment)
            job.Environment[name] = value;

        foreach (var module in options.Modules)
        {
            var name = "nbpf/modules/" + Path.GetFileName(module);
            files.Add((name, fullPath(module)));
            job.Modules.Add("/" + name);
        }

        job.ImaPolicy.AddRange(options.ImaPolicy);

        foreach (var include in options.Includes)
        {
            var host = fullPath(include);
            files.Add((PathOf(host).TrimStart('/'), host));
        }

        // One verify step for each compiler: a program's own, which wrote its objects, loads them.
        var compilers = programs.GroupBy(p => p.Compiler, StringComparer.Ordinal).ToList();
        for (var c = 0; c < compilers.Count; c++)
        {
            var command = new List<string> { "dotnet" };
            if (compilers[c].Key is { } compiler)
            {
                var directory = Path.GetDirectoryName(fullPath(compiler))!;
                files.Add(($"nbpf/compilers/{c}", directory));
                command.AddRange([$"/nbpf/compilers/{c}/{Path.GetFileName(compiler)}", "verify"]);
            }
            else
            {
                command.AddRange(["/nbpf/tool/dotnet-nbpf.dll", "compiler", "verify"]);
            }

            var objects = compilers[c].ToList();
            for (var o = 0; o < objects.Count; o++)
            {
                // A directory each: two projects may have an object of the same name.
                var name = $"nbpf/objects/{c}/{o}/{Path.GetFileName(objects[o].Path)}";
                files.Add((name, fullPath(objects[o].Path)));
                command.Add("/" + name);
            }

            job.Steps.Add(new JobStep { Name = compilers.Count == 1 ? VerifyStep : $"{VerifyStep}-{c}", Command = command });
        }

        if (tests.Count > 0)
        {
            files.Add(("nbpf/vstest", directories.TestRunner ?? throw new InvalidOperationException("tests need the test runner")));
        }

        for (var i = 0; i < tests.Count; i++)
        {
            var assembly = fullPath(tests[i].Assembly);
            var output = Path.GetDirectoryName(assembly)!;
            files.Add((PathOf(output).TrimStart('/'), output));
            var guest = PathOf(assembly);
            var results = $"{Job.Results}/{TestStep(i)}";

            List<string> command;
            if (tests[i].TestingPlatform)
            {
                command = ["dotnet", guest, "--results-directory", results];
                if (tests[i].TrxReport)
                    command.AddRange(["--report-trx", "--report-trx-filename", "results.trx"]);
                if (options.Filter is { } filter)
                    command.AddRange(["--filter", filter]);
                command.AddRange(tests[i].Arguments ?? []);
            }
            else
            {
                command =
                [
                    // The runner is built for an older .NET than the guest has.
                    "dotnet", "--roll-forward", "Major", "/nbpf/vstest/vstest.console.dll", guest,
                    $"--ResultsDirectory:{results}",
                    "--logger:trx;LogFileName=results.trx",
                    "--logger:console;verbosity=normal",
                ];
                if (options.Filter is { } filter)
                    command.Add($"--TestCaseFilter:{filter}");
            }

            job.Steps.Add(new JobStep { Name = TestStep(i), WorkingDirectory = PathOf(output), Command = command });
        }

        return new GuestPlan(job, files);
    }
}
