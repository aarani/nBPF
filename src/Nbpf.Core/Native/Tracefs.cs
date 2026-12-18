using System.Globalization;

namespace Nbpf.Core.Native;

/// <summary>
/// Tracepoint ids, read from tracefs as libbpf does. tracefs lives at
/// /sys/kernel/tracing, or under debugfs at /sys/kernel/debug/tracing on older setups.
/// Neither is necessarily mounted, notably inside containers; nBPF only reads it and
/// never mounts it.
/// </summary>
internal static class Tracefs
{
    private static readonly string[] Roots = ["/sys/kernel/tracing", "/sys/kernel/debug/tracing"];

    /// <summary>The first tracefs mount with an events directory, or null if there is none.</summary>
    internal static string? Root
    {
        get
        {
            foreach (var root in Roots)
            {
                if (Directory.Exists(Path.Combine(root, "events")))
                    return root;
            }
            return null;
        }
    }

    /// <summary>The id perf_event_open needs for tracepoint <c>category/name</c>.</summary>
    internal static uint TracepointId(string category, string name)
    {
        ValidateComponent(category, nameof(category));
        ValidateComponent(name, nameof(name));

        string root = Root ?? throw new BpfException(
            "tracefs is not mounted: neither /sys/kernel/tracing nor /sys/kernel/debug/tracing " +
            "has an events directory, so tracepoint ids can't be looked up. Mount it with: " +
            "mount -t tracefs nodev /sys/kernel/tracing",
            errno: 2);

        string path = Path.Combine(root, "events", category, name, "id");
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ArgumentException(
                $"There is no tracepoint '{category}/{name}' ({path} does not exist). " +
                $"The available ones are listed under {Path.Combine(root, "events")}.", e);
        }
        catch (UnauthorizedAccessException)
        {
            throw new BpfPermissionException(
                $"Reading {path}", errno: 13,
                "tracefs is readable only by root (or a user given access to it) on most systems.");
        }

        if (!uint.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
            throw new InvalidDataException($"{path} does not hold a tracepoint id: '{text.Trim()}'.");
        return id;
    }

    /// <summary>Each part is one directory name: no separators, no "." or "..".</summary>
    private static void ValidateComponent(string value, string parameter)
    {
        ArgumentException.ThrowIfNullOrEmpty(value, parameter);
        if (value is "." or ".." || value.Contains('/') || value.Contains('\0'))
            throw new ArgumentException($"'{value}' is not a tracepoint {parameter}.", parameter);
    }
}
