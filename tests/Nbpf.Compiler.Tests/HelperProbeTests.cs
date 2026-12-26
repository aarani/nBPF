using System.Collections.Concurrent;
using System.Text;
using Nbpf.Compiler.Helpers;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.Tests;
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
        List<int> Loading(BpfProgType type, uint hook) => Enumerable.Range(1, ProbeUpTo).Where(id => Has(kernel, type, hook, id)).ToList();
        foreach (var type in Types())
        {
            result[type.ToString()] = Loading(type, KernelFeatures.ProbeExpectedAttachType(type));
            foreach (var hook in KernelFeatures.HelperHooks(type).Skip(1).Where(h => kernel.HasHook(type, h)))
                result[KernelFeatures.HelperProbeName(type, hook)] = Loading(type, (uint)hook);
        }

        return result;
    }

    /// <summary>
    /// What the kernel answered the load behind each helper found to be there, under the name it is measured by: the errno and the end of the log, for the
    /// failure messages below. The probes cache, so it is whichever test asked first that sees the load.
    /// </summary>
    private static readonly ConcurrentDictionary<(string, int), string> Answers = new();

    private static bool Has(KernelFeatures kernel, BpfProgType type, uint hook, int id)
    {
        string? answer = null;
        BpfSyscall.ProgLoadHook = (log, load) =>
        {
            var result = load();
            var text = Encoding.ASCII.GetString(log, 0, Math.Max(Array.IndexOf<byte>(log, 0), 0));
            answer = (result < 0 ? $"errno {-result}" : "a program") + ", log: " +
                     string.Join(" | ", text.Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(4));
            return result;
        };
        try
        {
            var has = kernel.HasHelper(type, hook, id);
            if (has && answer is not null) // the helper's load is the last one, after any the probe needed first
                Answers[(KernelFeatures.HelperProbeName(type, (CgroupAttachType)hook), id)] = answer;
            return has;
        }
        finally
        {
            BpfSyscall.ProgLoadHook = null;
        }
    }

    private static string Answer(string name, int id) =>
        Answers.TryGetValue((name, id), out var answer) ? $"the probe's load answered {answer}" : "the probe's load was made before this test";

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

    /// <summary>
    /// A helper that loads is one the table has, and one the kernel's own header lists (the <c>enum bpf_func_id</c> in its BTF) under the same id and name.
    /// On an upstream kernel it also loads no earlier than the release whose header the table read it from. A distribution's kernel that backports helpers
    /// has them before that release, and its number says nothing of which (NBPF_IGNORE_KERNEL_RELEASE): there only the first two can be claimed, that what
    /// was backported kept upstream's ids.
    /// </summary>
    [KernelFact]
    public void No_helper_is_available_before_the_release_whose_header_lists_it()
    {
        var version = RunningVersion;
        var measured = Measure();
        Assert.NotEmpty(measured);
        var header = KernelAnswers.Enumerators("bpf_func_id").ToDictionary(v => v.Value, v => v.Name);
        Assert.NotEmpty(header);

        var wrong = new List<string>();
        foreach (var (type, ids) in measured)
            foreach (var id in ids)
            {
                var helper = HelperTable.Find(id);
                if (helper is null)
                {
                    wrong.Add($"{type}: helper {id} loads on {Release} but is not in the table (newest release read: {HelperTable.NewestRelease}); {Answer(type, id)}");
                    continue;
                }

                var listed = header.GetValueOrDefault(id);
                if (listed != "BPF_FUNC_" + helper.KernelName["bpf_".Length..])
                    wrong.Add($"{type}: helper {id} loads on {Release} as {helper.KernelName}, which its header lists as {listed ?? "nothing"}; {Answer(type, id)}");
                if (KernelReleaseGate.Believed && helper.Since > version)
                    wrong.Add($"{type}: {helper.KernelName} loads on {Release} but the table says it arrived in {helper.Since}; {Answer(type, id)}");
            }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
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
        var actual = Format(measured);
        if (recorded != actual)
        {
            var unrecorded = measured.SelectMany(m => m.Value.Except(Recorded(recorded, m.Key)).Select(id => $"{m.Key}: helper {id}; {Answer(m.Key, id)}"));
            Assert.Fail($"The checked-in probe file is not what {Release} measures.\nrecorded:\n{recorded}measured:\n{actual}{string.Join("\n", unrecorded)}");
        }
    }

    /// <summary>The helper ids a probe file records under <paramref name="name"/>.</summary>
    private static IEnumerable<int> Recorded(string file, string name) =>
        file.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith(name + ":", StringComparison.Ordinal))
            .SelectMany(line => line[(name.Length + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .SelectMany(range => range.Split('-') is var ends && int.Parse(ends[0]) is var first
                ? Enumerable.Range(first, int.Parse(ends[^1]) - first + 1)
                : []);
}
