using System.IO.Compression;
using System.Security.Cryptography;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Registry;

/// <summary>
/// Publishes what <c>eng/build-kernel.sh</c> built, for the tool to fetch (<see cref="KernelStore"/>): CI's half, run by <c>eng/publish-kernels.cs</c>. A
/// tag that is there is left as it is, since its name says what it was built from.
/// </summary>
internal sealed class KernelPublisher(OciClient registry, Action<string> log)
{
    private const string Repository = "https://github.com/aarani/nBPF";

    /// <summary>The kernels in a directory of <c>eng/build-kernel.sh</c>'s outputs.</summary>
    public static IReadOnlyList<(string Release, GuestArchitecture Architecture, string Image)> Find(string directory)
    {
        var found = new List<(string, GuestArchitecture, string)>();
        foreach (var path in Directory.EnumerateFiles(directory).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(path);
            foreach (var architecture in (GuestArchitecture[])[GuestArchitecture.X64, GuestArchitecture.Arm64])
            {
                var prefix = architecture.ImageFileName("")[..^"-nbpf".Length];
                if (name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith("-nbpf", StringComparison.Ordinal))
                    found.Add((name[prefix.Length..^"-nbpf".Length], architecture, path));
            }
        }

        return found;
    }

    /// <returns>Whether it was published now.</returns>
    public async Task<bool> PublishAsync(string release, GuestArchitecture architecture, string image, CancellationToken cancellationToken = default)
    {
        var tag = Recipe.Tag(release, architecture);
        if (await registry.TryGetManifestAsync(tag, cancellationToken) is not null)
        {
            log($"{tag}: already published");
            return false;
        }

        var config = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(image))!, $"config-{release}-nbpf");
        if (!File.Exists(config))
            throw new ToolException($"{config} is not there: a kernel is published with its config.");

        await PushConfigAsync(cancellationToken);
        var layers = new List<Descriptor>
        {
            await PushAsync(KernelArtifact.ImageType, Compress(image), Path.GetFileName(image) + ".gz", cancellationToken),
            await PushAsync(KernelArtifact.ConfigType, Compress(config), Path.GetFileName(config) + ".gz", cancellationToken),
        };
        var annotations = Annotations(release, $"Linux {release} for {architecture.Name()}, built for dotnet nbpf from kernel.org's source and the config beside it. "
            + $"Its source is the artifact {KernelArtifact.SourceTag(release)} of this repository.");
        annotations["io.nbpf.kernel.architecture"] = architecture.Name();
        annotations["io.nbpf.kernel.recipe"] = Recipe.Current;
        await registry.PushManifestAsync(tag, KernelArtifact.Manifest(KernelArtifact.ArtifactType, layers, annotations), cancellationToken);
        log($"{tag}: published, {layers[0].Size / (1024.0 * 1024):0.0} MB of image");
        return true;
    }

    /// <summary>The source a kernel was built from, which the GPL asks to be offered where the binary is.</summary>
    /// <param name="sha256">The pinned hash of the tarball.</param>
    /// <param name="fetch">Writes the tarball to a stream.</param>
    public async Task PublishSourceAsync(string release, string sha256, Func<Stream, CancellationToken, Task> fetch, CancellationToken cancellationToken = default)
    {
        var tag = KernelArtifact.SourceTag(release);
        if (await registry.TryGetManifestAsync(tag, cancellationToken) is not null)
        {
            log($"{tag}: already published");
            return;
        }

        var tarball = Path.Combine(Path.GetTempPath(), $"linux-{release}-{Guid.NewGuid():N}.tar.xz");
        try
        {
            await using (var file = File.Create(tarball))
                await fetch(file, cancellationToken);
            string actual;
            await using (var file = File.OpenRead(tarball))
                actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellationToken));
            if (actual != sha256)
                throw new ToolException($"linux-{release}.tar.xz has SHA-256 {actual}, not the pinned {sha256}.");

            await PushConfigAsync(cancellationToken);
            var length = new FileInfo(tarball).Length;
            await registry.PushBlobAsync(() => File.OpenRead(tarball), "sha256:" + actual, length, cancellationToken);
            var layer = new Descriptor(KernelArtifact.SourceType, "sha256:" + actual, length, $"linux-{release}.tar.xz");
            var annotations = Annotations(release, $"The source of the Linux {release} kernels of this repository: kernel.org's tarball, unchanged. "
                + "eng/build-kernel.sh and eng/kernel/ of the repository are what it is built with.");
            await registry.PushManifestAsync(tag, KernelArtifact.Manifest(KernelArtifact.SourceArtifactType, [layer], annotations), cancellationToken);
            log($"{tag}: published, {length / (1024.0 * 1024):0} MB");
        }
        finally
        {
            File.Delete(tarball);
        }
    }

    public static Uri SourceUrl(string release) =>
        new($"https://cdn.kernel.org/pub/linux/kernel/v{KernelList.SeriesOf(release).Major}.x/linux-{release}.tar.xz");

    private static Dictionary<string, string> Annotations(string release, string description) => new()
    {
        ["org.opencontainers.image.source"] = Repository,
        ["org.opencontainers.image.version"] = release,
        ["org.opencontainers.image.licenses"] = "GPL-2.0-only",
        ["org.opencontainers.image.description"] = description,
    };

    private Task PushConfigAsync(CancellationToken cancellationToken) => registry.PushBlobAsync(
        () => new MemoryStream(KernelArtifact.EmptyConfig), OciClient.Digest(KernelArtifact.EmptyConfig), KernelArtifact.EmptyConfig.Length, cancellationToken);

    private async Task<Descriptor> PushAsync(string mediaType, byte[] content, string title, CancellationToken cancellationToken)
    {
        var digest = OciClient.Digest(content);
        await registry.PushBlobAsync(() => new MemoryStream(content), digest, content.Length, cancellationToken);
        return new Descriptor(mediaType, digest, content.Length, title);
    }

    private static byte[] Compress(string path)
    {
        var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var input = File.OpenRead(path))
            input.CopyTo(gzip);
        return output.ToArray();
    }
}
