using System.Runtime.InteropServices;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// kprobe_multi and uprobe_multi: the multi-probe fixtures count the getpgid system calls and the calls of usdt-target.so's
/// nbpf_multi_* functions that a thread the test names makes (ProbeThread). Where the kernel has the multi links they are attached with one;
/// the forced per-probe runs, and older kernels, use a kprobe or uprobe for each function.
/// </summary>
public class MultiProbeAttachTests
{
    private const int Calls = 5;

    private static readonly byte[] ProbeObject = Fixture("multi-probe.bpf.o");
    private static readonly byte[] CookieObject = Fixture("multi-cookie.bpf.o");

    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static string Getpgid => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getpgid" : "__x64_sys_getpgid";

    private static string Getsid => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getsid" : "__x64_sys_getsid";

    [DllImport("libc")]
    private static extern int getpgid(int pid);

    [DllImport("libc")]
    private static extern int getsid(int pid);

    // ---- Pure ------------------------------------------------------------------------

    [Theory]
    [InlineData("kprobe.multi/vfs_*", "vfs_*", false)]
    [InlineData("kretprobe.multi/do_sys_openat2", "do_sys_openat2", true)]
    public void Kprobe_multi_section_names_the_functions(string section, string pattern, bool isReturn)
        => Assert.Equal((pattern, isReturn), KprobeMultiAttachment.ParseSection(section));

    [Theory]
    [InlineData("uprobe.multi/usr/lib/libc.so.6:pthread_*", "usr/lib/libc.so.6", "pthread_*", false)]
    [InlineData("uretprobe.multi//opt/app:on?", "/opt/app", "on?", true)]
    public void Uprobe_multi_section_names_the_binary_and_functions(string section, string path, string pattern, bool isReturn)
        => Assert.Equal((path, pattern, isReturn), UprobeMultiAttachment.ParseSection(section));

