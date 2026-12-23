using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// tc programs attached to loopback's tc hooks. The tc-drop fixture drops UDP to one port
/// and counts the drops; another port is the control. Each test runs once per mechanism:
/// on 6.6+ <c>Auto</c> is a TCX link and the forced netlink run covers the clsact +
/// cls_bpf fallback; before 6.6 both are netlink. A netlink run leaves a clsact qdisc on
/// lo (only nBPF's filter is deleted), which later runs reuse.
/// </summary>
/// <remarks>
/// Adding that clsact qdisc briefly takes lo down for every test, not just these: the
/// kernel's qdisc_graft() deactivates the device, swapping its transmit queue for
/// noop_qdisc, which drops every packet, until an RCU grace period has passed. A
/// datagram another test sends over loopback in that window is silently lost. So these
/// tests run in a collection with parallelization disabled, which xunit runs on its
/// own, after the parallel collections finish.
/// </remarks>
[Collection(Collection)]
public class TcAttachTests
{
    /// <summary>The xunit collection that runs these tests with nothing else alongside.</summary>
    internal const string Collection = "Grafts a qdisc onto loopback";

    private const string Loopback = "lo";

    // Mirrors PORT_TO_BLOCK in tc-drop.bpf.c; neither port is used by the other attach tests.
    private const ushort BlockedPort = 13134;
    private const ushort OtherPort = 13135;
    private const int Datagrams = 5;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly byte[] Payload = [0x6E, 0x42, 0x50, 0x46]; // "nBPF"

