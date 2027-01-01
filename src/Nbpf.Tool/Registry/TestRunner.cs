using System.IO.Compression;
using System.Security.Cryptography;

namespace Nbpf.Tool.Registry;

/// <summary>
/// vstest's console runner, which <c>dotnet test</c> runs a built test project with, from its package on nuget.org (MIT), checked against the hash pinned here.
/// The guest has the .NET runtime and no SDK, so this is what runs the tests there.
/// </summary>
internal static class TestRunner
{
    public const string Version = "18.0.1";

    private const string Sha512 = "d915ee261f56ad7e73e4080381ad9588473c905576c7fb7222edbd098e68e506a3513ad14b64846813ff768dca12c38bf49a8151c28d7160703fc278fb7aed0f";

    private static readonly Uri Package =
        new($"https://api.nuget.org/v3-flatcontainer/microsoft.testplatform.cli/{Version}/microsoft.testplatform.cli.{Version}.nupkg");

    /// <summary>The directory with <c>vstest.console.dll</c>.</summary>
    public static async Task<string> GetAsync(Cache cache, HttpClient http, bool offline, Action<string> log, CancellationToken cancellationToken = default)
    {
        var directory = cache.PathOf("vstest", Version);
        if (File.Exists(Path.Combine(directory, "vstest.console.dll")))
            return directory;
        if (offline)
            throw new ToolException("The test runner is not cached, and --offline forbids fetching it.");

        log($"fetching the test runner (vstest {Version}) from nuget.org (once)");
        byte[] package;
        try
        {
            package = await http.GetByteArrayAsync(Package, cancellationToken);
        }
        catch (HttpRequestException e)
        {
            throw new ToolException($"Can't fetch {Package}: {e.Message}", e);
        }

        var hash = Convert.ToHexStringLower(SHA512.HashData(package));
        if (hash != Sha512)
            throw new ToolException($"{Package} arrived with SHA-512 {hash}, which is not the pinned one. Nothing was used of it.");

        // Unpacked beside its name and moved there whole, so a stopped run leaves nothing half written.
        var partial = directory + ".partial-" + Guid.NewGuid().ToString("N");
        try
        {
            Extract(package, partial);
            Directory.Move(partial, directory);
        }
        catch (IOException) when (Directory.Exists(directory))
        {
        }
        finally
        {
            if (Directory.Exists(partial))
                Directory.Delete(partial, recursive: true);
        }

        return directory;
    }

    /// <summary>The console runner's files, from the folder of the package that holds it, whichever .NET that is built for.</summary>
    internal static void Extract(byte[] package, string directory)
    {
        using var archive = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        var console = archive.Entries.FirstOrDefault(e => e.FullName.StartsWith("contentFiles/any/net", StringComparison.Ordinal) && e.FullName.EndsWith("/vstest.console.dll", StringComparison.Ordinal))
            ?? throw new ToolException("The test runner's package has no vstest.console.dll.");
        var folder = console.FullName[..^"vstest.console.dll".Length];
        var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        foreach (var entry in archive.Entries)
        {
            // Only the console runner: the package also has .NET Framework's test host and translations of every message.
            if (!entry.FullName.StartsWith(folder, StringComparison.Ordinal) || entry.FullName.EndsWith('/'))
                continue;
            var name = entry.FullName[folder.Length..];
            if (name.StartsWith("TestHostNetFramework/", StringComparison.Ordinal) || name.EndsWith(".resources.dll", StringComparison.Ordinal))
                continue;
            var path = Path.GetFullPath(Path.Combine(directory, name));
            if (!path.StartsWith(root, StringComparison.Ordinal))
                throw new ToolException($"The test runner's package names '{entry.FullName}', which leaves its directory.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path);
        }
    }
}
