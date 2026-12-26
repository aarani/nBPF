using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Programs on the functions of other programs, as clang writes them: freplace programs take the place of the global functions of an XDP and a tc program
/// (Fixtures/replace-target.bpf.c), and fentry and fexit programs count the runs of one (Fixtures/on-program.bpf.c). What runs is seen through test runs of the
/// target, which are its own and nothing else's. Every test loads its own target.
/// </summary>
public class ProgramOnProgramTests
{
    private const int XdpDrop = 1, XdpPass = 2, TcOk = 0, TcShot = 2, Runs = 3;

    private static readonly byte[] Target = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "replace-target.bpf.o"));
    private static readonly byte[] OnProgram = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "on-program.bpf.o"));

    private static readonly byte[] Packet = new byte[64];

    /// <summary>The programs of on-program.bpf.c, each on its function of <paramref name="target"/>'s programs, named by its section and, once, here.</summary>
    private static BpfLoadOptions On(BpfObject target) => new()
    {
        AttachTargets = new Dictionary<string, BpfProgramTarget>
        {
            ["replace_packet"] = new(target.Programs["filter_entry"]),
            ["replace_skb"] = new(target.Programs["classify_entry"]),
            ["count_entry"] = new(target.Programs["filter_entry"], "packet_verdict"),
            ["count_exit"] = new(target.Programs["filter_entry"]),
        },
    };

    [KernelFeatureFact(ProgType = BpfProgType.Ext)]
    public void An_freplace_program_takes_the_place_of_a_global_function_until_detached()
    {
        using var target = BpfObject.Load(Target);
        var filter = target.Programs["filter_entry"];
        var classify = target.Programs["classify_entry"];
        using var obj = BpfObject.Load(OnProgram, On(target));
        var replaced = obj.Global<ulong>("replaced");
        var packet = new FreplaceProgram(obj.Programs["replace_packet"]);

        Assert.Equal((uint)XdpPass, filter.TestRun(Packet));
        Assert.Equal((uint)TcOk, classify.TestRun(Packet));
        using (var attachment = packet.Attach())
        using (var skb = new FreplaceProgram(obj.Programs["replace_skb"]).Attach())
        {
            Assert.Equal(("packet_verdict", "skb_verdict"), (attachment.Function, skb.Function));
            Assert.Equal((uint)XdpDrop, filter.TestRun(Packet));
            Assert.Equal((uint)TcShot, classify.TestRun(Packet));
            Assert.Equal(2ul, replaced.Value);
            Assert.Throws<InvalidOperationException>(() => attachment.Update(obj.Programs["replace_packet"]));
        }

        DetachSettle.Until(() => filter.TestRun(Packet) == XdpPass, "the XDP function was still replaced");
        DetachSettle.Until(() => classify.TestRun(Packet) == TcOk, "the tc function was still replaced");

        // Attached again, to what it was loaded for and, at the same time, to the same function of another program (both need the link of 5.10).
        if (Environment.OSVersion.Version < new Version(5, 10))
        {
            Assert.Equal("5.10", Assert.Throws<BpfFeatureUnsupportedException>(() => packet.Attach()).MinimumKernel);
            return;
        }

        using var other = BpfObject.Load(Target);
        var otherFilter = other.Programs["filter_entry"];
        using var again = packet.Attach();
        using (var elsewhere = packet.Attach(otherFilter, "packet_verdict"))
        {
            Assert.Equal((uint)XdpDrop, filter.TestRun(Packet));
            Assert.Equal((uint)XdpDrop, otherFilter.TestRun(Packet));
        }

        DetachSettle.Until(() => otherFilter.TestRun(Packet) == XdpPass, "the other program's function was still replaced");
        Assert.Equal((uint)XdpDrop, filter.TestRun(Packet));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Ext)] // 5.6, so that the object's freplace programs load too
    public void Fentry_and_fexit_programs_count_the_runs_of_a_programs_function_until_detached()
    {
        using var target = BpfObject.Load(Target);
        var filter = target.Programs["filter_entry"];
        using var obj = BpfObject.Load(OnProgram, On(target));
        var entries = obj.Global<ulong>("entries");
        var exits = obj.Global<ulong>("exits");
        var entry = obj.Programs["count_entry"];
        Assert.Equal(new TracingTarget(TracingAttachType.Fentry, "packet_verdict"), entry.TracingTarget);

        using (var onEntry = new TracingProgram(entry).Attach())
        using (var onExit = new TracingProgram(obj.Programs["count_exit"]).Attach())
        {
            Assert.Equal((TracingAttachType.Fexit, "packet_verdict"), (onExit.AttachType, onExit.Function));
            for (var i = 0; i < Runs; i++)
                Assert.Equal((uint)XdpPass, filter.TestRun(Packet));
            Assert.Equal(((ulong)Runs, (ulong)Runs), (entries.Value, exits.Value));
            Assert.Equal((ulong)XdpPass, obj.Global<ulong>("last_return").Value & uint.MaxValue);
        }

        DetachSettle.Settle(() => filter.TestRun(Packet), () => entries.Value);
        DetachSettle.Settle(() => filter.TestRun(Packet), () => exits.Value);

        // Before 5.10 the kernel attaches it again. From then on it does not, and nBPF says so itself: asked, some kernels crash.
        if (KernelReleaseGate.IsOlderThan("5.10"))
            return;
        AssertAttachesOnce(entry);

        // What the exception says to do.
        using var reloaded = BpfObject.Load(OnProgram, On(target));
        using var again = reloaded.Programs["count_entry"].AttachTracing();
        filter.TestRun(Packet);
        Assert.Equal(1ul, reloaded.Global<ulong>("entries").Value);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Ext, Pinning = true, MinKernel = "5.10")] // before 5.10 the kernel attaches it again
    public void A_program_on_a_programs_function_attaches_once_through_any_view_of_it()
    {
        using var pins = new PinDirectory();
        using var target = BpfObject.Load(Target);
        using var obj = BpfObject.Load(OnProgram, On(target));
        var entry = obj.Programs["count_entry"];
        entry.Pin(pins["entry"]);

        using var opened = BpfProgram.Open(pins["entry"], "fentry/packet_verdict");
        using (opened.AttachTracing())
            AssertAttachesOnce(entry);

        AssertAttachesOnce(opened);
        using var openedLater = BpfProgram.Open(pins["entry"], "fentry/packet_verdict");
        AssertAttachesOnce(openedLater);
    }

    [Fact]
    public void A_second_attach_of_a_program_on_a_programs_function_is_refused_before_the_kernel_is_asked()
    {
        var once = new OnProgramAttach(kernelAttachesAgain: () => false);
        using var program = new BpfProgram(
            new BpfProgHandle(), BpfProgType.Tracing, "fentry/packet_verdict", new TracingTarget(TracingAttachType.Fentry, "packet_verdict"))
        {
            OnProgram = once,
        };

        // An attach the kernel refused is none.
        Assert.Equal(-16, once.Attach("fentry/packet_verdict", () => -16));
        Assert.Equal(7, once.Attach("fentry/packet_verdict", () => 7));

        AssertAttachesOnce(program);
        Assert.Throws<BpfException>(() => once.Attach("fentry/packet_verdict", () => throw new InvalidOperationException("the kernel was asked")));
    }

    [Fact]
    public void A_kernel_that_attaches_such_a_program_again_is_asked_again()
    {
        var onProgram = new OnProgramAttach(kernelAttachesAgain: () => true);

        Assert.Equal(7, onProgram.Attach("fentry/packet_verdict", () => 7));
        Assert.Equal(8, onProgram.Attach("fentry/packet_verdict", () => 8));
    }

    [Theory]
    [InlineData(-22, true)] // EINVAL: it does not know BPF_PROG_BIND_MAP
    [InlineData(-9, false)] // EBADF: it does, and was given no program
    [InlineData(-1, false)] // EPERM: not known, so not risked
    public void A_kernel_is_taken_to_be_older_than_5_10_only_when_it_does_not_know_BIND_MAP(int result, bool older)
    {
        Assert.Equal(older, OnProgramAttach.PredatesBindMap(result));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Ext)]
    public void A_target_that_is_missing_or_wrong_is_refused_saying_which()
    {
        using var target = BpfObject.Load(Target);
        var filter = target.Programs["filter_entry"];

        Assert.Contains("AttachTargets", Assert.Throws<InvalidOperationException>(() => BpfObject.Load(OnProgram)).Message);

        var unknown = On(target).AttachTargets!.ToDictionary(t => t.Key, t => t.Value);
        unknown["replace_packet"] = new(filter, "nbpf_missing");
        Assert.Contains("nbpf_missing", Assert.Throws<InvalidOperationException>(
            () => BpfObject.Load(OnProgram, new BpfLoadOptions { AttachTargets = unknown })).Message);

        Assert.Contains("no_such_program", Assert.Throws<ArgumentException>(() => BpfObject.Load(
            Target, new BpfLoadOptions { AttachTargets = new Dictionary<string, BpfProgramTarget> { ["no_such_program"] = new(filter) } })).Message);

        // The kernel compares the two functions: an XDP program's context is not a tc program's.
        var crossed = On(target).AttachTargets!.ToDictionary(t => t.Key, t => t.Value);
        crossed["replace_skb"] = new(filter, "packet_verdict");
        Assert.Equal("replace_skb", Assert.Throws<BpfVerifierException>(
            () => BpfObject.Load(OnProgram, new BpfLoadOptions { AttachTargets = crossed })).ProgramName);
    }

    /// <summary>That nBPF refuses to attach <paramref name="program"/>, in its own words rather than the kernel's.</summary>
    private static void AssertAttachesOnce(BpfProgram program)
    {
        var refused = Assert.Throws<BpfException>(() => program.AttachTracing());
        Assert.Contains("Load it again", refused.Message);
        Assert.Equal(22, refused.Errno);
    }
}
