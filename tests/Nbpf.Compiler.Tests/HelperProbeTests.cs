using Nbpf.Compiler.Helpers;
using Nbpf.Core;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The helper table against real kernels. The kernel headers say when each helper first appeared, but not
/// which program types may call it, so that is measured: a program that only calls the helper is loaded as
/// each program type, and the verifier's refusal of the helper id (or not) is the answer (the loader's own
/// <see cref="KernelFeatures.HasHelper"/>). The results for the kernels that can be run are checked in under
/// <c>eng/helper-probes</c> and feed <c>HelperPrograms.g.cs</c>; set <c>NBPF_DUMP_HELPER_PROBES</c> to a
/// directory to write the file for the running kernel (see <c>eng/gen-helper-probes.sh</c>).
/// </summary>
public class HelperProbeTests
{
    /// <summary>Probed with ids beyond the table's last, so a kernel newer than the headers read shows up.</summary>
    private const int ProbeUpTo = 260;

    private static string Release => File.ReadAllText("/proc/sys/kernel/osrelease").Trim();

    private static KernelVersion RunningVersion => KernelVersion.TryParse(Release, out var v) ? v : throw new InvalidOperationException($"cannot read a version from '{Release}'");

    /// <summary>The program types a bare helper call can be loaded as and the running kernel has.</summary>
    private static List<BpfProgType> Types() => Enum.GetValues<BpfProgType>()
        .Where(t => t != BpfProgType.Unspec && KernelFeatures.CanProbeHelpers(t) && KernelFeatures.Running.HasProgramType(t))
        .ToList();

    /// <summary>
    /// What each program type may call, under the type's name; for a type whose hooks may not call the same helpers, that is the hook it is probed with,
    /// and every other hook the kernel has is measured under a name of its own.
    /// </summary>
    private static SortedDictionary<string, List<int>> Measure()
    {
        var kernel = KernelFeatures.Running;
        var result = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
        List<int> Loading(BpfProgType type, uint hook) => Enumerable.Range(1, ProbeUpTo).Where(id => kernel.HasHelper(type, hook, id)).ToList();
        foreach (var type in Types())
        {
            result[type.ToString()] = Loading(type, KernelFeatures.ProbeExpectedAttachType(type));
            foreach (var hook in KernelFeatures.HelperHooks(type).Skip(1).Where(h => kernel.HasHook(type, h)))
                result[KernelFeatures.HelperProbeName(type, hook)] = Loading(type, (uint)hook);
        }

        return result;
    }

    internal static string Format(SortedDictionary<string, List<int>> measured) =>
        string.Concat(measured.Select(m => $"{m.Key}: {Ranges(m.Value)}\n"));

    private static string Ranges(List<int> ids)
    {
        var parts = new List<string>();
        for (var i = 0; i < ids.Count;)
        {
            var j = i;
            while (j + 1 < ids.Count && ids[j + 1] == ids[j] + 1)
                j++;
            parts.Add(j == i ? $"{ids[i]}" : $"{ids[i]}-{ids[j]}");
            i = j + 1;
        }

        return string.Join(",", parts);
    }

    [KernelFact(EnvironmentVariable = "NBPF_DUMP_HELPER_PROBES")]
    public void Dump_what_the_running_kernel_allows()
    {
        var directory = Environment.GetEnvironmentVariable("NBPF_DUMP_HELPER_PROBES")!;
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, Release + ".txt");
        File.WriteAllText(path, Format(Measure()));
        Console.WriteLine($"wrote {path}");
    }

    [KernelFact]
    public void No_helper_is_available_before_the_release_whose_header_lists_it()
    {
        var version = RunningVersion;
        var measured = Measure();
        Assert.NotEmpty(measured);

        var tooEarly = new List<string>();
        foreach (var (type, ids) in measured)
            foreach (var id in ids)
            {
                var helper = HelperTable.Find(id);
                if (helper is null)
                    tooEarly.Add($"{type}: helper {id} loads on {Release} but is not in the table (newest release read: {HelperTable.NewestRelease})");
                else if (helper.Since > version)
                    tooEarly.Add($"{type}: {helper.KernelName} loads on {Release} but the table says it arrived in {helper.Since}");
            }

        Assert.True(tooEarly.Count == 0, string.Join("\n", tooEarly));
    }

    [KernelFact]
    public void Helpers_the_headers_date_before_this_kernel_load_for_some_program_type()
    {
        var version = RunningVersion;
        var measured = Measure();
        var loadable = measured.Values.SelectMany(v => v).ToHashSet();

        // Some helpers are for program types that cannot be probed (tracing, struct_ops) or for none this
        // loader has, so not all of them load; but most do, and a table that put a release too late would
        // lose a lot of them. The bound is deliberately loose.
        var expected = HelperTable.All.Where(h => h.Since <= version).ToList();
        var missing = expected.Count(h => !loadable.Contains(h.Id));
        Assert.True(loadable.Count >= expected.Count / 3, $"{loadable.Count} of {expected.Count} helpers dated before {version} load on {Release}; {missing} do not");
    }

    [KernelFact]
    public void The_checked_in_probe_file_for_this_kernel_is_still_true()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "HelperProbes", Release + ".txt");
        if (!File.Exists(path))
            return; // a kernel nobody has recorded (the CI runner's own, for one): nothing to compare

        // A program type or a hook the probe learnt after the file was written has nothing recorded to compare with.
        var recorded = File.ReadAllText(path);
        var measured = Measure();
        foreach (var type in measured.Keys.Where(t => !recorded.Contains(t + ":", StringComparison.Ordinal)).ToList())
            measured.Remove(type);
        Assert.Equal(recorded, Format(measured));
    }
}
