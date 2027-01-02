using System.Diagnostics;
using System.Text;
using Nbpf.Tool.Kernels;
using Nbpf.Tool.Projects;
using Nbpf.Tool.Qemu;
using Nbpf.Tool.Registry;

namespace Nbpf.Tool.Run;

/// <summary>Runs programs and tests on the chosen kernels, one boot each, and reports.</summary>
internal sealed class Session(RunOptions options, TextWriter output)
{
    private static readonly TimeSpan AcceleratedTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan EmulatedTimeout = TimeSpan.FromMinutes(45);

    public async Task<int> RunAsync(Workload workload, string defaultKernels, CancellationToken cancellationToken = default)
    {
        var programs = options.Verify ? workload.Programs : [];
        var tests = options.Tests ? workload.Tests : [];
        if (programs.Count == 0 && tests.Count == 0)
            throw new ToolException("There is nothing to run: no project here compiles programs from C# and none is a test project.");

        var architecture = options.Architecture ?? GuestArchitectures.Host;
        var target = options.TargetKernel ?? (workload.Programs.Count > 0 ? workload.Target : null);
        var kernels = KernelSelection.Select(KernelList.Default, options.Kernels ?? defaultKernels, workload.Programs.Count > 0, target);

        if (options.Plan)
        {
            output.WriteLine($"kernels ({architecture.Name()}): {string.Join(", ", kernels.Select(k => k.Release))}");
            foreach (var program in programs)
                output.WriteLine($"verify: {program.Path} (from Linux {program.Target})");
            foreach (var test in tests)
                output.WriteLine($"tests:  {test.Assembly}");
            return 0;
        }

        var locator = QemuLocator.Current;
        var qemu = locator.Find(architecture, options.Qemu);
        var acceleration = AcceleratorProbe.Choose(
            locator.System, locator.Host, architecture, options.Accelerator,
            accelerator => AcceleratorProbe.Try(qemu, architecture, accelerator),
            AcceleratorProbe.MacOSInVirtualMachine);
        if (acceleration.WhyEmulated is { } why)
            output.WriteLine($"note: no hardware acceleration, emulating with TCG, which is many times slower: {why}");
        var timeout = options.Timeout ?? (acceleration.Accelerator == Accelerator.Tcg ? EmulatedTimeout : AcceleratedTimeout);

        var cache = Cache.Default();
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("dotnet-nbpf");
        var registry = options.Registry ?? Environment.GetEnvironmentVariable("NBPF_KERNEL_REGISTRY") ?? KernelStore.DefaultRegistry;
        var directory = options.KernelDirectory ?? Environment.GetEnvironmentVariable("NBPF_KERNEL_DIR");
        var store = new KernelStore(
            cache,
            string.IsNullOrEmpty(directory) ? null : directory,
            () => new OciClient(http, registry, Environment.GetEnvironmentVariable("NBPF_KERNEL_REGISTRY_TOKEN") is { Length: > 0 } token ? token : null),
            options.Offline,
            output.WriteLine);

        // Everything is fetched before the first boot: a run that can't have all it needs says so at once.
        var images = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kernel in kernels)
            images[kernel.Release] = await store.GetAsync(kernel.Release, architecture, cancellationToken);
        var guestRoot = options.GuestRoot ?? Environment.GetEnvironmentVariable("NBPF_GUEST_ROOT");
        var guest = await GuestImage.GetAsync(cache, architecture, () => GuestImage.Registry(http, options.GuestRegistry),
            string.IsNullOrEmpty(guestRoot) ? null : guestRoot, options.Offline, output.WriteLine, cancellationToken);
        var runner = tests.Any(t => !t.TestingPlatform)
            ? await Registry.TestRunner.GetAsync(cache, http, options.Offline, output.WriteLine, cancellationToken)
            : tests.Count > 0 ? AppContext.BaseDirectory : null;

        var directories = new ToolDirectories(AppContext.BaseDirectory, runner);
        var work = Directory.CreateTempSubdirectory("nbpf-").FullName;
        var reports = new List<KernelReport>();
        try
        {
            foreach (var kernel in kernels)
            {
                var report = await BootAsync(kernel, architecture, acceleration.Accelerator, qemu, images[kernel.Release], guest, programs, tests, directories, timeout, work, cancellationToken);
                reports.Add(report);
                output.WriteLine();
                report.Write(output);
            }
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch (IOException)
            {
                // Something still holds a file of it; it is in the temporary directory.
            }
        }

