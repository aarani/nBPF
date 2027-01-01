using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Nbpf.Tool.Images;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Registry;

/// <summary>One thing added to the guest's image: a package of Ubuntu's, or bpftool's release archive.</summary>
internal sealed record GuestPackage(string Architecture, string Name, string Version, string Sha256, Uri Url);

/// <summary>
/// The commands a test of eBPF programs runs that Microsoft's image does not have: <c>ip</c> and <c>tc</c> (iproute2), <c>ping</c>, <c>nft</c>, <c>iptables</c>,
/// <c>ethtool</c>, kmod's and <c>bpftool</c>. Ubuntu's own packages from snapshot.ubuntu.com, which keeps every file it ever served, and libbpf's build of
/// bpftool from its release, each checked against the SHA-256 in <c>guest-packages.tsv</c>. Nothing of them is redistributed.
/// </summary>
internal static class GuestTools
{
    // update-alternatives makes these when dpkg configures iptables, which nothing does here: the nftables front end, Ubuntu's default.
    private static readonly string[] IptablesCommands = ["iptables", "iptables-restore", "iptables-save", "ip6tables", "ip6tables-restore", "ip6tables-save"];

    private static readonly Lazy<string> Embedded = new(() => Resources.Text("guest-packages.tsv").Replace("\r\n", "\n"));

    /// <summary>A hash of the pins, which an initramfs written from them is cached under.</summary>
    public static string Pins => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Embedded.Value)))[..8];

    /// <summary>What is added for <paramref name="architecture"/>.</summary>
    public static IReadOnlyList<GuestPackage> Packages(GuestArchitecture architecture) => Parse(Embedded.Value)
        .Where(p => p.Architecture == architecture.ImagePlatform())
        .ToList();

    internal static List<GuestPackage> Parse(string text)
    {
        var rows = text.Split('\n').Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t')).ToList();
        var snapshot = rows.Single(r => r[0] == "snapshot")[1];
        var ubuntu = new Uri($"https://snapshot.ubuntu.com/ubuntu/{snapshot}/");
        // A package's path is under the snapshot; bpftool's is a URL of its own.
        return rows.Where(r => r[0] != "snapshot").Select(r => new GuestPackage(r[0], r[1], r[2], r[3], new Uri(ubuntu, r[4]))).ToList();
    }

    /// <summary>Downloads what is added for <paramref name="architecture"/> and puts it into <paramref name="root"/>.</summary>
    public static async Task InstallAsync(RootFileSystem root, GuestArchitecture architecture, HttpClient http, Action<string> log,
        CancellationToken cancellationToken = default)
    {
        var packages = Packages(architecture);
        log($"fetching the guest's network tools ({architecture.Name()}), {packages.Count} packages, from snapshot.ubuntu.com and github.com (once)");
        foreach (var package in packages)
        {
            var content = await Download(http, package, log, cancellationToken);
            if (package.Name == "bpftool")
                AddBpftool(root, content);
            else
                root.Install(DebPackage.Data(content));
        }

        foreach (var command in IptablesCommands)
            root.Link("usr/sbin/" + command, "xtables-nft-multi");
    }

    /// <summary>The one program of bpftool's release archive, a static binary.</summary>
    internal static void AddBpftool(RootFileSystem root, byte[] archive)
    {
        using var reader = new TarReader(new GZipStream(new MemoryStream(archive), CompressionMode.Decompress));
        while (reader.GetNextEntry() is { } entry)
        {
            if (RootFileSystem.Normalize(entry.Name) != "bpftool" || entry.DataStream is null)
                continue;
            var content = new MemoryStream();
            entry.DataStream.CopyTo(content);
            root.Add("usr/sbin/bpftool", content.ToArray(), 0b111_101_101);
            return;
        }

        throw new ToolException("bpftool's release archive has no bpftool.");
    }

    private static async Task<byte[]> Download(HttpClient http, GuestPackage package, Action<string> log, CancellationToken cancellationToken)
    {
        // snapshot.ubuntu.com answers with an error now and then, and this is the third of three downloads a first run makes.
        for (var attempt = 1; ; attempt++)
        {
            byte[] content;
            try
            {
                content = await http.GetByteArrayAsync(package.Url, cancellationToken);
            }
            catch (HttpRequestException e) when (attempt < 4)
            {
                log($"{package.Url}: {e.Message} Trying again.");
                await Task.Delay(TimeSpan.FromSeconds(attempt * attempt * 2), cancellationToken);
                continue;
            }
            catch (HttpRequestException e)
            {
                throw new ToolException($"Can't fetch {package.Url}: {e.Message}", e);
            }

            var hash = Convert.ToHexStringLower(SHA256.HashData(content));
            return hash == package.Sha256
                ? content
                : throw new ToolException($"{package.Url} arrived with SHA-256 {hash}, which is not the pinned one. Nothing was used of it.");
        }
    }
}
