using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// XDP attached to a live interface: the phase 3 exit criterion. The xdp-drop fixture
/// goes on loopback in generic mode, which every kernel and container has, and real
/// UDP traffic shows whether it is dropping and counting, then whether detaching
/// stops it. Each test runs once per mechanism: on 5.9+ <c>Auto</c> is a bpf_link and
/// the forced netlink run covers the fallback; on 5.4 both are netlink.
/// </summary>
/// <remarks>
/// Only UDP to one port is dropped. The test host talks to the runner over loopback
/// TCP, so a program that dropped more would take the test run down with it. All
/// tests that attach to loopback live in this class, so xunit runs them one at a
/// time instead of racing for the interface.
/// </remarks>
public class XdpAttachTests
{
    private const string Loopback = "lo";
    private const int Datagrams = 10;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Each test starts with nothing on loopback, whatever the one before it has just closed.</summary>
    public XdpAttachTests()
    {
        if (KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.Xdp) is null)
            LoopbackIsFree();
    }

    /// <summary>
    /// Waits until loopback has no XDP program. Closing a link's descriptor detaches the program only once the last copy of the descriptor is closed, and a
    /// process that another test is starting holds one until it runs its own program (<see cref="DetachSettle"/>): for that moment the interface is still
    /// taken, and an attach is refused with EBUSY. A netlink detach is done when it returns.
    /// </summary>
    private static void LoopbackIsFree() =>
        DetachSettle.Until(() => InterfaceAttachments.Query(Loopback).Xdp.Count == 0, "loopback still had an XDP program");

    [Fact]
    public void Non_xdp_program_is_refused()
    {
        // Checked before any syscall, so an empty handle does.
        var tracepoint = new BpfProgram(new BpfProgHandle(), BpfProgType.Tracepoint);

        var ex = Assert.Throws<ArgumentException>(() => tracepoint.AttachXdp(1));
        Assert.Contains("Tracepoint", ex.Message);
    }

    [LinuxFact]
    public void Unknown_interface_is_refused_by_name_and_by_index()
    {
        // Also checked before anything reaches the kernel.
        var xdp = new BpfProgram(new BpfProgHandle(), BpfProgType.Xdp);

        var byName = Assert.Throws<ArgumentException>(() => xdp.AttachXdp("nbpf-missing0"));
        Assert.Contains("nbpf-missing0", byName.Message);

        var byIndex = Assert.Throws<ArgumentException>(() => xdp.AttachXdp(int.MaxValue));
        Assert.Contains(int.MaxValue.ToString(), byIndex.Message);

        Assert.Throws<ArgumentOutOfRangeException>(() => xdp.AttachXdp(0));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(XdpAttachMechanism.Auto)]
    [InlineData(XdpAttachMechanism.Netlink)]
    public void Drops_udp_to_the_blocked_port_on_loopback_until_detached(XdpAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        var program = obj.Programs["xdp_bad_udp"];

        using var blocked = Receiver(XdpTestRunTests.BlockedPort);
        using var other = Receiver(XdpTestRunTests.OtherPort);
        using var sender = new UdpClient(AddressFamily.InterNetwork);
        byte[] payload = [0x6E, 0x42, 0x50, 0x46]; // "nBPF"

        using (var attachment = program.AttachXdp(Loopback, XdpAttachMode.Generic, mechanism))
        {
            Assert.Equal(Loopback, attachment.InterfaceName);
            Assert.NotEqual(XdpAttachMechanism.Auto, attachment.Mechanism);
            if (mechanism == XdpAttachMechanism.Netlink)
                Assert.Equal(XdpAttachMechanism.Netlink, attachment.Mechanism);
            Assert.Equal(attachment.Mechanism == XdpAttachMechanism.Link, attachment.DetachesOnProcessExit);

            for (int i = 0; i < Datagrams; i++)
                Send(sender, payload, XdpTestRunTests.BlockedPort);

            // Loopback delivers from a softirq, so the counter may trail the sends.
            Assert.True(WaitFor(() => XdpTestRunTests.Drops(obj) >= Datagrams),
                $"Expected {Datagrams} drops, counted {XdpTestRunTests.Drops(obj)}.");
            Assert.Equal((ulong)Datagrams, XdpTestRunTests.Drops(obj));
            Assert.Equal(0, blocked.Available);

            // Everything else still flows while it is attached.
            Send(sender, payload, XdpTestRunTests.OtherPort);
            Assert.Equal(payload, Receive(other));
        }

        // Detached: the same traffic gets through, and nothing more is counted. Closing a link is not synchronous in the kernel (see
        // XdpNativeTests, and DetachSettle), so wait until datagrams stop being dropped before checking that one arrives.
        DetachSettle.Settle(() => Send(sender, payload, XdpTestRunTests.BlockedPort), () => XdpTestRunTests.Drops(obj));
        Assert.Equal(payload, Receive(blocked));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_typed_xdp_program_attaches_to_loopback_and_detaches()
    {
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        var program = new XdpProgram(obj.Programs["xdp_bad_udp"]);

        using (var attachment = program.Attach(Loopback, XdpAttachMode.Generic))
            Assert.Equal(Loopback, attachment.InterfaceName);

        // Detached: the interface takes another.
        LoopbackIsFree();
        using var again = program.Attach(Loopback, XdpAttachMode.Generic);
        Assert.Equal(Loopback, again.InterfaceName);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(XdpAttachMechanism.Auto)]
    [InlineData(XdpAttachMechanism.Netlink)]
    public void Second_attach_to_the_same_interface_is_refused_until_the_first_detaches(
        XdpAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        var program = obj.Programs["xdp_bad_udp"];

        using (program.AttachXdp(Loopback, XdpAttachMode.Generic, mechanism))
        {
            var ex = Assert.Throws<BpfException>(
                () => program.AttachXdp(Loopback, XdpAttachMode.Generic, mechanism));
            Assert.Equal(16, ex.Errno); // EBUSY
            Assert.Contains("already attached", ex.Message);
        }

        // Detaching really freed the interface.
        LoopbackIsFree();
        using var again = program.AttachXdp(Loopback, XdpAttachMode.Generic, mechanism);
        Assert.Equal(Loopback, again.InterfaceName);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Auto_uses_a_link_exactly_when_the_kernel_has_xdp_links()
    {
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        var program = obj.Programs["xdp_bad_udp"];

        // Forcing a link either works (5.9+) or says what it needs, never a bare errno.
        bool hasLinks;
        try
        {
            using var link = program.AttachXdp(Loopback, XdpAttachMode.Generic, XdpAttachMechanism.Link);
            Assert.Equal(XdpAttachMechanism.Link, link.Mechanism);
            Assert.True(link.DetachesOnProcessExit);
            hasLinks = true;
        }
        catch (BpfFeatureUnsupportedException e)
        {
            Assert.Equal("5.9", e.MinimumKernel);
            hasLinks = false;
        }

        LoopbackIsFree();
        using var auto = program.AttachXdp(Loopback, XdpAttachMode.Generic);
        Assert.Equal(hasLinks ? XdpAttachMechanism.Link : XdpAttachMechanism.Netlink, auto.Mechanism);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(XdpAttachMode.Generic, XdpAttachMechanism.Netlink)]
    [InlineData(XdpAttachMode.Default, XdpAttachMechanism.Netlink)]
    [InlineData(XdpAttachMode.Generic, XdpAttachMechanism.Auto)] // a link on 5.9+
    public void Disposing_a_netlink_attachment_leaves_a_replacement_program_attached(
        XdpAttachMode mode, XdpAttachMechanism replacement)
    {
        using var ours = BpfObject.Load(XdpTestRunTests.XdpObject);
        using var theirs = BpfObject.Load(XdpTestRunTests.XdpObject);
        int loopback = NetworkInterfaces.IndexOf(Loopback);
        var other = theirs.Programs["xdp_bad_udp"];

        var attachment = ours.Programs["xdp_bad_udp"].AttachXdp(Loopback, mode, XdpAttachMechanism.Netlink);
        // Someone else detaches it and attaches their own.
        Assert.Equal(0, RtNetlink.SetXdp(loopback, RtNetlink.DetachFd, (uint)XdpAttachMode.Generic).Errno);
        using var newer = other.AttachXdp(Loopback, XdpAttachMode.Generic, replacement);

        attachment.Dispose();

        Assert.Equal(BpfSyscall.GetProgramId(other.Handle), RtNetlink.GetXdpProgramIds(loopback)!.Value.Generic);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(XdpAttachMode.Generic)]
    [InlineData(XdpAttachMode.Default)]
    public void Netlink_attachment_detaches_after_its_program_was_disposed(XdpAttachMode mode)
    {
        int loopback = NetworkInterfaces.IndexOf(Loopback);
        XdpAttachment attachment;
        using (var obj = BpfObject.Load(XdpTestRunTests.XdpObject))
            attachment = obj.Programs["xdp_bad_udp"].AttachXdp(Loopback, mode, XdpAttachMechanism.Netlink);
        Assert.NotEqual(0u, RtNetlink.GetXdpProgramIds(loopback)!.Value.Generic);

        attachment.Dispose();

        Assert.Equal(default(RtNetlink.XdpProgramIds), RtNetlink.GetXdpProgramIds(loopback));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_netlink_detach_the_kernel_refuses_can_be_retried()
    {
        int loopback = NetworkInterfaces.IndexOf(Loopback);
        var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        using var attachment = obj.Programs["xdp_bad_udp"]
            .AttachXdp(Loopback, XdpAttachMode.Generic, XdpAttachMechanism.Netlink);
        obj.Dispose(); // the attachment's own reference is what the retry detaches with

        var ex = Assert.Throws<BpfException>(() => NetAdmin.Without(attachment.Dispose));
        Assert.Equal(1, ex.Errno); // EPERM
        Assert.NotEqual(0u, RtNetlink.GetXdpProgramIds(loopback)!.Value.Generic);

        attachment.Dispose();
        Assert.Equal(default(RtNetlink.XdpProgramIds), RtNetlink.GetXdpProgramIds(loopback));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Disposing_a_netlink_attachment_that_was_already_detached_is_not_an_error()
    {
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        var attachment = obj.Programs["xdp_bad_udp"]
            .AttachXdp(Loopback, XdpAttachMode.Generic, XdpAttachMechanism.Netlink);
        int loopback = NetworkInterfaces.IndexOf(Loopback);
        Assert.Equal(0, RtNetlink.SetXdp(loopback, RtNetlink.DetachFd, (uint)XdpAttachMode.Generic).Errno);

        attachment.Dispose();
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void A_pinned_xdp_link_stays_attached_until_it_is_detached()
    {
        using var pins = new PinDirectory();
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        var program = obj.Programs["xdp_bad_udp"];
        using var blocked = Receiver(XdpTestRunTests.BlockedPort);
        using var sender = new UdpClient(AddressFamily.InterNetwork);
        byte[] payload = [0x6E, 0x42, 0x50, 0x46];

        using (var attachment = program.AttachXdp(Loopback, XdpAttachMode.Generic))
        {
            if (attachment.Mechanism == XdpAttachMechanism.Netlink)
            {
                var refused = Assert.Throws<InvalidOperationException>(() => attachment.Pin(pins["xdp"]));
                Assert.Contains("netlink", refused.Message);
                return;
            }

            attachment.Pin(pins["xdp"]);
            Assert.Equal(pins["xdp"], attachment.PinnedPath);
            Assert.False(attachment.DetachesOnProcessExit);
            Assert.Throws<InvalidOperationException>(() => attachment.Pin(pins["again"]));
        }

        // Disposed, and still attached.
        for (int i = 0; i < Datagrams; i++)
            Send(sender, payload, XdpTestRunTests.BlockedPort);
        Assert.True(WaitFor(() => XdpTestRunTests.Drops(obj) >= Datagrams));
        var busy = Assert.Throws<BpfException>(() => program.AttachXdp(Loopback, XdpAttachMode.Generic));
        Assert.Equal(16, busy.Errno); // EBUSY

        using (var link = BpfLink.Open(pins["xdp"]))
        {
            Assert.Equal(BpfLinkType.Xdp, link.Type);
            Assert.NotEqual(0u, link.ProgramId);
            link.Detach();
        }

        // Detached, though still pinned: the interface takes another.
        using var again = program.AttachXdp(Loopback, XdpAttachMode.Generic);
        Assert.True(BpfFs.Unpin(pins["xdp"]));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(XdpAttachMechanism.Auto)]
    [InlineData(XdpAttachMechanism.Netlink)]
    public void The_program_on_the_interface_is_replaced_while_it_stays_attached(XdpAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        using var pass = BpfProgram.Load(BpfProgType.Xdp, [Insns.Asm.MovImm(Insns.Reg.R0, 2), Insns.Asm.Exit()]);
        using var blocked = Receiver(XdpTestRunTests.BlockedPort);
        using var sender = new UdpClient(AddressFamily.InterNetwork);
        byte[] payload = [0x6E, 0x42, 0x50, 0x46];

        using var attachment = pass.AttachXdp(Loopback, XdpAttachMode.Generic, mechanism);
        Send(sender, payload, XdpTestRunTests.BlockedPort);
        Assert.Equal(payload, Receive(blocked));

        attachment.Update(obj.Programs["xdp_bad_udp"]);
        Send(sender, payload, XdpTestRunTests.BlockedPort);
        Assert.True(WaitFor(() => XdpTestRunTests.Drops(obj) == 1));

        // Twice, so that a netlink attachment names the program it put there last.
        attachment.Update(pass);
        Send(sender, payload, XdpTestRunTests.BlockedPort);
        Assert.Equal(payload, Receive(blocked));
        Assert.Equal(1ul, XdpTestRunTests.Drops(obj));
        Assert.Throws<ArgumentException>(() => attachment.Update(new BpfProgram(new BpfProgHandle(), BpfProgType.Tracepoint)));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_netlink_attachment_does_not_replace_a_program_it_did_not_put_there()
    {
        using var mine = BpfProgram.Load(BpfProgType.Xdp, [Insns.Asm.MovImm(Insns.Reg.R0, 2), Insns.Asm.Exit()]);
        using var theirs = BpfProgram.Load(BpfProgType.Xdp, [Insns.Asm.MovImm(Insns.Reg.R0, 2), Insns.Asm.Exit()]);
        var attachment = mine.AttachXdp(Loopback, XdpAttachMode.Generic, XdpAttachMechanism.Netlink);
        attachment.Dispose();
        Assert.Throws<ObjectDisposedException>(() => attachment.Update(theirs));

        using var first = mine.AttachXdp(Loopback, XdpAttachMode.Generic, XdpAttachMechanism.Netlink);
        // Someone else takes it off and puts another on.
        Assert.Equal(0, RtNetlink.SetXdp(first.InterfaceIndex, RtNetlink.DetachFd, (uint)XdpAttachMode.Generic).Errno);
        using var other = theirs.AttachXdp(Loopback, XdpAttachMode.Generic, XdpAttachMechanism.Netlink);

        var replaced = Record.Exception(() => first.Update(mine));
        // Linux 5.7 can check what it replaces; before, the request replaces whatever is there.
        if (replaced is not null)
            Assert.Contains("no longer has the program", Assert.IsType<BpfException>(replaced).Message);
    }

    private static UdpClient Receiver(ushort port)
    {
        var client = FixedPort.UdpReceiver(new IPEndPoint(IPAddress.Loopback, port));
        client.Client.ReceiveTimeout = (int)Timeout.TotalMilliseconds;
        return client;
    }

    private static void Send(UdpClient sender, byte[] payload, ushort port)
        => sender.Send(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, port));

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
}
