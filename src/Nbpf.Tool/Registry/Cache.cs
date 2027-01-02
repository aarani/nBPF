namespace Nbpf.Tool.Registry;

/// <summary>
/// Where what was downloaded is kept, for the user: <c>$XDG_CACHE_HOME/nbpf</c> (<c>~/.cache/nbpf</c>) on Linux, <c>~/Library/Caches/nbpf</c> on macOS,
/// <c>%LOCALAPPDATA%\nbpf\cache</c> on Windows, and <c>NBPF_CACHE</c> anywhere.
/// </summary>
internal sealed class Cache(string root)
{
    public string Root { get; } = root;

    public static Cache Default() => new(DefaultRoot(
        Environment.GetEnvironmentVariable,
        OperatingSystem.IsWindows(),
        OperatingSystem.IsMacOS(),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));

    internal static string DefaultRoot(Func<string, string?> environment, bool windows, bool macOS, string home, string localApplicationData)
    {
        if (environment("NBPF_CACHE") is { Length: > 0 } chosen)
            return Path.GetFullPath(chosen);
        if (windows)
            return Path.Combine(localApplicationData, "nbpf", "cache");
        if (macOS)
            return Path.Combine(home, "Library", "Caches", "nbpf");
        return environment("XDG_CACHE_HOME") is { Length: > 0 } xdg && Path.IsPathRooted(xdg)
            ? Path.Combine(xdg, "nbpf")
            : Path.Combine(home, ".cache", "nbpf");
    }

    public string PathOf(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>
    /// The file at <paramref name="parts"/>, made by <paramref name="write"/> when it is not there. It appears under its name only when it is complete, so a run
    /// that was stopped leaves nothing half written, and of two runs at once one wins.
    /// </summary>
    public async Task<string> GetOrAddAsync(Func<Stream, Task> write, params string[] parts)
    {
        var path = PathOf(parts);
        if (File.Exists(path))
            return path;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var partial = path + ".partial-" + Guid.NewGuid().ToString("N");
        try
        {
            await using (var stream = new FileStream(partial, FileMode.CreateNew, FileAccess.Write))
                await write(stream);
            File.Move(partial, path, overwrite: true);
        }
        catch (IOException) when (File.Exists(path))
        {
            // Another run made it while this one did.
        }
        finally
        {
            File.Delete(partial);
        }

        return path;
    }
}
