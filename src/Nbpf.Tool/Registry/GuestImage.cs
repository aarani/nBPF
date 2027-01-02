using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Nbpf.Tool.Images;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Registry;

/// <summary>
/// The guest's userland: the image of <c>Guest/Dockerfile</c> (Microsoft's ASP.NET runtime image, Ubuntu with the .NET runtime, and the network commands a test
/// runs), which CI publishes under a tag that is a hash of that file. Its layers are merged and written as an initramfs, the same on every host.
/// </summary>
internal static class GuestImage
{
    /// <summary>The .NET major version of the image, which a test project's target framework must not be newer than.</summary>
    public const int DotNetMajor = 10;

    public const string DefaultRegistry = "ghcr.io/aarani/nbpf-guest";

    // Raised when what is written from the same image changes, so that a cached initramfs is not used.
    private const int Format = 3;

    private static readonly Lazy<string> Embedded = new(() => TagOf(Resources.Bytes("Dockerfile")));

    /// <summary>The tag the image of this build of the tool is published under.</summary>
    public static string Tag => Embedded.Value;

    /// <summary>The tag of the image a Dockerfile builds: a hash of the file, whatever a checkout did to its line ends.</summary>
    internal static string TagOf(byte[] dockerfile) => Recipe.Hash([("Dockerfile", dockerfile)]);

    /// <summary>The client of the registry the image comes from: the one named, else <c>NBPF_GUEST_REGISTRY</c>'s, else the project's.</summary>
    public static OciClient Registry(HttpClient http, string? chosen) => new(
        http,
        chosen ?? Environment.GetEnvironmentVariable("NBPF_GUEST_REGISTRY") ?? DefaultRegistry,
        Environment.GetEnvironmentVariable("NBPF_GUEST_REGISTRY_TOKEN") is { Length: > 0 } token ? token : null);

    /// <param name="rootTar">A tar of a root file system to boot instead of the published image, or null.</param>
    /// <returns>The initramfs of the guest's userland, in the cache.</returns>
    public static async Task<string> GetAsync(Cache cache, GuestArchitecture architecture, Func<OciClient> registry, string? rootTar, bool offline,
        Action<string> log, CancellationToken cancellationToken = default)
    {
        if (rootTar is not null)
            return await FromTarAsync(cache, rootTar, cancellationToken);

        string[] at = ["guest", $"{Tag}-{architecture.Name()}-{Format}.cpio.gz"];
        var cached = cache.PathOf(at);
        if (File.Exists(cached))
            return cached;
        if (offline)
            throw new ToolException($"The guest's image ({architecture.Name()}) is not cached, and --offline forbids fetching it.");

        var client = registry();
        var list = await client.TryGetManifestAsync(Tag, cancellationToken)
            ?? throw new ToolException(
                $"{client.Host}/{client.Repository} has no guest image under the tag {Tag}. It is published by the repository's CI from main; build one yourself "
                + "with 'dotnet run eng/guest-image.cs -- root guest.tar' and name it with --guest-root.");
        var manifestDigest = Platform(list.Manifest, architecture);
        var manifest = await client.TryGetManifestAsync(manifestDigest, cancellationToken)
            ?? throw new ToolException($"{client.Host}/{client.Repository} has no {manifestDigest}.");
        var layers = KernelArtifact.Layers(manifest.Manifest);

        log($"fetching the guest's image ({architecture.Name()}), {layers.Sum(l => l.Size) / (1024.0 * 1024):0} MB, from {client.Host}/{client.Repository} (once)");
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

        return await WriteAsync(cache, root, at);
    }

    // Cached under the tar's own hash: the file may be built again under the same name.
    private static async Task<string> FromTarAsync(Cache cache, string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            throw new ToolException($"{path} is not there: --guest-root takes a tar of a root file system.");
        await using var tar = File.OpenRead(path);
        var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(tar, cancellationToken))[..16];
        string[] at = ["guest", $"root-{hash}-{Format}.cpio.gz"];
        var cached = cache.PathOf(at);
        if (File.Exists(cached))
            return cached;

        tar.Position = 0;
        var root = new RootFileSystem();
        root.Apply(tar);
        return await WriteAsync(cache, root, at);
    }

    private static Task<string> WriteAsync(Cache cache, RootFileSystem root, string[] at) => cache.GetOrAddAsync(destination =>
    {
        using var gzip = new GZipStream(destination, CompressionLevel.Fastest, leaveOpen: true);
        using (var cpio = new CpioWriter(gzip))
            root.Write(cpio);
        return Task.CompletedTask;
    }, at);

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
