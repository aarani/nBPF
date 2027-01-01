namespace Nbpf.Tool.Kernels;

/// <summary>
/// Which kernels to boot: every supported series for what is run (<c>all</c>), the project's target alone (<c>target</c>), or the ones named
/// (<c>5.15,6.12</c>, as series or as releases).
/// </summary>
internal static class KernelSelection
{
    /// <summary>The compiler's default target, which <c>NbpfTargetKernel</c> is when a project does not set it.</summary>
    public static readonly Version DefaultTarget = new(5, 15);

    /// <param name="list">The kernels there are.</param>
    /// <param name="spec"><c>all</c>, <c>target</c>, or a comma-separated list of series and releases.</param>
    /// <param name="compiled">Whether programs compiled from C# are run, which are supported from 5.15 on; the loader alone from 5.4.</param>
    /// <param name="target">The project's target: the oldest kernel its programs must load on.</param>
    public static IReadOnlyList<SupportedKernel> Select(KernelList list, string spec, bool compiled, Version? target)
    {
        var floor = Series(target ?? DefaultTarget);
        var supported = list.Supported.Where(k => !compiled || k.Support == Support.Compiled).ToList();
        switch (spec.Trim())
        {
            case "all":
            {
                var chosen = compiled ? supported.Where(k => k.Series >= floor).ToList() : supported;
                return chosen.Count > 0 ? chosen : throw NoneFor(floor, list);
            }

            case "target":
                return [supported.FirstOrDefault(k => k.Series >= floor) ?? throw NoneFor(floor, list)];

            case "":
                throw new ToolException("--kernels needs 'all', 'target' or a list such as 5.15,6.12.");

            default:
            {
                var chosen = new List<SupportedKernel>();
                foreach (var name in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var kernel = list.Pinned.FirstOrDefault(k => k.Release == name)
                        ?? list.Supported.FirstOrDefault(k => k.SeriesName == name)
                        ?? list.Pinned.LastOrDefault(k => k.SeriesName == name)
                        ?? throw new ToolException(
                            $"There is no kernel '{name}'. The supported series are {string.Join(", ", list.Supported.Select(k => k.SeriesName))}, "
                            + $"and the releases {string.Join(", ", list.Pinned.Select(k => k.Release))}.");
                    if (!chosen.Contains(kernel))
                        chosen.Add(kernel);
                }

                return chosen;
            }
        }
    }

    private static Version Series(Version version) => new(version.Major, version.Minor);

    private static ToolException NoneFor(Version floor, KernelList list) =>
        new($"No supported series is {floor} or newer, the project's target (NbpfTargetKernel). The newest is {list.Supported[^1].SeriesName}.");
}
