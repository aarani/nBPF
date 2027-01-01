namespace Nbpf.Core.Verifier;

/// <summary>One BPF helper: its id, the kernel's name without the <c>bpf_</c> prefix, and the first release whose header lists it.</summary>
internal sealed record KernelHelper(int Id, string Name, Version Since)
{
    /// <summary>The kernel's own name, <c>bpf_ktime_get_ns</c>.</summary>
    internal string KernelName => "bpf_" + Name;
}

/// <summary>One kernel whose helper availability was measured by loading a program that calls each helper.</summary>
/// <param name="Release">The kernel's release string, such as <c>6.8.12-nbpf</c>.</param>
/// <param name="Version">Its major and minor.</param>
/// <param name="Available">
/// Program type name (the loader's <c>BpfProgType</c>) to the helper ids that loaded. Where the hooks of a type differ, the type's own entry is the hook
/// it was probed with and each other hook measured has one of its own (<c>CgroupSockopt/setsockopt</c>).
/// </param>
internal sealed record MeasuredKernel(string Release, Version Version, IReadOnlyDictionary<string, IReadOnlySet<int>> Available)
{
    /// <summary>A kernel of <c>MeasuredKernels.g.cs</c>, whose probe file is there as UTF-8, which is half the size of a string in the assembly.</summary>
    internal static MeasuredKernel Parse(string release, Version version, ReadOnlySpan<byte> utf8) =>
        new(release, version, ParseAvailable(System.Text.Encoding.UTF8.GetString(utf8)));

    /// <summary>Reads the text form of one probe file: <c>Type: 1-3,5,7-9</c> per program type.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlySet<int>> ParseAvailable(string text)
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

        return available;
    }
}

/// <summary>
/// What is known of the kernel's helpers: names and first releases, read from the kernel's headers (<c>KernelHelpers.g.cs</c>), and which program types may
/// call each on the kernels measured (<c>MeasuredKernels.g.cs</c>). Both are written by <c>eng/gen-helpers.cs</c>. The compiler builds its table, which has
/// the prototypes too, on these.
/// </summary>
internal static partial class KernelHelpers
{
    /// <summary>The helper with this id, or null.</summary>
    internal static KernelHelper? Find(int id) => id >= 1 && id <= All.Length ? All[id - 1] : null;
}