    private static readonly byte[] DropObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "tc-drop.bpf.o"));

    [Theory]
    [InlineData("tc/ingress", TcAttachType.Ingress)]
    [InlineData("tcx/ingress", TcAttachType.Ingress)]
    [InlineData("tc/egress", TcAttachType.Egress)]
    [InlineData("tcx/egress", TcAttachType.Egress)]
    public void Section_name_gives_the_direction(string section, TcAttachType expected)
    {
        Assert.Equal(expected, TcAttachment.ParseSection(section));
    }

    [Theory]
    [InlineData("tc")]          // a tc program, but no direction
    [InlineData("classifier")]  // likewise, the old spelling
    [InlineData("tc/forward")]
    [InlineData("xdp")]
    public void Section_name_without_a_direction_is_refused(string section)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TcAttachment.ParseSection(section));
        Assert.Contains(section, ex.Message);
    }

    [Fact]
    public void Non_tc_program_is_refused()
    {
        // Checked before the interface or any syscall, so an empty handle does.
        var xdp = new BpfProgram(new BpfProgHandle(), BpfProgType.Xdp);

        var ex = Assert.Throws<ArgumentException>(() => xdp.AttachTc(1, TcAttachType.Ingress));
        Assert.Contains("Xdp", ex.Message);
    }

    [Fact]
    public void Plain_tc_section_needs_the_direction_spelled_out()
    {
        // Refused before the interface is even looked up.
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.SchedCls, "tc");

        Assert.Throws<InvalidOperationException>(() => program.AttachTc("lo"));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.SchedCls)]
    [InlineData(TcAttachMechanism.Auto)]
    [InlineData(TcAttachMechanism.Netlink)]
    public void Egress_drops_udp_to_the_blocked_port_until_detached(TcAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(DropObject);
        using var blocked = Receiver(BlockedPort);
        using var other = Receiver(OtherPort);
        using var sender = new UdpClient(AddressFamily.InterNetwork);

        // From the section name: SEC("tc/egress").
        using (var attachment = obj.Programs["drop_egress"].AttachTc(Loopback, mechanism))
        {
            Assert.Equal(TcAttachType.Egress, attachment.AttachType);
            Assert.Equal(Loopback, attachment.InterfaceName);
            Assert.NotEqual(TcAttachMechanism.Auto, attachment.Mechanism);
            if (mechanism == TcAttachMechanism.Netlink)
                Assert.Equal(TcAttachMechanism.Netlink, attachment.Mechanism);
            Assert.Equal(attachment.Mechanism == TcAttachMechanism.Tcx, attachment.DetachesOnProcessExit);

            // tc egress runs inside the send, so the count is there when it returns.
            for (int i = 0; i < Datagrams; i++)
                TrySend(sender, BlockedPort);
            Assert.Equal((ulong)Datagrams, Hits(obj, 0));

            // Other ports still flow; sent last, so once it's here any dropped one would be.
            Send(sender, OtherPort);
            Assert.Equal(Payload, Receive(other));
            Assert.Equal(0, blocked.Available);
        }

        Send(sender, BlockedPort);
        Assert.Equal(Payload, Receive(blocked));
        Assert.Equal((ulong)Datagrams, Hits(obj, 0));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.SchedCls)]
    [InlineData(TcAttachMechanism.Auto)]
    [InlineData(TcAttachMechanism.Netlink)]
    public void Ingress_drops_udp_to_the_blocked_port_until_detached(TcAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(DropObject);
        using var blocked = Receiver(BlockedPort);
        using var sender = new UdpClient(AddressFamily.InterNetwork);

        // By direction, through the explicit overload.
        using (obj.Programs["drop_ingress"].AttachTc(Loopback, TcAttachType.Ingress, mechanism))
        {
            for (int i = 0; i < Datagrams; i++)
                Send(sender, BlockedPort);

            // Ingress runs when loopback delivers, in a softirq, so it may trail the sends.
            Assert.True(WaitFor(() => Hits(obj, 1) >= Datagrams),
                $"Expected {Datagrams} ingress drops, counted {Hits(obj, 1)}.");
            Assert.Equal((ulong)Datagrams, Hits(obj, 1));
            Assert.Equal(0, blocked.Available);
        }

        Send(sender, BlockedPort);
        Assert.Equal(Payload, Receive(blocked));
        Assert.Equal((ulong)Datagrams, Hits(obj, 1));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void A_netlink_delete_the_kernel_refuses_can_be_retried()
    {
        using var obj = BpfObject.Load(DropObject);
        using var blocked = Receiver(BlockedPort);
        using var sender = new UdpClient(AddressFamily.InterNetwork);
        using var attachment = obj.Programs["drop_egress"].AttachTc(Loopback, TcAttachMechanism.Netlink);

        var ex = Assert.Throws<BpfException>(() => NetAdmin.Without(attachment.Dispose));
        Assert.Equal(1, ex.Errno); // EPERM
        TrySend(sender, BlockedPort);
        Assert.Equal(1UL, Hits(obj, 0));

        attachment.Dispose();
        Send(sender, BlockedPort);
        Assert.Equal(Payload, Receive(blocked));
        Assert.Equal(1UL, Hits(obj, 0));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void Auto_uses_tcx_exactly_when_the_kernel_has_it()
    {
        using var obj = BpfObject.Load(DropObject);
        var program = obj.Programs["drop_egress"];

        bool hasTcx;
        try
        {
            using var tcx = program.AttachTc(Loopback, TcAttachMechanism.Tcx);
            Assert.Equal(TcAttachMechanism.Tcx, tcx.Mechanism);
            Assert.True(tcx.DetachesOnProcessExit);
            hasTcx = true;
        }
        catch (BpfFeatureUnsupportedException e)
        {
            Assert.Equal("6.6", e.MinimumKernel);
            hasTcx = false;
        }

        using var auto = program.AttachTc(Loopback);
        Assert.Equal(hasTcx ? TcAttachMechanism.Tcx : TcAttachMechanism.Netlink, auto.Mechanism);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, Pinning = true)]
    public void A_pinned_tcx_link_stays_attached_until_it_is_detached()
    {
        using var pins = new PinDirectory();
        using var obj = BpfObject.Load(DropObject);
        using var sender = new UdpClient(AddressFamily.InterNetwork);

        using (var attachment = obj.Programs["drop_egress"].AttachTc(Loopback))
        {
            if (attachment.Mechanism == TcAttachMechanism.Netlink)
            {
                var refused = Assert.Throws<InvalidOperationException>(() => attachment.Pin(pins["egress"]));
                Assert.Contains("netlink", refused.Message);
                return;
            }

            attachment.Pin(pins["egress"]);
        }

        for (int i = 0; i < Datagrams; i++)
            TrySend(sender, BlockedPort);
        Assert.Equal((ulong)Datagrams, Hits(obj, 0));

        using var link = BpfLink.Open(pins["egress"]);
        Assert.Equal(BpfLinkType.Tcx, link.Type);
        link.Detach();
        DetachSettle.Settle(() => TrySend(sender, BlockedPort), () => Hits(obj, 0));
    }

    private static UdpClient Receiver(ushort port)
    {
        var client = FixedPort.UdpReceiver(new IPEndPoint(IPAddress.Loopback, port));
        client.Client.ReceiveTimeout = (int)Timeout.TotalMilliseconds;
        return client;
    }

    [KernelFeatureTheory(ProgType = BpfProgType.SchedCls)]
    [InlineData(TcAttachMechanism.Auto)]
    [InlineData(TcAttachMechanism.Netlink)]
    public void The_program_of_an_attachment_is_replaced_while_it_stays_attached(TcAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(DropObject);
        using var pass = BpfProgram.Load(BpfProgType.SchedCls, [Insns.Asm.MovImm(Insns.Reg.R0, 0), Insns.Asm.Exit()]);
        using var blocked = Receiver(BlockedPort);
        using var sender = new UdpClient(AddressFamily.InterNetwork);

        using var attachment = pass.AttachTc(Loopback, TcAttachType.Egress, mechanism);
        Send(sender, BlockedPort);
        Assert.Equal(Payload, Receive(blocked));

        attachment.Update(obj.Programs["drop_egress"]);
        TrySend(sender, BlockedPort);
        Assert.Equal(1ul, Hits(obj, 0));

        attachment.Update(pass);
        Send(sender, BlockedPort);
        Assert.Equal(Payload, Receive(blocked));
        Assert.Equal(1ul, Hits(obj, 0));
    }

    private static void Send(UdpClient sender, ushort port)
        => sender.Send(Payload, Payload.Length, new IPEndPoint(IPAddress.Loopback, port));

    private static void TrySend(UdpClient sender, ushort port)
    {
        try
        {
            Send(sender, port);
        }
        catch (SocketException)
        {
            // A tc egress drop may or may not be reported to the sender; either way it's gone.
        }
    }

    private static byte[] Receive(UdpClient receiver)
    {
        var from = new IPEndPoint(IPAddress.Any, 0);
        return receiver.Receive(ref from);
    }

    private static bool WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) return false;
            Thread.Sleep(10);
        }
        return true;
    }

    private static ulong Hits(BpfObject obj, uint slot) => obj.Maps["hits"].AsTyped<uint, ulong>()[slot];
}

[CollectionDefinition(TcAttachTests.Collection, DisableParallelization = true)]
public sealed class TcAttachCollection;
