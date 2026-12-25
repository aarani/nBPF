using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Programs on netkit pairs: a frame sent from the end a program is on is dropped or passed as the program says, and the other direction is not its
/// business. And the order programs have among each other, on netkit and on TCX, which the kernel runs the same way.
/// </summary>
[Collection(TestCgroup.Collection)]
public class NetkitAttachTests
{
    // NETKIT_PASS and NETKIT_DROP, which are TCX_PASS and TCX_DROP too.
    private const int Pass = 0, Drop = 2;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static BpfProgram Verdict(int verdict) => BpfProgram.Load(BpfProgType.SchedCls, [Asm.MovImm(Reg.R0, verdict), Asm.Exit()]);

    private static uint Id(BpfProgram program) => program.GetInfo().Id;

    /// <summary>A broadcast frame of an EtherType for local experiments, told apart by <paramref name="mark"/>.</summary>
    private static byte[] Frame(byte mark)
    {
        var frame = new byte[64];
        frame.AsSpan(0, 6).Fill(0xFF);
        frame[6] = 0x02;
        frame[12] = 0x88;
        frame[13] = 0xB5;
        frame.AsSpan(14).Fill(mark);
        return frame;
    }

    /// <summary>Whether a frame sent from one end reaches the other.</summary>
    private static bool Crosses(int from, int to, byte mark)
    {
        using var receiver = new TestPacketSocket(to);
        using var sender = new TestPacketSocket(from);
        var frame = Frame(mark);
        sender.SendThatMayBeDropped(frame);
        return receiver.WaitFor(frame, TimeSpan.FromMilliseconds(300));
    }

    private static void AwaitCrossing(int from, int to) =>
        DetachSettle.Until(() => Crosses(from, to, 0x7E), "frames are still dropped");

    [Theory]
    [InlineData("netkit/primary", NetkitAttachType.Primary)]
    [InlineData("netkit/peer", NetkitAttachType.Peer)]
    public void Section_name_gives_the_end(string section, NetkitAttachType expected) =>
        Assert.Equal(expected, NetkitAttachment.ParseSection(section));