        KernelReport.WriteSummary(reports, output);
        if (options.ResultsDirectory is { } results)
            output.WriteLine($"results: {Path.GetFullPath(results)}");
        // A run that did nothing has shown nothing: it does not pass.
        if (!reports.Any(r => r.Ran))
            throw new ToolException("Nothing ran: every kernel chosen is older than what the programs and tests are built for (NbpfTargetKernel).");
        return reports.All(r => r.Passed) ? 0 : 1;
    }

    private async Task<KernelReport> BootAsync(
        SupportedKernel kernel,
        GuestArchitecture architecture,
        Accelerator accelerator,
        string qemu,
        string image,
        string guestImage,
        IReadOnlyList<ProgramObject> programs,
        IReadOnlyList<TestAssembly> tests,
        ToolDirectories directories,
        TimeSpan timeout,
        string work,
        CancellationToken cancellationToken)
    {
        var report = new KernelReport { Release = kernel.Release, Architecture = architecture, Accelerator = accelerator };
        var series = kernel.Series;

        // A program built for a newer kernel than this one is not expected to load here, nor its tests to pass.
        var verified = programs.Where(p => new Version(p.Target.Major, p.Target.Minor) <= series).ToList();
        var run = tests.Where(t => new Version(t.Target.Major, t.Target.Minor) <= series).ToList();
        if (verified.Count < programs.Count)
            report.Notes.Add($"{programs.Count - verified.Count} object(s) not verified: built for a newer kernel (NbpfTargetKernel)");
        foreach (var test in tests.Except(run))
            report.Notes.Add($"tests {test.Name} not run: its programs are built for Linux {test.Target} or newer (NbpfTargetKernel)");
        if (verified.Count == 0 && run.Count == 0)
            return report;

        var directory = options.ResultsDirectory is { } results
            ? Path.Combine(Path.GetFullPath(results), $"{kernel.Release}-{architecture.Name()}")
            : Path.Combine(work, kernel.Release);
        Directory.CreateDirectory(directory);

        var plan = GuestJob.Create(verified, run, options, directories, Path.GetFullPath);
        var initramfs = Path.Combine(work, "initramfs.cpio.gz");
        Initramfs.Write(initramfs, guestImage, plan);

        var machine = new MachineSpec
        {
            Architecture = architecture,
            Accelerator = accelerator,
            MemoryMiB = options.MemoryMiB,
            Cpus = options.Cpus ?? Math.Clamp(Environment.ProcessorCount, 1, 8),
            Kernel = image,
            Initramfs = initramfs,
            ConsoleLog = Path.Combine(directory, "console.log"),
            Results = Path.Combine(directory, "results.bin"),
        };

        output.WriteLine();
        output.WriteLine($"booting Linux {kernel.Release} ({architecture.Name()}, {accelerator.Name()})");
        var clock = Stopwatch.StartNew();
        var stdout = options.Verbose ? Console.OpenStandardOutput() : null;
        var outcome = await VirtualMachine.RunAsync(qemu, machine, timeout, stdout is null ? null : (_, bytes) =>
        {
            stdout.Write(bytes);
            stdout.Flush();
        }, cancellationToken);
        report.Duration = clock.Elapsed;

        KernelReport.Read(report, outcome, plan, verified, run);
        foreach (var step in outcome.Steps)
            File.WriteAllBytes(Path.Combine(directory, step.Name + ".log"), step.Output.ToArray());
        foreach (var (name, content) in outcome.Files)
        {
            var path = Path.GetFullPath(Path.Combine(directory, "files", name));
            if (!path.StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, content);
        }

        // What the kernel said, when the machine did not get to its results.
        if (!outcome.Done && File.Exists(machine.ConsoleLog))
        {
            var console = File.ReadAllText(machine.ConsoleLog, Encoding.UTF8).Split('\n');
            output.WriteLine($"the last lines of the machine's console:");
            foreach (var line in console.TakeLast(60))
                output.WriteLine("    " + line.TrimEnd());
        }

        return report;
    }
}