    [Theory]
    [InlineData("kprobe.multi")]
    [InlineData("uprobe.multi")]
    [InlineData("uprobe.multi/bin/true")]
    public void Section_names_without_a_target_are_refused(string section)
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe, section);

        var refused = section.StartsWith('k')
            ? Assert.Throws<InvalidOperationException>(() => program.AttachKprobeMulti())
            : Assert.Throws<InvalidOperationException>(() => program.AttachUprobeMulti());
        Assert.Contains(section, refused.Message);
    }

    [Theory]
    [InlineData("vfs_*", "vfs_read", true)]
    [InlineData("vfs_*", "vfs_", true)]
    [InlineData("*_read", "vfs_read", true)]
    [InlineData("vfs_rea?", "vfs_read", true)]
    [InlineData("vfs_?", "vfs_read", false)]
    [InlineData("*a*b*", "xaxxbx", true)]
    [InlineData("*a*b", "xaxxbx", false)]
    [InlineData("vfs_read", "vfs_readv", false)]
    public void Patterns_match_as_globs(string pattern, string name, bool matches)
        => Assert.Equal(matches, ProbePatterns.Matches(pattern, name));

    [Fact]
    public void A_function_list_takes_no_patterns_and_one_cookie_each()
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe);

        Assert.Throws<ArgumentException>(() => program.AttachKprobeMulti(["vfs_*"]));
        Assert.Throws<ArgumentException>(() => program.AttachKprobeMulti([]));
        Assert.Throws<ArgumentException>(() => program.AttachKprobeMulti(["vfs_read"], [1, 2]));
        Assert.Throws<ArgumentException>(() => new BpfProgram(new BpfProgHandle(), BpfProgType.Xdp).AttachKprobeMulti("vfs_read"));
    }

    [LinuxFact]
    public void A_pattern_that_matches_nothing_in_a_binary_is_refused()
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe);

        var refused = Assert.Throws<ArgumentException>(() => program.AttachUprobeMulti(UsdtTarget.Path, "nbpf_nothing_*"));
        Assert.Contains("nbpf_nothing_*", refused.Message);
    }

    [Fact]
    public void Symbols_that_match_a_pattern_are_found_once_each()
    {
        var found = ElfSymbols.Functions(UsdtTarget.Path, name => ProbePatterns.Matches("nbpf_multi_*", name));

        Assert.Equal(["nbpf_multi_one", "nbpf_multi_two", "nbpf_multi_three"], found.Select(f => f.Name));
        Assert.Equal(3, found.Select(f => f.FileOffset).Distinct().Count());
        Assert.All(found, f => Assert.Equal(ElfSymbols.FileOffsetOf(UsdtTarget.Path, f.Name), f.FileOffset));
    }

    // ---- kprobe_multi ------------------------------------------------------------------

    [AttachFeatureFact]
    public void Kprobe_multi_sections_count_entries_and_returns()
    {
        using var obj = BpfObject.Load(ProbeObject);
        Target(obj);
        var entries = obj.Global<ulong>("kernel_entries");
        var returns = obj.Global<ulong>("kernel_returns");
        bool links = KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.KprobeMulti);

        using (var entry = obj.Programs["kernel_entry"].AttachKprobeMulti())
        using (var exit = obj.Programs["kernel_return"].AttachKprobeMulti())
        {
            Assert.Equal(links ? MultiProbeMechanism.Link : MultiProbeMechanism.PerProbe, entry.Mechanism);
            Assert.False(entry.IsReturnProbe);
            Assert.True(exit.IsReturnProbe);
            Assert.Contains(Getpgid, entry.Functions);

            CallGetpgid();
            Assert.True(entries.Value >= Calls, $"Counted {entries.Value} entries.");
            Assert.True(returns.Value >= Calls, $"Counted {returns.Value} returns.");
        }

        DetachSettle.Settle(CallGetpgid, () => entries.Value + returns.Value);
    }

    [AttachFeatureFact]
    public void A_probe_for_each_function_does_what_one_link_does()
    {
        using var obj = BpfObject.Load(ProbeObject);
        Target(obj);
        var entries = obj.Global<ulong>("kernel_entries");
        var program = obj.Programs["kernel_entry"];

        // A program loaded for the multi link takes no other attachment.
        if (program.LoadedForMulti == true)
        {
            Assert.Throws<InvalidOperationException>(() => program.AttachKprobeMulti([Getpgid], mechanism: MultiProbeMechanism.PerProbe));
            Assert.Throws<InvalidOperationException>(() => program.AttachKprobe(Getpgid));
            return;
        }

        using var attachment = program.AttachKprobeMulti([Getpgid, Getsid], mechanism: MultiProbeMechanism.PerProbe);
        Assert.Equal(MultiProbeMechanism.PerProbe, attachment.Mechanism);
        CallGetpgid();
        Assert.True(entries.Value >= Calls, $"Counted {entries.Value} entries.");
        Assert.Throws<InvalidOperationException>(() => attachment.Pin("/sys/fs/bpf/nbpf-never"));
    }

    [AttachFeatureFact]
    public void Forcing_a_kprobe_multi_link_works_or_says_what_it_needs()
    {
        using var obj = BpfObject.Load(ProbeObject);
        var program = obj.Programs["kernel_entry"];

        if (KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.KprobeMulti))
        {
            using var link = program.AttachKprobeMulti([Getpgid], mechanism: MultiProbeMechanism.Link);
            Assert.Equal(MultiProbeMechanism.Link, link.Mechanism);

            var missing = Assert.Throws<BpfException>(() => program.AttachKprobeMulti(["nbpf_no_such_function"]));
            Assert.Contains("available_filter_functions", missing.Message);
        }
        else
        {
            var refused = Assert.Throws<BpfFeatureUnsupportedException>(
                () => program.AttachKprobeMulti([Getpgid], mechanism: MultiProbeMechanism.Link));
            Assert.Equal("5.18", refused.MinimumKernel);
        }
    }

    [AttachFeatureFact]
    public void A_hand_assembled_program_is_attached_to_many_functions()
    {
        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        using var program = BpfProgram.LoadKprobeMulti(insns);

        using var attachment = program.AttachKprobeMulti([Getpgid, Getsid]);
        Assert.Equal([Getpgid, Getsid], attachment.Functions);
    }

    [AttachFeatureFact(Cookies = true)]
    public void Each_function_has_its_cookie()
    {
        using var obj = BpfObject.Load(CookieObject);
        Target(obj);
        var cookies = obj.Global<ulong>("kernel_cookies");

        using var attachment = obj.Programs["kernel_cookie"].AttachKprobeMulti([Getpgid, Getsid], [1000, 7]);
        ProbeThread.Run(() =>
        {
            getpgid(0);
            getsid(0);
            getsid(0);
        });

        Assert.Equal(1014u, cookies.Value);
    }

    // ---- uprobe_multi ------------------------------------------------------------------

    [AttachFeatureFact(UsdtTarget = true)]
    public void Uprobe_multi_counts_the_functions_a_pattern_names()
    {
        using var obj = BpfObject.Load(ProbeObject);
        Target(obj);
        var entries = obj.Global<ulong>("user_entries");
        var returns = obj.Global<ulong>("user_returns");
        bool links = KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.UprobeMulti);
        CallTargets(); // loads the library: the probes go on a mapped file too

        using (var entry = obj.Programs["user_entry"].AttachUprobeMulti(UsdtTarget.Path, "nbpf_multi_*"))
        using (var exit = obj.Programs["user_return"].AttachUretprobeMulti(UsdtTarget.Path, "nbpf_multi_*", Environment.ProcessId))
        {
            Assert.Equal(links ? MultiProbeMechanism.Link : MultiProbeMechanism.PerProbe, entry.Mechanism);
            Assert.Equal(3, entry.Functions.Count);
            Assert.True(exit.IsReturnProbe);

            CallTargets();
            Assert.Equal(3u * Calls, entries.Value);
            Assert.Equal(3u * Calls, returns.Value);
        }

        DetachSettle.Settle(CallTargets, () => entries.Value + returns.Value);
    }

    [AttachFeatureFact(UsdtTarget = true)]
    public void Uprobe_multi_takes_a_list_of_functions()
    {
        using var obj = BpfObject.Load(ProbeObject);
        Target(obj);
        var entries = obj.Global<ulong>("user_entries");
        var program = obj.Programs["user_entry"];

        using var attachment = program.AttachUprobeMulti(UsdtTarget.Path, ["nbpf_multi_two"]);
        CallTargets();
        Assert.Equal((ulong)Calls, entries.Value);
        Assert.Equal(ElfSymbols.FileOffsetOf(UsdtTarget.Path, "nbpf_multi_two"), Assert.Single(attachment.FileOffsets));
    }

    [AttachFeatureFact(Cookies = true, UsdtTarget = true)]
    public void Each_probed_function_has_its_cookie()
    {
        using var obj = BpfObject.Load(CookieObject);
        Target(obj);
        var cookies = obj.Global<ulong>("user_cookies");

        using var attachment = obj.Programs["user_cookie"].AttachUprobeMulti(
            UsdtTarget.Path, ["nbpf_multi_one", "nbpf_multi_three"], [1000, 7]);
        CallTargets();

        Assert.Equal(1007u * Calls, cookies.Value);
    }

    [AttachFeatureFact(UprobeMulti = true, UsdtTarget = true)]
    public void A_pinned_uprobe_multi_link_outlives_its_attachment()
    {
        if (!BpfFs.IsOnBpfFs(BpfFs.DefaultPath))
            return;
        using var pins = new PinDirectory();
        using var obj = BpfObject.Load(ProbeObject);
        Target(obj);
        var entries = obj.Global<ulong>("user_entries");

        using (var attachment = obj.Programs["user_entry"].AttachUprobeMulti(UsdtTarget.Path, "nbpf_multi_one"))
            attachment.Pin(pins["multi"]);
        CallTargets();
        Assert.Equal((ulong)Calls, entries.Value);
        using (var link = BpfLink.Open(pins["multi"]))
            Assert.Equal(BpfLinkType.UprobeMulti, link.Type);

        Assert.True(BpfFs.Unpin(pins["multi"]));
        DetachSettle.Settle(CallTargets, () => entries.Value);
    }

    private static void Target(BpfObject obj)
    {
        obj.Global<ulong>("target_comm_low").Value = ProbeThread.CommLow;
        obj.Global<ulong>("target_comm_high").Value = ProbeThread.CommHigh;
    }

    private static void CallGetpgid() => ProbeThread.Run(() =>
    {
        for (var i = 0; i < Calls; i++)
            getpgid(0);
    });

    private static void CallTargets() => ProbeThread.Run(() =>
    {
        for (var i = 0; i < Calls; i++)
        {
            Assert.Equal(i + 1, UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_one")(i));
            Assert.Equal(i + 2, UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_two")(i));
            Assert.Equal(i + 3, UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_three")(i));
        }
    });
}
