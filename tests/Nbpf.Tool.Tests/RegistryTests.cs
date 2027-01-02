using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Nbpf.Tool.Kernels;
using Nbpf.Tool.Registry;

namespace Nbpf.Tool.Tests;

public class RegistryTests
{
    private static byte[] Gzip(byte[] content)
    {
        var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
            gzip.Write(content);
        return output.ToArray();
    }

    /// <summary>A registry with one published kernel, as the publisher writes it.</summary>
    private static FakeRegistry Published(byte[] image, string release = "6.1.196")
    {
        var registry = new FakeRegistry();
        var compressed = Gzip(image);
        var manifest = KernelArtifact.Manifest(
            KernelArtifact.ArtifactType,
            [new Descriptor(KernelArtifact.ImageType, registry.AddBlob(compressed), compressed.Length, "bzImage")],
            new Dictionary<string, string> { ["org.opencontainers.image.version"] = release });
        registry.Manifests[Recipe.Tag(release, GuestArchitecture.X64)] = manifest;
        return registry;
    }

    [Fact]
    public async Task A_kernel_is_fetched_once_and_then_the_network_is_not_asked()
    {
        using var directory = new TemporaryDirectory();
        var registry = Published("a kernel"u8.ToArray());
        var store = new KernelStore(new Cache(directory.Path), null, () => registry.Client(), offline: false, _ => { });

        var first = await store.GetAsync("6.1.196", GuestArchitecture.X64);
        var requests = registry.Requests.Count;
        var second = await store.GetAsync("6.1.196", GuestArchitecture.X64);

        Assert.Equal("a kernel", File.ReadAllText(first));
        Assert.Equal(first, second);
        Assert.Equal(requests, registry.Requests.Count);

        var offline = new KernelStore(new Cache(directory.Path), null, () => throw new InvalidOperationException("no network"), offline: true, _ => { });
        Assert.Equal(first, await offline.GetAsync("6.1.196", GuestArchitecture.X64));
        var missing = await Assert.ThrowsAsync<ToolException>(() => offline.GetAsync("7.4", GuestArchitecture.X64));
        Assert.Contains("--offline", missing.Message);
    }

