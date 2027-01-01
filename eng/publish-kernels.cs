// Publishes the kernels eng/build-kernel.sh built where `dotnet nbpf` fetches them from: an OCI artifact for each in a registry repository, tagged by what it was
// built from (src/Nbpf.Tool/Kernels/Recipe.cs), and beside them the source of each, which the GPL asks for. What is published already is left as it is.
// CI runs it (.github/workflows/live-kernels.yml).
//
//   NBPF_KERNEL_REGISTRY_TOKEN=<token> dotnet run eng/publish-kernels.cs -- <repository> <directory with kernels>...
#:project ../src/Nbpf.Tool/Nbpf.Tool.csproj
#:property PublishAot=false
using Nbpf.Tool;
using Nbpf.Tool.Registry;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: dotnet run eng/publish-kernels.cs -- <repository> <directory with kernels>...");
    return 2;
}

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "nBPF.sln")))
    root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("run from inside the repository");

// The pinned hashes of the sources, by release.
var sources = File.ReadLines(Path.Combine(root, "eng", "kernel", "versions.tsv"))
    .Select(line => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
    .Where(fields => fields.Length > 1 && !fields[0].StartsWith('#'))
    .ToDictionary(fields => fields[0], fields => fields[1]);

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("dotnet-nbpf");
var publisher = new KernelPublisher(new OciClient(http, args[0], Environment.GetEnvironmentVariable("NBPF_KERNEL_REGISTRY_TOKEN"), push: true), Console.WriteLine);

var kernels = args.Skip(1).SelectMany(KernelPublisher.Find).ToList();
if (kernels.Count == 0)
{
    Console.Error.WriteLine($"error: no kernel in {string.Join(", ", args.Skip(1))}");
    return 1;
}

try
{
    foreach (var (release, architecture, image) in kernels)
    {
        // The source first: a binary is not offered without it.
        await publisher.PublishSourceAsync(release, sources[release], async (destination, cancellation) =>
        {
            await using var download = await http.GetStreamAsync(KernelPublisher.SourceUrl(release), cancellation);
            await download.CopyToAsync(destination, cancellation);
        });
        await publisher.PublishAsync(release, architecture, image);
    }
}
catch (ToolException e)
{
    Console.Error.WriteLine($"error: {e.Message}");
    return 1;
}

return 0;
