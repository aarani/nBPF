using System.IO.Compression;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Registry;

/// <summary>
/// Where kernel images come from: a directory of <c>eng/build-kernel.sh</c>'s outputs when one is given, else the user's cache, which is filled from the
/// registry the kernels are published to. A cached kernel is used without asking the registry anything.
/// </summary>
internal sealed class KernelStore(Cache cache, string? directory, Func<OciClient> registry, bool offline, Action<string> log)
{
    public const string DefaultRegistry = "ghcr.io/aarani/nbpf-kernels";

    public async Task<string> GetAsync(string release, GuestArchitecture architecture, CancellationToken cancellationToken = default)
    {
        var fileName = architecture.ImageFileName(release);
        if (directory is not null)
        {
            var local = Path.Combine(directory, fileName);
            return File.Exists(local)
                ? Path.GetFullPath(local)
                : throw new ToolException($"{local} is not there: --kernel-dir takes a directory with the kernels eng/build-kernel.sh writes.");
        }

        string[] at = ["kernels", Recipe.Current, fileName];
        var cached = cache.PathOf(at);
        if (File.Exists(cached))
            return cached;
        if (offline)
            throw new ToolException($"Linux {release} ({architecture.Name()}) is not cached, and --offline forbids fetching it.");

        var client = registry();
        var tag = Recipe.Tag(release, architecture);
        var manifest = await client.TryGetManifestAsync(tag, cancellationToken)
            ?? throw new ToolException(
                $"{client.Host}/{client.Repository} has no Linux {release} for {architecture.Name()} under the tag {tag}. Kernels are published by the "
                + "repository's CI from main; build one yourself with eng/build-kernel.sh and name its directory with --kernel-dir.");
        var image = KernelArtifact.Layers(manifest.Manifest).FirstOrDefault(l => l.MediaType == KernelArtifact.ImageType)
            ?? throw new ToolException($"{client.Host}/{client.Repository}:{tag} is not a kernel: it has no image layer.");

        log($"fetching Linux {release} ({architecture.Name()}), {image.Size / (1024.0 * 1024):0.0} MB, from {client.Host}/{client.Repository}");
        return await cache.GetOrAddAsync(async destination =>
        {
            var compressed = new MemoryStream();
            await client.DownloadBlobAsync(image.Digest, compressed, cancellationToken);
            compressed.Position = 0;
            await using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
            await gzip.CopyToAsync(destination, cancellationToken);
        }, at);
    }
}
