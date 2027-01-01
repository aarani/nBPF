namespace Nbpf.Tool.Kernels;

/// <summary>A kernel that can be booted: a release pinned in <c>eng/kernel/versions.tsv</c>, and whether its series is supported.</summary>
/// <param name="Release">The release, such as <c>6.12.123</c> or <c>7.4</c>.</param>
/// <param name="Support">What <c>eng/supported-kernels.tsv</c> says of its series, or null when the series is not supported.</param>
internal sealed record SupportedKernel(string Release, Support? Support)
{
    public Version Series => KernelList.SeriesOf(Release);

    public string SeriesName => $"{Series.Major}.{Series.Minor}";
}

/// <summary>What of nBPF is supported on a kernel series (KERNELS.md).</summary>
internal enum Support
{
    /// <summary>The loader, not programs compiled from C#.</summary>
    Loader,

    /// <summary>The loader and programs compiled from C#.</summary>
    Compiled,
}

/// <summary>The kernels the tool knows: the supported series, and the releases pinned for them.</summary>
internal sealed class KernelList
{
    private KernelList(IReadOnlyList<SupportedKernel> supported, IReadOnlyList<SupportedKernel> pinned)
    {
        Supported = supported;
        Pinned = pinned;
    }

    /// <summary>One kernel for each supported series, the oldest series first: the newest release pinned of it.</summary>
    public IReadOnlyList<SupportedKernel> Supported { get; }

    /// <summary>Every pinned release, of a supported series or not.</summary>
    public IReadOnlyList<SupportedKernel> Pinned { get; }

    private static readonly Lazy<KernelList> FromResources = new(() => Parse(
        Resources.Text("supported-kernels.tsv"),
        Resources.Text("recipe/eng/kernel/versions.tsv")));

    /// <summary>The list this build of the tool was made with.</summary>
    public static KernelList Default => FromResources.Value;

    /// <param name="supported">The text of <c>eng/supported-kernels.tsv</c>.</param>
    /// <param name="versions">The text of <c>eng/kernel/versions.tsv</c>.</param>
    public static KernelList Parse(string supported, string versions)
    {
        var releases = Rows(versions).Select(fields => fields[0]).ToList();
        var series = new Dictionary<Version, Support>();
        foreach (var fields in Rows(supported))
        {
            if (fields.Length < 2 || !Version.TryParse(fields[0], out var version) || fields[1] is not ("loader" or "compiled"))
                throw new FormatException($"supported-kernels.tsv: a line is '<series> loader|compiled', not '{string.Join(' ', fields)}'.");
            series.Add(version, fields[1] == "compiled" ? Support.Compiled : Support.Loader);
        }

        var chosen = new List<SupportedKernel>();
        foreach (var (version, support) in series.OrderBy(s => s.Key))
        {
            var release = releases.Where(r => SeriesOf(r) == version).OrderByDescending(Parts).FirstOrDefault()
                ?? throw new FormatException($"supported-kernels.tsv names {version}, of which eng/kernel/versions.tsv pins no release.");
            chosen.Add(new SupportedKernel(release, support));
        }

        var pinned = releases.Select(r => new SupportedKernel(r, series.TryGetValue(SeriesOf(r), out var support) ? support : null)).ToList();
        return new KernelList(chosen, pinned);
    }

    public static Version SeriesOf(string release)
    {
        var version = Parts(release);
        return new Version(version.Major, version.Minor);
    }

    private static Version Parts(string release)
    {
        // A release candidate or a distribution's suffix is not part of the number.
        var end = 0;
        while (end < release.Length && (char.IsAsciiDigit(release[end]) || release[end] == '.'))
            end++;
        return Version.TryParse(release[..end].TrimEnd('.'), out var version)
            ? version
            : throw new FormatException($"'{release}' is not a kernel release.");
    }

    private static IEnumerable<string[]> Rows(string text) =>
        text.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries));
}
