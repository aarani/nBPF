// Builds the image of `dotnet nbpf`'s guest (src/Nbpf.Tool/Guest/Dockerfile) with docker and publishes it where the tool pulls it from, under the tag the tool
// built from the same checkout asks for, a hash of the Dockerfile. What is published already is left as it is. CI runs it
// (.github/workflows/live-kernels.yml): each architecture is built on a runner of its own, then one list of both is put under the tag.
//
//   dotnet run eng/guest-image.cs -- push <repository> amd64|arm64   build this architecture's image and push it as <tag>-<architecture>
//   dotnet run eng/guest-image.cs -- list <repository>               put the two under <tag>
//   dotnet run eng/guest-image.cs -- root <tar>                      build this machine's, write its root file system for --guest-root, publish nothing
//
// push and list need docker logged in to the registry, and NBPF_GUEST_REGISTRY_TOKEN to ask it what it has.
#:project ../src/Nbpf.Tool/Nbpf.Tool.csproj
#:property PublishAot=false
using System.Diagnostics;
using Nbpf.Tool.Registry;

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "nBPF.sln")))
    root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("run from inside the repository");
var dockerfile = Path.Combine(root, "src", "Nbpf.Tool", "Guest", "Dockerfile");
var tag = GuestImage.Tag;

// The Dockerfile copies nothing from where it is built.
var context = Directory.CreateTempSubdirectory("nbpf-guest-").FullName;

int Docker(params string[] arguments)
{
    var start = new ProcessStartInfo("docker");
    foreach (var argument in arguments)
        start.ArgumentList.Add(argument);
    using var process = Process.Start(start)!;
    process.WaitForExit();
    return process.ExitCode;
}

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("dotnet-nbpf");
async Task<bool> Published(string repository, string name) =>
    await new OciClient(http, repository, Environment.GetEnvironmentVariable("NBPF_GUEST_REGISTRY_TOKEN"), push: true).TryGetManifestAsync(name) is not null;

try
{
    switch (args)
    {
        case ["push", var named, "amd64" or "arm64"]:
        {
            // A registry takes no capitals, which an owner's name may have.
            var (repository, architecture) = (named.ToLowerInvariant(), args[2]);
            if (await Published(repository, tag) || await Published(repository, $"{tag}-{architecture}"))
            {
                Console.WriteLine($"{repository}:{tag}-{architecture}: already published");
                return 0;
            }

            return Docker("buildx", "build", "--platform", "linux/" + architecture, "--provenance=false", "--file", dockerfile,
                "--tag", $"{repository}:{tag}-{architecture}", "--push", context);
        }

        case ["list", var named]:
        {
            var repository = named.ToLowerInvariant();
            if (await Published(repository, tag))
            {
                Console.WriteLine($"{repository}:{tag}: already published");
                return 0;
            }

            return Docker("buildx", "imagetools", "create", "--tag", $"{repository}:{tag}", $"{repository}:{tag}-amd64", $"{repository}:{tag}-arm64");
        }

        case ["root", var tar]:
            return Docker("buildx", "build", "--file", dockerfile, "--output", "type=tar,dest=" + Path.GetFullPath(tar), context);

        default:
            Console.Error.WriteLine("usage: dotnet run eng/guest-image.cs -- push <repository> amd64|arm64 | list <repository> | root <tar>");
            return 2;
    }
}
finally
{
    Directory.Delete(context, recursive: true);
}
