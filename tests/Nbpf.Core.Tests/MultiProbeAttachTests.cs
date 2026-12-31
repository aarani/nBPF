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
    private static readonly ProbeThread Probe = new();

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
    [InlineData("kprobe.session")]
    [InlineData("uprobe.session")]
    public void Section_names_without_a_target_are_refused(string section)
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe, section);

        var refused = section.StartsWith('k')
            ? Assert.Throws<InvalidOperationException>(() => program.AttachKprobeMulti())
            : Assert.Throws<InvalidOperationException>(() => program.AttachUprobeMulti());
        Assert.Contains(section, refused.Message);
        // A session program is told of its own section, which the message must not turn into a kprobe.multi one.
        Assert.Contains(section.StartsWith('k') ? "'kprobe.session/<pattern>'" : "'uprobe.session/<path>:<pattern>'", refused.Message);
    }

    [Theory]
    [InlineData(3)] // ESRCH
    [InlineData(1)] // EPERM
    [InlineData(95)] // EOPNOTSUPP
    [InlineData(22)] // EINVAL
    public void Errors_name_the_link_that_was_asked_for(int errno)
    {
        Assert.Contains("kprobe session", KprobeMultiAttachment.LinkError(errno, 2, session: true).Message);
        Assert.Contains("uprobe session", UprobeMultiAttachment.LinkError(errno, "/bin/true", 1, session: true).Message);
        Assert.DoesNotContain("session", KprobeMultiAttachment.LinkError(errno, 2, session: false).Message);
        Assert.DoesNotContain("session", UprobeMultiAttachment.LinkError(errno, "/bin/true", 1).Message);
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

    // What a kprobe_multi link is given for a pattern is addresses, found as libbpf finds them.

    [Fact]
    public void A_pattern_takes_its_addresses_from_tracefs_where_it_lists_them()
    {
        string[] lines =
        [
            "ffffffff81000100 vfs_write",
            "ffffffff81000000 vfs_read",
            "ffffffff81000200 do_sys_open",
            "ffffffff81000300 vfs_read",            // a second function of the name
            "ffffffffc0000000 vfs_thing [module]",
        ];

        var matched = ProbePatterns.FromAddressList("vfs_*", lines);

        Assert.Equal(["vfs_read", "vfs_thing", "vfs_write"], matched.Names);
        Assert.Equal([0xffffffff81000000ul, 0xffffffff81000100ul, 0xffffffff81000300ul, 0xffffffffc0000000ul], matched.Addresses);
        Assert.Throws<ArgumentException>(() => ProbePatterns.FromAddressList("nbpf_*", lines));
        Assert.Throws<InvalidDataException>(() => ProbePatterns.FromAddressList("vfs_*", ["vfs_read"]));
    }

    [Fact]
    public void Before_tracefs_lists_addresses_they_are_those_of_the_traceable_names_in_kallsyms()
    {
        string[] traceable = ["vfs_read", "vfs_write", "vfs_thing [module]", "vfs_lto", "do_sys_open"];
        string[] kallsyms =
        [
            "ffffffff81000000 T vfs_read",
            "ffffffff81000100 t vfs_write",
            "ffffffff81000150 T vfs_untraced",      // matches, but ftrace does not list it
            "ffffffff81000200 T do_sys_open",
            "ffffffff81000400 t vfs_lto.llvm.1234", // listed without the suffix
            "ffffffffc0000000 t vfs_thing\t[module]",
        ];

        var matched = ProbePatterns.FromKallsyms("vfs_*", traceable, kallsyms);

        Assert.Equal(["vfs_lto", "vfs_read", "vfs_thing", "vfs_write"], matched.Names);
        Assert.Equal([0xffffffff81000000ul, 0xffffffff81000100ul, 0xffffffff81000400ul, 0xffffffffc0000000ul], matched.Addresses);
        Assert.Throws<ArgumentException>(() => ProbePatterns.FromKallsyms("nbpf_*", traceable, kallsyms));
    }

    [Fact]
    public void Addresses_that_are_hidden_or_unchecked_leave_the_names()
    {
        // kptr_restrict: every address reads as zero.
        var hidden = ProbePatterns.FromKallsyms("vfs_*", ["vfs_read", "vfs_write"], ["0000000000000000 T vfs_read", "0000000000000000 T vfs_write"]);
        Assert.Equal(["vfs_read", "vfs_write"], hidden.Names);
        Assert.Null(hidden.Addresses);
        Assert.Null(ProbePatterns.FromAddressList("vfs_*", ["0000000000000000 vfs_read", "0000000000000000 vfs_write"]).Addresses);

        // No tracefs: the text symbols that match, which nothing says ftrace knows.
        var unlisted = ProbePatterns.FromKallsyms(
            "vfs_*", traceable: null, ["ffffffff81000000 T vfs_read", "ffffffff81000100 d vfs_data", "ffffffff81000200 t vfs_write"]);
        Assert.Equal(["vfs_read", "vfs_write"], unlisted.Names);
        Assert.Null(unlisted.Addresses);
    }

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

            ProbeRuns.Count(
                CallGetpgid,
                ProbeCount.AtLeast(obj.Programs["kernel_entry"], "entries", () => entries.Value, Calls),
                ProbeCount.AtLeast(obj.Programs["kernel_return"], "returns", () => returns.Value, Calls));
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
        ProbeRuns.Count(CallGetpgid, ProbeCount.AtLeast(program, "entries", () => entries.Value, Calls));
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

    [AttachFeatureFact(KprobeMulti = true)]
    public void A_pattern_is_attached_by_the_addresses_of_what_it_matches()
    {
        // The kernel's own test functions, bpf_fentry_test1 and on: several, all traceable.
        const string Pattern = "bpf_fentry_test?";
        var matched = ProbePatterns.KernelFunctions(Pattern);
        Assert.Contains("bpf_fentry_test1", matched.Names);
        Assert.True(matched.Names.Count >= 5, $"The pattern matched {matched.Names.Count} functions.");
        if (matched.Addresses is { } addresses)
            Assert.True(addresses.Count >= matched.Names.Count, $"{addresses.Count} addresses for {matched.Names.Count} names.");

        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        using var program = BpfProgram.LoadKprobeMulti(insns);

        using var entries = program.AttachKprobeMulti(Pattern);
        Assert.Equal(MultiProbeMechanism.Link, entries.Mechanism);
        Assert.Equal(matched.Names, entries.Functions);
        using var returns = program.AttachKretprobeMulti(Pattern);
        Assert.True(returns.IsReturnProbe);
    }

    [AttachFeatureFact(Cookies = true)]
    public void Each_function_has_its_cookie()
    {
        using var obj = BpfObject.Load(CookieObject);
        Target(obj);
        var cookies = obj.Global<ulong>("kernel_cookies");

        using var attachment = obj.Programs["kernel_cookie"].AttachKprobeMulti([Getpgid, Getsid], [1000, 7]);
        ProbeRuns.Count(
            () => Probe.Run(() =>
            {
                getpgid(0);
                getsid(0);
                getsid(0);
            }),
            ProbeCount.Exactly(obj.Programs["kernel_cookie"], "cookies added up", () => cookies.Value, 1014, mostPerRun: 1000));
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

            ProbeRuns.Count(
                CallTargets,
                ProbeCount.Exactly(obj.Programs["user_entry"], "entries", () => entries.Value, 3 * Calls),
                ProbeCount.Exactly(obj.Programs["user_return"], "returns", () => returns.Value, 3 * Calls));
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
        ProbeRuns.Count(CallTargets, ProbeCount.Exactly(program, "entries", () => entries.Value, Calls));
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
        ProbeRuns.Count(
            CallTargets,
            ProbeCount.Exactly(obj.Programs["user_cookie"], "cookies added up", () => cookies.Value, 1007 * Calls, mostPerRun: 1000));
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
        obj.Global<ulong>("target_comm_low").Value = Probe.CommLow;
        obj.Global<ulong>("target_comm_high").Value = Probe.CommHigh;
    }

    private static void CallGetpgid() => Probe.Run(() =>
    {
        for (var i = 0; i < Calls; i++)
            getpgid(0);
    });

    private static void CallTargets() => Probe.Run(() =>
    {
        for (var i = 0; i < Calls; i++)
        {
            Assert.Equal(i + 1, UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_one")(i));
            Assert.Equal(i + 2, UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_two")(i));
            Assert.Equal(i + 3, UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_three")(i));
        }
    });
}
