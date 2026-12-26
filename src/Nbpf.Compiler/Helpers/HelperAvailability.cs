using Nbpf.Compiler.Frontend;

namespace Nbpf.Compiler.Helpers;

/// <summary>One kernel whose helper availability was measured by loading a program that calls each helper.</summary>
/// <param name="Release">The kernel's release string, such as <c>6.8.12-nbpf</c>.</param>
/// <param name="Version">Its major and minor.</param>
/// <param name="Available">
/// Program type name (the loader's <c>BpfProgType</c>) to the helper ids that loaded. Where the hooks of a type differ, the type's own entry is the hook
/// it was probed with and each other hook measured has one of its own (<c>CgroupSockopt/setsockopt</c>).
/// </param>
internal sealed record ProbedKernel(string Release, KernelVersion Version, IReadOnlyDictionary<string, IReadOnlySet<int>> Available);

/// <summary>What the helper table knows about whether a helper may be called, for one program kind and target kernel.</summary>
internal enum HelperVerdict
{
    /// <summary>Fine, or nothing says otherwise.</summary>
    Allowed,

    /// <summary>The target is older than the release that added the helper.</summary>
    TooNew,

    /// <summary>The kernels measured do not let this program type call it.</summary>
    WrongProgramType,

    /// <summary>It was refused on the nearest older kernel measured and allowed on a newer one: it needs that release.</summary>
    NeedsNewerKernel,
}

internal sealed record HelperDecision(HelperVerdict Verdict, KernelVersion? Needs = null, string? Detail = null)
{
    internal static readonly HelperDecision Ok = new(HelperVerdict.Allowed);
}

/// <summary>
/// Decides whether a program of some kind may call a helper on the target kernel. A helper is too new when
/// the target is older than the release whose header first listed it. Which program types may call a helper
/// is not in any header; it was measured by loading real programs (<c>eng/helper-probes</c>), so it is only
/// known for the kernels measured. Between two measured kernels the answer is "unknown", which allows. So is the
/// answer for a hook no kernel was measured on: what one hook of a type may call says nothing of what another may.
/// </summary>
internal static class HelperAvailability
{
    /// <summary>
    /// The name the probe files have for a program kind in a section (the loader's program type name, and the hook where hooks differ), or null when it
    /// can't be probed (tracing programs need an attach target).
    /// </summary>
    internal static string? ProbeTypeOf(ProgramKind kind, string? section = null) => kind switch
    {
        // Which helpers these may call depends on the hook. The type's own entry was measured on the hook named here (the loader's probe).
        ProgramKind.CgroupSockopt when section is not (null or "cgroup/getsockopt") => $"{kind}/{section["cgroup/".Length..]}",
        ProgramKind.CgroupSockAddr when section is not (null or "cgroup/connect4") => $"{kind}/{section["cgroup/".Length..]}",
        ProgramKind.Xdp => "Xdp",
        ProgramKind.Tc or ProgramKind.Netkit => "SchedCls",
        ProgramKind.Tracepoint => "Tracepoint",
        ProgramKind.Kprobe => "Kprobe",
        ProgramKind.Fentry or ProgramKind.Fexit or ProgramKind.Freplace or ProgramKind.BtfTracepoint or ProgramKind.FmodRet or ProgramKind.Iterator => null,
        ProgramKind.LsmCgroup => "Lsm",
        _ => kind.ToString(), // the others are named as the loader names their program type
    };

    internal static HelperDecision Decide(HelperInfo helper, ProgramKind kind, KernelVersion target, IReadOnlyList<ProbedKernel>? probed = null, string? section = null)
    {
        if (helper.Since > target)
            return new HelperDecision(HelperVerdict.TooNew, helper.Since);

        probed ??= HelperTable.Probed;
        if (ProbeTypeOf(kind, section) is not { } type)
            return HelperDecision.Ok;

        // A kernel older than the helper cannot say which program types may call it: it simply does not have it. Only the
        // kernels that already had the helper speak.
        var kernels = probed.Where(k => k.Available.ContainsKey(type) && k.Version >= helper.Since).OrderBy(k => k.Version).ToList();
        if (kernels.Count == 0)
            return HelperDecision.Ok;

        // The newest measured kernel that is not newer than the target says what is known at the target.
        var atOrBelow = kernels.LastOrDefault(k => k.Version <= target);
        // The first kernel above the target that lets the program type call it, not just the next kernel up.
        var above = kernels.FirstOrDefault(k => k.Version > target && k.Available[type].Contains(helper.Id));

        if (atOrBelow is not null && atOrBelow.Available[type].Contains(helper.Id))
            return HelperDecision.Ok;

        if (above is not null && above.Available[type].Contains(helper.Id))
        {
            // Refused (or never measured) at the target's neighbour below, allowed above: it arrived in between.
            return atOrBelow is null
                ? HelperDecision.Ok // nothing measured at or below the target: no claim
                : new HelperDecision(HelperVerdict.NeedsNewerKernel, above.Version, $"refused on {atOrBelow.Release}, allowed on {above.Release}");
        }

        // Refused on every measured kernel that could speak for the target.
        if (atOrBelow is null)
            return HelperDecision.Ok;
        var newest = kernels[^1];
        return new HelperDecision(HelperVerdict.WrongProgramType, null, $"it was refused for {type} programs on {atOrBelow.Release}" + (newest != atOrBelow ? $" and on {newest.Release}" : ""));
    }
}

/// <summary>Reads the text form of one probe file: <c>Type: 1-3,5,7-9</c> per program type.</summary>
internal static class ProbeFile
{
    internal static ProbedKernel Parse(string release, KernelVersion version, string text)
    {
        var available = new Dictionary<string, IReadOnlySet<int>>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = line.IndexOf(':');
            var ids = new HashSet<int>();
            foreach (var part in line[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var range = part.Split('-');
                var first = int.Parse(range[0]);
                var last = range.Length > 1 ? int.Parse(range[1]) : first;
                for (var id = first; id <= last; id++)
                    ids.Add(id);
            }

            available[line[..colon]] = ids;
        }

        return new ProbedKernel(release, version, available);
    }
}
