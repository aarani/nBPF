using Nbpf.Tool.Kernels;
using Nbpf.Tool.Projects;
using Nbpf.Tool.Registry;
using Nbpf.Tool.Run;

namespace Nbpf.Tool;

internal static class Commands
{
    public static async Task<int> TestAsync(RunOptions options, TextWriter output, CancellationToken cancellationToken)
    {
        var inputs = options.Inputs.Count > 0 ? options.Inputs : ["."];
        var assemblies = inputs.Where(i => i.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList();
        var projects = inputs.Except(assemblies).ToList();

        var workload = projects.Count > 0
            ? await new ProjectInspector(options.Configuration, output.WriteLine).LoadAsync(projects, cancellationToken)
            : new Workload([], []);
        var built = assemblies.Select(a => File.Exists(a)
            ? new TestAssembly(Path.GetFileNameWithoutExtension(a), Path.GetFullPath(a), options.TargetKernel ?? new Version(0, 0), TestingPlatform: false)
            : throw new ToolException($"There is no '{a}'."));
        workload = workload with { Tests = [.. workload.Tests, .. built] };

        return await new Session(options, output).RunAsync(workload, "all", cancellationToken);
    }

    public static async Task<int> VerifyAsync(RunOptions options, TextWriter output, CancellationToken cancellationToken)
    {
        if (options.Inputs.Count == 0)
            throw new UsageException("verify needs object files");
        var compiler = Environment.GetEnvironmentVariable("NBPF_COMPILER") is { Length: > 0 } path ? path : null;
        if (compiler is not null && !File.Exists(compiler))
            throw new ToolException($"NBPF_COMPILER names {compiler}, which is not there.");

        var target = options.TargetKernel ?? KernelSelection.DefaultTarget;
        var programs = options.Inputs.Select(o => File.Exists(o)
            ? new ProgramObject(Path.GetFullPath(o), target, compiler)
            : throw new ToolException($"There is no '{o}'.")).ToList();

        options.Tests = false;
        return await new Session(options with { TargetKernel = target }, output).RunAsync(new Workload(programs, []), "target", cancellationToken);
    }

    public static async Task<int> KernelsAsync(RunOptions options, TextWriter output, CancellationToken cancellationToken)
    {
        var fetch = options.Inputs.Remove("--fetch");
        if (options.Inputs.Count > 0)
            throw new UsageException("kernels takes no arguments");
        var architecture = options.Architecture ?? GuestArchitectures.Host;
        var cache = Cache.Default();

        if (!fetch)
        {
            output.WriteLine($"supported series ({architecture.Name()}):");
            foreach (var kernel in KernelList.Default.Supported)
            {
                var cached = File.Exists(cache.PathOf("kernels", Recipe.Current, architecture.ImageFileName(kernel.Release)));
                var what = kernel.Support == Support.Compiled ? "loader and programs compiled from C#" : "loader";
                output.WriteLine($"  {kernel.SeriesName,-5} {kernel.Release,-9} {what,-38}{(cached ? "cached" : "")}".TrimEnd());
            }

            output.WriteLine($"recipe {Recipe.Current}; cache {cache.Root}");
            return 0;
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("dotnet-nbpf");
        var registry = options.Registry ?? Environment.GetEnvironmentVariable("NBPF_KERNEL_REGISTRY") ?? KernelStore.DefaultRegistry;
        var token = Environment.GetEnvironmentVariable("NBPF_KERNEL_REGISTRY_TOKEN") is { Length: > 0 } value ? value : null;
        var store = new KernelStore(cache, null, () => new OciClient(http, registry, token), options.Offline, output.WriteLine);
        foreach (var kernel in KernelSelection.Select(KernelList.Default, options.Kernels ?? "all", compiled: false, options.TargetKernel))
            await store.GetAsync(kernel.Release, architecture, cancellationToken);
        await GuestImage.GetAsync(cache, architecture, () => new OciClient(http, GuestImage.Repository), options.Offline, output.WriteLine, cancellationToken);
        await Registry.TestRunner.GetAsync(cache, http, options.Offline, output.WriteLine, cancellationToken);
        output.WriteLine($"cached in {cache.Root}");
        return 0;
    }
}
