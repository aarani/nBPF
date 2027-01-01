using System.IO.Compression;
using System.Text.Json;
using Nbpf.Tool.Images;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Registry;

/// <summary>
/// The guest's userland: Microsoft's ASP.NET runtime image (Ubuntu, with the .NET runtime and a shell), pulled from mcr.microsoft.com by the digest pinned
/// here, its layers merged, the network tools added (<see cref="GuestTools"/>) and the whole written as an initramfs. Nothing of it is redistributed, and it is the
/// same on every host.
/// </summary>
internal static class GuestImage
{
    /// <summary>The .NET major version of the image, which a test project's target framework must not be newer than.</summary>
    public const int DotNetMajor = 10;

    public const string Repository = "mcr.microsoft.com/dotnet/aspnet";

    /// <summary>The platform list of <c>aspnet:10.0</c>. Raised as a change like any other, by its digest.</summary>
    public const string Digest = "sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb";

    // Raised when what is written from the same image changes, so that a cached initramfs is not used.
    private const int Format = 2;

    public static async Task<string> GetAsync(Cache cache, GuestArchitecture architecture, Func<OciClient> registry, HttpClient http,
        bool offline, Action<string> log, CancellationToken cancellationToken = default)
    {
        string[] at = ["guest", $"{Digest["sha256:".Length..][..16]}-{GuestTools.Pins}-{architecture.Name()}-{Format}.cpio.gz"];
        var cached = cache.PathOf(at);
        if (File.Exists(cached))
            return cached;
        if (offline)
            throw new ToolException($"The guest's image ({architecture.Name()}) is not cached, and --offline forbids fetching it.");

        var client = registry();
        var list = await client.TryGetManifestAsync(Digest, cancellationToken)
            ?? throw new ToolException($"{client.Host}/{client.Repository} no longer has {Digest}.");
        var manifestDigest = Platform(list.Manifest, architecture);
        var manifest = await client.TryGetManifestAsync(manifestDigest, cancellationToken)
            ?? throw new ToolException($"{client.Host}/{client.Repository} has no {manifestDigest}.");
        var layers = KernelArtifact.Layers(manifest.Manifest);

        log($"fetching the guest's .NET image ({architecture.Name()}), {layers.Sum(l => l.Size) / (1024.0 * 1024):0} MB, from {client.Host} (once)");
        var root = new RootFileSystem();
        foreach (var layer in layers)
        {
            if (!layer.MediaType.EndsWith("gzip", StringComparison.Ordinal))
                throw new ToolException($"The guest image has a layer of type {layer.MediaType}, and only gzip is read.");
            var compressed = new MemoryStream();
            await client.DownloadBlobAsync(layer.Digest, compressed, cancellationToken);
            compressed.Position = 0;
            await using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
            root.Apply(gzip);
        }

        await GuestTools.InstallAsync(root, architecture, http, log, cancellationToken);

        return await cache.GetOrAddAsync(destination =>
        {
            using var gzip = new GZipStream(destination, CompressionLevel.Fastest, leaveOpen: true);
            using (var cpio = new CpioWriter(gzip))
                root.Write(cpio);
            return Task.CompletedTask;
        }, at);
    }

    /// <summary>The manifest of a platform list for Linux on <paramref name="architecture"/>.</summary>
    internal static string Platform(byte[] list, GuestArchitecture architecture)
    {
        using var document = JsonDocument.Parse(list);
        if (document.RootElement.TryGetProperty("manifests", out var manifests))
        {
            foreach (var entry in manifests.EnumerateArray())
            {
                if (entry.TryGetProperty("platform", out var platform)
                    && platform.GetProperty("os").GetString() == "linux"
                    && platform.GetProperty("architecture").GetString() == architecture.ImagePlatform())
                {
                    return entry.GetProperty("digest").GetString()!;
                }
            }
        }

        throw new ToolException($"The guest image has no linux/{architecture.ImagePlatform()}.");
    }
}