    [Fact]
    public async Task A_download_that_is_not_the_bytes_of_its_digest_is_refused_and_not_cached()
    {
        using var directory = new TemporaryDirectory();
        var registry = Published("a kernel"u8.ToArray());
        foreach (var digest in registry.Blobs.Keys.ToList())
            registry.Blobs[digest] = Gzip("another"u8.ToArray());
        var store = new KernelStore(new Cache(directory.Path), null, () => registry.Client(), offline: false, _ => { });

        var error = await Assert.ThrowsAsync<ToolException>(() => store.GetAsync("6.1.196", GuestArchitecture.X64));

        Assert.Contains("arrived as", error.Message);
        Assert.Empty(Directory.GetFiles(directory.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task A_kernel_that_is_not_published_says_how_to_get_one()
    {
        using var directory = new TemporaryDirectory();
        var store = new KernelStore(new Cache(directory.Path), null, () => new FakeRegistry().Client(), offline: false, _ => { });

        var error = await Assert.ThrowsAsync<ToolException>(() => store.GetAsync("6.1.196", GuestArchitecture.Arm64));

        Assert.Contains("--kernel-dir", error.Message);
        Assert.Contains("arm64", error.Message);
    }

    [Fact]
    public async Task A_directory_of_built_kernels_is_used_instead()
    {
        using var directory = new TemporaryDirectory();
        var image = directory.Write("Image-7.4-nbpf", "arm");
        var store = new KernelStore(new Cache(directory.Path), directory.Path, () => throw new InvalidOperationException(), offline: true, _ => { });

        Assert.Equal(image, await store.GetAsync("7.4", GuestArchitecture.Arm64));
        await Assert.ThrowsAsync<ToolException>(() => store.GetAsync("7.4", GuestArchitecture.X64));
    }

    [Fact]
    public async Task A_blob_and_a_manifest_are_pushed_with_the_credential_and_read_back()
    {
        var registry = new FakeRegistry();
        var client = registry.Client("secret");
        var content = Encoding.UTF8.GetBytes("layer");
        var digest = OciClient.Digest(content);

        await client.PushBlobAsync(() => new MemoryStream(content), digest, content.Length);
        var puts = registry.Requests.Count(r => r.StartsWith("PUT"));
        await client.PushBlobAsync(() => new MemoryStream(content), digest, content.Length);
        var manifest = KernelArtifact.Manifest(KernelArtifact.ArtifactType, [new Descriptor(KernelArtifact.ImageType, digest, content.Length)], new Dictionary<string, string>());
        await client.PushManifestAsync("tag", manifest);

        Assert.Equal("token:secret", registry.Credential);
        Assert.Equal(1, puts); // the blob the registry has is not sent again
        var read = await client.TryGetManifestAsync("tag");
        Assert.Equal(manifest, read!.Value.Manifest);
        Assert.Equal(digest, Assert.Single(KernelArtifact.Layers(read.Value.Manifest)).Digest);
        Assert.Null(await client.TryGetManifestAsync("missing"));
    }

    [Fact]
    public void A_token_challenge_keeps_the_commas_inside_its_quotes()
    {
        var parsed = OciClient.ParseChallenge("realm=\"https://ghcr.io/token\",service=\"ghcr.io\",scope=\"repository:a/b:pull,push\"");

        Assert.Equal("https://ghcr.io/token", parsed["realm"]);
        Assert.Equal("repository:a/b:pull,push", parsed["scope"]);
    }

    [Fact]
    public void The_guest_image_of_a_platform_is_taken_from_the_list()
    {
        var list = """{"manifests":[{"digest":"sha256:a","platform":{"os":"linux","architecture":"amd64"}},{"digest":"sha256:b","platform":{"os":"linux","architecture":"arm64"}}]}"""u8.ToArray();

        Assert.Equal("sha256:b", GuestImage.Platform(list, GuestArchitecture.Arm64));
        Assert.Throws<ToolException>(() => GuestImage.Platform("{}"u8.ToArray(), GuestArchitecture.X64));
    }

    [Fact]
    public async Task The_guest_is_the_image_tagged_for_this_Dockerfile_written_as_an_initramfs()
    {
        var registry = new FakeRegistry();
        var layer = Gzip(Archives.Tar(("usr/", null, null), ("usr/marker", "from the image", null)).ToArray());
        var blob = registry.AddBlob(layer);
        var manifest = KernelArtifact.Manifest(
            KernelArtifact.ArtifactType, [new Descriptor("application/vnd.oci.image.layer.v1.tar+gzip", blob, layer.Length)], new Dictionary<string, string>());
        var digest = OciClient.Digest(manifest);
        registry.Manifests[digest] = manifest;
        registry.Manifests[GuestImage.Tag] = Encoding.UTF8.GetBytes(
            "{\"manifests\":[{\"digest\":\"" + digest + "\",\"platform\":{\"os\":\"linux\",\"architecture\":\"amd64\"}}]}");
        using var directory = new TemporaryDirectory();
        var cache = new Cache(directory.Path);

        var image = await GuestImage.GetAsync(cache, GuestArchitecture.X64, () => registry.Client(), null, offline: false, _ => { });

        Assert.Equal("from the image", Entries(image).Single(e => e.Name == "usr/marker").Text);
        // Cached: nothing is asked of a registry again.
        Assert.Equal(image, await GuestImage.GetAsync(cache, GuestArchitecture.X64, () => throw new InvalidOperationException(), null, offline: true, _ => { }));
        var missing = await Assert.ThrowsAsync<ToolException>(
            () => GuestImage.GetAsync(new Cache(directory.Path + "-other"), GuestArchitecture.X64, () => new FakeRegistry().Client(), null, offline: false, _ => { }));
        Assert.Contains("--guest-root", missing.Message);
    }

    [Fact]
    public async Task A_root_file_system_given_as_a_tar_is_booted_without_a_registry_and_anew_when_it_changes()
    {
        using var directory = new TemporaryDirectory();
        var tar = Path.Combine(directory.Path, "root.tar");
        var cache = new Cache(directory.Path);
        async Task<string> Read(string content)
        {
            File.WriteAllBytes(tar, Archives.Tar(("marker", content, null)).ToArray());
            var image = await GuestImage.GetAsync(cache, GuestArchitecture.X64, () => throw new InvalidOperationException(), tar, offline: true, _ => { });
            return Entries(image).Single(e => e.Name == "marker").Text;
        }

        Assert.Equal("first", await Read("first"));
        Assert.Equal("second", await Read("second"));
        await Assert.ThrowsAsync<ToolException>(
            () => GuestImage.GetAsync(cache, GuestArchitecture.X64, () => throw new InvalidOperationException(), tar + ".none", offline: true, _ => { }));
    }

    [Fact]
    public void The_guests_tag_is_of_the_Dockerfile_whatever_its_line_ends_and_its_pins_are_where_the_scripts_look()
    {
        var dockerfile = Repository.Text("src/Nbpf.Tool/Guest/Dockerfile");

        Assert.Equal(GuestImage.Tag, GuestImage.TagOf(Encoding.UTF8.GetBytes(dockerfile)));
        Assert.Equal(GuestImage.Tag, GuestImage.TagOf(Encoding.UTF8.GetBytes(dockerfile.Replace("\n", "\r\n"))));
        Assert.NotEqual(GuestImage.Tag, GuestImage.TagOf(Encoding.UTF8.GetBytes(dockerfile + "RUN true\n")));
        Assert.Matches($"(?m)^FROM mcr\\.microsoft\\.com/dotnet/aspnet:{GuestImage.DotNetMajor}\\.0@sha256:[0-9a-f]{{64}} AS base$", dockerfile);
        foreach (var pin in (string[])[@"SNAPSHOT=\d{8}T\d{6}Z", @"BPFTOOL_VERSION=\d+\.\d+\.\d+", "BPFTOOL_SHA256_AMD64=[0-9a-f]{64}", "BPFTOOL_SHA256_ARM64=[0-9a-f]{64}"])
            Assert.Single(Regex.Matches(dockerfile, $"(?m)^ARG {pin}$"));
        foreach (var package in (string[])["ethtool", "iproute2", "iptables", "iputils-ping", "kmod", "nftables"])
            Assert.Matches($@"apt-get .*install .* {package}[ ;]", dockerfile);
    }

    private static List<CpioEntry> Entries(string initramfs)
    {
        var plain = new MemoryStream();
        using (var gzip = new GZipStream(File.OpenRead(initramfs), CompressionMode.Decompress))
            gzip.CopyTo(plain);
        return Archives.ReadCpio(plain.ToArray());
    }

    [Theory]
    [InlineData(false, false, null, "/home/u/.cache/nbpf")]
    [InlineData(false, false, "/xdg", "/xdg/nbpf")]
    [InlineData(false, true, "/xdg", "/home/u/Library/Caches/nbpf")]
    [InlineData(true, false, null, "/local/nbpf/cache")]
    public void The_cache_is_where_each_system_keeps_one(bool windows, bool macOS, string? xdg, string expected)
    {
        var root = Cache.DefaultRoot(name => name == "XDG_CACHE_HOME" ? xdg : null, windows, macOS, "/home/u", "/local");

        Assert.Equal(expected, root.Replace('\\', '/'));
    }
}

public class PublisherTests
{
    [Fact]
    public async Task What_is_published_with_its_source_is_what_the_tool_fetches_and_a_tag_is_not_written_twice()
    {
        using var built = new TemporaryDirectory();
        using var cache = new TemporaryDirectory();
        built.Write("bzImage-6.1.196-nbpf", "an x86 kernel");
        built.Write("Image-7.4-nbpf", "an arm64 kernel");
        built.Write("config-6.1.196-nbpf", "CONFIG_BPF=y");
        built.Write("config-7.4-nbpf", "CONFIG_BPF=y");
        built.Write("SHA256SUMS", "");
        var registry = new FakeRegistry();
        var said = new List<string>();
        var publisher = new KernelPublisher(registry.Client("token"), said.Add);

        var found = KernelPublisher.Find(built.Path);
        Assert.Equal([("7.4", GuestArchitecture.Arm64), ("6.1.196", GuestArchitecture.X64)], found.Select(k => (k.Release, k.Architecture)));

        var source = "the source"u8.ToArray();
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(source));
        await Assert.ThrowsAsync<ToolException>(() => publisher.PublishSourceAsync("6.1.196", new string('0', 64), (to, _) => to.WriteAsync(source).AsTask()));
        Assert.Empty(registry.Manifests);
        await publisher.PublishSourceAsync("6.1.196", hash, (to, _) => to.WriteAsync(source).AsTask());
        foreach (var (release, architecture, image) in found)
            Assert.True(await publisher.PublishAsync(release, architecture, image));
        Assert.False(await publisher.PublishAsync(found[0].Release, found[0].Architecture, found[0].Image));

        Assert.True(registry.Manifests.ContainsKey("source-6.1.196"));
        var store = new KernelStore(new Cache(cache.Path), null, () => registry.Client(), offline: false, _ => { });
        Assert.Equal("an x86 kernel", File.ReadAllText(await store.GetAsync("6.1.196", GuestArchitecture.X64)));
        Assert.Equal("an arm64 kernel", File.ReadAllText(await store.GetAsync("7.4", GuestArchitecture.Arm64)));
        Assert.Equal("https://cdn.kernel.org/pub/linux/kernel/v6.x/linux-6.1.196.tar.xz", KernelPublisher.SourceUrl("6.1.196").ToString());
    }
}

public class TestRunnerTests
{
    private static byte[] Package(params string[] entries)
    {
        var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(name);
            }
        }

        return bytes.ToArray();
    }

    [Theory]
    [InlineData("net9.0")]
    [InlineData("net10.0")]
    public void The_console_runner_is_taken_from_the_folder_that_holds_it(string framework)
    {
        using var directory = new TemporaryDirectory();
        var folder = $"contentFiles/any/{framework}/";

        Registry.TestRunner.Extract(
            Package(
                folder + "vstest.console.dll", folder + "Extensions/logger.dll", folder + "de/x.resources.dll", folder + "TestHostNetFramework/testhost.exe",
                "lib/net462/other.dll"),
            directory.Path);

        Assert.Equal(
            ["Extensions/logger.dll", "vstest.console.dll"],
            Directory.GetFiles(directory.Path, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(directory.Path, f).Replace('\\', '/')).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_package_without_the_runner_or_with_a_path_above_its_directory_is_refused()
    {
        using var directory = new TemporaryDirectory();

        Assert.Throws<ToolException>(() => Registry.TestRunner.Extract(Package("lib/net10.0/other.dll"), directory.Path));
        Assert.Throws<ToolException>(() => Registry.TestRunner.Extract(
            Package("contentFiles/any/net10.0/vstest.console.dll", "contentFiles/any/net10.0/../../../escape"), Path.Combine(directory.Path, "inside")));
    }
}