    [Fact]
    public void Section_name_without_an_end_is_refused()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => NetkitAttachment.ParseSection("tc/ingress"));
        Assert.Contains("tc/ingress", refused.Message);
    }

    [Fact]
    public void Only_a_tc_program_attaches_to_netkit()
    {
        var xdp = new BpfProgram(new BpfProgHandle(), BpfProgType.Xdp);
        Assert.Contains("Xdp", Assert.Throws<ArgumentException>(() => xdp.AttachNetkit(1, NetkitAttachType.Primary)).Message);
    }

    [NetkitFact]
    public void A_program_on_the_primary_end_drops_what_it_sends_until_it_is_detached() => DropsOnOneEnd(NetkitAttachType.Primary);

    [NetkitFact]
    public void A_program_on_the_peer_end_drops_what_it_sends_until_it_is_detached() => DropsOnOneEnd(NetkitAttachType.Peer);

    private static void DropsOnOneEnd(NetkitAttachType end)
    {
        using var pair = TestNetkitPair.Create();
        var (from, to) = end == NetkitAttachType.Primary ? (pair.Index, pair.PeerIndex) : (pair.PeerIndex, pair.Index);
        using var drop = Verdict(Drop);
        using var pass = Verdict(Pass);
        Assert.True(Crosses(from, to, 1));

        using (var attachment = drop.AttachNetkit(pair.Name, end))
        {
            Assert.Equal((pair.Index, pair.Name, end), (attachment.InterfaceIndex, attachment.InterfaceName, attachment.AttachType));
            Assert.True(attachment.DetachesOnProcessExit);
            Assert.False(Crosses(from, to, 2));
            Assert.True(Crosses(to, from, 3), "the other direction is not the program's");

            var asked = InterfaceAttachments.Query(pair.Index);
            Assert.True(asked.Any);
            Assert.True(asked.Netkit!.IsPrimary);
            var (mine, other) = end == NetkitAttachType.Primary ? (asked.Netkit.Primary!, asked.Netkit.Peer!) : (asked.Netkit.Peer!, asked.Netkit.Primary!);
            var listed = Assert.Single(mine.Programs);
            Assert.Equal(Id(drop), listed.ProgramId);
            Assert.Empty(other.Programs);

            var link = Assert.Single(BpfLink.List(), l => l.Id == listed.LinkId);
            Assert.Equal(
                (BpfLinkType.Netkit, (int?)pair.Index, (BpfAttachType?)(end == NetkitAttachType.Primary ? BpfAttachType.NetkitPrimary : BpfAttachType.NetkitPeer)),
                (link.Type, link.InterfaceIndex, link.AttachType));

            // The peer, in the same namespace, is asked about through its primary.
            var throughPeer = InterfaceAttachments.Query(pair.PeerIndex).Netkit!;
            Assert.False(throughPeer.IsPrimary);
            Assert.Equal(listed, Assert.Single((end == NetkitAttachType.Primary ? throughPeer.Primary! : throughPeer.Peer!).Programs));

            attachment.Update(pass);
            Assert.True(Crosses(from, to, 4));
            attachment.Update(drop);
            Assert.False(Crosses(from, to, 5));
        }

        AwaitCrossing(from, to);
        Assert.False(InterfaceAttachments.Query(pair.Index).Any);
    }

    [NetkitFact]
    public void A_pinned_netkit_link_stays_until_it_is_detached()
    {
        if (!BpfFs.IsOnBpfFs(BpfFs.DefaultPath))
            return;

        using var pins = new PinDirectory();
        using var pair = TestNetkitPair.Create();
        using var drop = Verdict(Drop);
        using (var attachment = drop.AttachNetkit(pair.Name, NetkitAttachType.Primary))
            attachment.Pin(pins["netkit"]);

        Assert.False(Crosses(pair.Index, pair.PeerIndex, 1));
        using var link = BpfLink.Open(pins["netkit"]);
        Assert.Equal(BpfLinkType.Netkit, link.Type);
        link.Detach();
        AwaitCrossing(pair.Index, pair.PeerIndex);
    }

    [NetkitFact]
    public void A_netkit_program_goes_where_the_order_puts_it()
    {
        using var pair = TestNetkitPair.Create();
        using var drop = Verdict(Drop);
        using var pass = Verdict(Pass);
        using var dropping = drop.AttachNetkit(pair.Name, NetkitAttachType.Primary);

        // After the one that drops, the one that passes does not run.
        using (pass.AttachNetkit(pair.Name, NetkitAttachType.Primary))
            Assert.False(Crosses(pair.Index, pair.PeerIndex, 1));

        using (pass.AttachNetkit(pair.Name, NetkitAttachType.Primary, BpfAttachOrder.First))
        {
            Assert.Equal([Id(pass), Id(drop)], Programs(pair.Index, NetkitAttachType.Primary));
            Assert.True(Crosses(pair.Index, pair.PeerIndex, 2));
        }

        Ordered(
            (program, order) => program.AttachNetkit(pair.Name, NetkitAttachType.Peer, order),
            () => BpfQuery.Netkit(pair.Index, NetkitAttachType.Peer));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.6")]
    public void A_tcx_program_goes_where_the_order_puts_it()
    {
        using var veth = TestVethPair.Create();
        Ordered(
            (program, order) => program.AttachTc(veth.Name, TcAttachType.Egress, TcAttachMechanism.Auto, order),
            () => BpfQuery.Tcx(veth.Index, TcAttachType.Egress));

        using var program = Verdict(Pass);
        Assert.Throws<ArgumentException>(() => program.AttachTc(veth.Name, TcAttachType.Egress, TcAttachMechanism.Netlink, BpfAttachOrder.First));
    }

    private static uint[] Programs(int index, NetkitAttachType end) => [.. BpfQuery.Netkit(index, end).Programs.Select(p => p.ProgramId)];

    /// <summary>Every way of saying where a program goes, on a hook nothing else is on.</summary>
    private static void Ordered(Func<BpfProgram, BpfAttachOrder?, BpfAttachment> attach, Func<BpfProgramQueryResult> query)
    {
        var programs = Enumerable.Range(0, 7).Select(_ => Verdict(Pass)).ToArray();
        var attached = new List<BpfAttachment>();
        BpfAttachment Add(int i, BpfAttachOrder? order)
        {
            var attachment = attach(programs[i], order);
            attached.Add(attachment);
            return attachment;
        }

        uint[] Ids() => [.. query().Programs.Select(p => p.ProgramId)];
        uint[] Of(params int[] indexes) => [.. indexes.Select(i => Id(programs[i]))];
        uint LinkOf(int i) => query().Programs.Single(p => p.ProgramId == Id(programs[i])).LinkId;

        try
        {
            var first = Add(0, null);
            Add(1, BpfAttachOrder.Before(first));
            Assert.Equal(Of(1, 0), Ids());
            Add(2, BpfAttachOrder.After(programs[1]));
            Assert.Equal(Of(1, 2, 0), Ids());
            Add(3, BpfAttachOrder.First);
            Add(4, BpfAttachOrder.BeforeProgramId(Id(programs[0])));
            Add(5, BpfAttachOrder.AfterLinkId(LinkOf(1)));
            Assert.Equal(Of(3, 1, 5, 2, 4, 0), Ids());

            var revision = query().Revision;
            var stale = Assert.Throws<BpfException>(() => Add(6, BpfAttachOrder.Last with { ExpectedRevision = revision - 1 }));
            Assert.Contains("revision", stale.Message);
            Add(6, BpfAttachOrder.Last with { ExpectedRevision = revision });
            Assert.Equal(Of(3, 1, 5, 2, 4, 0, 6), Ids());
        }
        finally
        {
            foreach (var attachment in attached)
                attachment.Dispose();
            foreach (var program in programs)
                program.Dispose();
        }
    }

    [NetkitFact]
    public void Attaching_to_what_is_no_netkit_primary_is_refused()
    {
        using var pair = TestNetkitPair.Create();
        using var veth = TestVethPair.Create();
        using var program = Verdict(Pass);

        var other = Assert.Throws<BpfException>(() => program.AttachNetkit(veth.Name, NetkitAttachType.Primary));
        Assert.Contains("is not a netkit device", other.Message);
        var peer = Assert.Throws<BpfException>(() => program.AttachNetkit(pair.PeerName, NetkitAttachType.Primary));
        Assert.Contains("is the peer", peer.Message);
        Assert.Contains("is the peer", Assert.Throws<BpfException>(() => BpfQuery.Netkit(pair.PeerIndex, NetkitAttachType.Peer)).Message);
    }

    // What a kernel before 6.7 says (one built without netkit says it too).
    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void A_kernel_without_netkit_says_which_has_it()
    {
        if (KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.Netkit))
            return;

        using var veth = TestVethPair.Create();
        using var program = Verdict(Pass);
        var missing = Assert.Throws<BpfFeatureUnsupportedException>(() => program.AttachNetkit(veth.Name, NetkitAttachType.Primary));
        Assert.Equal("6.7", missing.MinimumKernel);
    }
}
