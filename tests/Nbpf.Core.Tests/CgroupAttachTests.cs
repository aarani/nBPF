using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// cgroup_skb programs attached to a live cgroup. The cgroup-drop fixture drops UDP to
/// one port and counts the drops. A socket created inside a throwaway test cgroup
/// (<see cref="TestCgroup"/>) is the one it should affect, and a socket created
/// anywhere else is the control. Each test runs once per mechanism: on 5.7+ <c>Auto</c>
/// is a bpf_link and the forced BPF_PROG_ATTACH run covers the fallback; on 5.4 both
/// are BPF_PROG_ATTACH.
/// </summary>
[Collection(TestCgroup.Collection)]
public class CgroupAttachTests
{
    // Mirrors PORT_TO_BLOCK in cgroup-drop.bpf.c, deliberately not xdp-drop's port.
    private const ushort BlockedPort = 13133;
    private const int Datagrams = 5;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly byte[] Payload = [0x6E, 0x42, 0x50, 0x46]; // "nBPF"

    private static readonly byte[] DropObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "cgroup-drop.bpf.o"));

    [Theory]
    [InlineData("cgroup_skb/ingress", CgroupAttachType.InetIngress)]
    [InlineData("cgroup_skb/egress", CgroupAttachType.InetEgress)]
    public void Section_name_gives_the_attach_type(string section, CgroupAttachType expected)
    {
        Assert.Equal(expected, CgroupAttachment.ParseSection(section));
    }

    [Theory]
    [InlineData("cgroup_skb")]
    [InlineData("cgroup_skb/forward")]
    [InlineData("xdp")]
    public void Section_name_that_is_not_a_cgroup_one_names_no_hook(string section)
    {
        Assert.Null(CgroupAttachment.ParseSection(section));
    }

    [Fact]
    public void Non_cgroup_skb_program_is_refused()
    {
        // Checked before the path or any syscall, so an empty handle does.
        var xdp = new BpfProgram(new BpfProgHandle(), BpfProgType.Xdp);

        var ex = Assert.Throws<ArgumentException>(
            () => xdp.AttachCgroup("/sys/fs/cgroup", CgroupAttachType.InetEgress));
        Assert.Contains("Xdp", ex.Message);
    }

    [Fact]
    public void Hand_assembled_program_needs_the_attach_type_spelled_out()
    {
        var handLoaded = new BpfProgram(new BpfProgHandle(), BpfProgType.CgroupSkb);

        Assert.Throws<InvalidOperationException>(() => handLoaded.AttachCgroup("/sys/fs/cgroup"));
    }

    [Fact]
    public void Program_whose_section_names_no_cgroup_hook_needs_the_attach_type_spelled_out()
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.CgroupSkb, "cgroup_skb");

        var ex = Assert.Throws<InvalidOperationException>(() => program.AttachCgroup("/sys/fs/cgroup"));
        Assert.Contains("'cgroup_skb'", ex.Message);
    }

    [Fact]
    public void Directory_that_is_not_a_cgroup_is_refused()
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.CgroupSkb);

        var ex = Assert.Throws<ArgumentException>(
            () => program.AttachCgroup(Path.GetTempPath(), CgroupAttachType.InetEgress));
        Assert.Contains("cgroup.procs", ex.Message);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Egress_drop_applies_only_to_sockets_created_in_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(DropObject);
        using var receiver = Receiver();
        using var inside = cgroup.Inside(() => new UdpClient(AddressFamily.InterNetwork));
        using var outside = new UdpClient(AddressFamily.InterNetwork);

        // From the section name: SEC("cgroup_skb/egress").
        using (var attachment = obj.Programs["drop_egress"].AttachCgroup(cgroup.Path, mechanism))
        {
            Assert.Equal(CgroupAttachType.InetEgress, attachment.AttachType);
            Assert.NotEqual(CgroupAttachMechanism.Auto, attachment.Mechanism);
            if (mechanism == CgroupAttachMechanism.ProgAttach)
                Assert.Equal(CgroupAttachMechanism.ProgAttach, attachment.Mechanism);
            Assert.Equal(attachment.Mechanism == CgroupAttachMechanism.Link, attachment.DetachesOnProcessExit);

            // The egress hook runs inside sendto, so the count is there when it returns.
            // A dropped datagram usually fails the send with EPERM; either way it's gone.
            for (int i = 0; i < Datagrams; i++)
                TrySend(inside);
            Assert.Equal((ulong)Datagrams, Hits(obj, 0));

            // A socket from outside the cgroup isn't filtered: its datagram arrives. It
            // was sent last, so once it's here, any of the dropped ones would be too.
            Send(outside);
            Assert.Equal(Payload, Receive(receiver));
            Assert.Equal(0, receiver.Available);
        }

        // Detached: the cgroup's socket gets through, and nothing more is counted.
        Send(inside);
        Assert.Equal(Payload, Receive(receiver));
        Assert.Equal((ulong)Datagrams, Hits(obj, 0));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Ingress_drop_applies_to_a_receiver_in_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(DropObject);
        using var receiver = cgroup.Inside(Receiver);
        using var sender = new UdpClient(AddressFamily.InterNetwork);

        // By attach type, through the explicit overload.
        using (obj.Programs["drop_ingress"].AttachCgroup(cgroup.Path, CgroupAttachType.InetIngress, mechanism))
        {
            for (int i = 0; i < Datagrams; i++)
                Send(sender);

            // Ingress runs when loopback delivers, in a softirq, so it may trail the sends.
            Assert.True(WaitFor(() => Hits(obj, 1) >= Datagrams),
                $"Expected {Datagrams} ingress drops, counted {Hits(obj, 1)}.");
            Assert.Equal((ulong)Datagrams, Hits(obj, 1));
            Assert.Equal(0, receiver.Available);
        }

        Send(sender);
        Assert.Equal(Payload, Receive(receiver));
        Assert.Equal((ulong)Datagrams, Hits(obj, 1));
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void Prog_attach_refuses_the_same_program_twice_on_one_cgroup()
    {
        // Links would allow it (two links, one program); BPF_PROG_ATTACH doesn't.
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(DropObject);
        var program = obj.Programs["drop_egress"];

        using (program.AttachCgroup(cgroup.Path, CgroupAttachMechanism.ProgAttach))
        {
            var ex = Assert.Throws<BpfException>(
                () => program.AttachCgroup(cgroup.Path, CgroupAttachMechanism.ProgAttach));
            Assert.Equal(22, ex.Errno); // EINVAL
            Assert.Contains("already attached", ex.Message);
        }

        // Detached: it can go back on.
        using var again = program.AttachCgroup(cgroup.Path, CgroupAttachMechanism.ProgAttach);
        Assert.Equal(cgroup.Path, again.CgroupPath);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void A_prog_detach_the_kernel_refuses_can_be_retried()
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(DropObject);
        var program = obj.Programs["drop_egress"];
        using var attachment = program.AttachCgroup(cgroup.Path, CgroupAttachMechanism.ProgAttach);

        // Point the attachment's cgroup fd at something that is no cgroup, then put it back.
        int fd = Directory.EnumerateFileSystemEntries("/proc/self/fd")
            .Where(entry => new FileInfo(entry).LinkTarget == cgroup.Path)
            .Select(entry => int.Parse(Path.GetFileName(entry)))
            .Single();
        using (var devNull = File.OpenHandle("/dev/null"))
        {
            int saved = dup(fd);
            Assert.True(saved >= 0);
            try
            {
                Assert.Equal(fd, dup2((int)devNull.DangerousGetHandle(), fd));
                var ex = Assert.Throws<BpfException>(attachment.Dispose);
                Assert.Equal(9, ex.Errno); // EBADF
            }
            finally
            {
                Assert.Equal(fd, dup2(saved, fd));
                close(saved);
            }
        }

        // Still attached: the kernel refuses the same program twice.
        Assert.Throws<BpfException>(
            () => program.AttachCgroup(cgroup.Path, CgroupAttachMechanism.ProgAttach));

        attachment.Dispose();
        using var again = program.AttachCgroup(cgroup.Path, CgroupAttachMechanism.ProgAttach);
    }

    [DllImport("libc")]
    private static extern int dup(int fd);

    [DllImport("libc")]
    private static extern int dup2(int oldFd, int newFd);

    [DllImport("libc")]
    private static extern int close(int fd);

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void Auto_uses_a_link_exactly_when_the_kernel_has_cgroup_links()
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(DropObject);
        var program = obj.Programs["drop_egress"];

        bool hasLinks;
        try
        {
            using var link = program.AttachCgroup(cgroup.Path, CgroupAttachMechanism.Link);
            Assert.Equal(CgroupAttachMechanism.Link, link.Mechanism);
            Assert.True(link.DetachesOnProcessExit);
            hasLinks = true;
        }
        catch (BpfFeatureUnsupportedException e)
        {
            Assert.Equal("5.7", e.MinimumKernel);
            hasLinks = false;
        }

        using var auto = program.AttachCgroup(cgroup.Path);
        Assert.Equal(hasLinks ? CgroupAttachMechanism.Link : CgroupAttachMechanism.ProgAttach, auto.Mechanism);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true, Pinning = true)]
    public void A_pinned_cgroup_link_stays_attached_until_it_is_unpinned()
    {
        using var pins = new PinDirectory();
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(DropObject);
        using var receiver = Receiver();
        using var inside = cgroup.Inside(() => new UdpClient(AddressFamily.InterNetwork));

        using (var attachment = obj.Programs["drop_egress"].AttachCgroup(cgroup.Path))
        {
            if (attachment.Mechanism == CgroupAttachMechanism.ProgAttach)
            {
                var refused = Assert.Throws<InvalidOperationException>(() => attachment.Pin(pins["egress"]));
                Assert.Contains("BPF_PROG_ATTACH", refused.Message);
                return;
            }

            attachment.Pin(pins["egress"]);
            Assert.False(attachment.DetachesOnProcessExit);

            // Unpin gives the pin up again, and the attachment is this process's alone until it is pinned once more.
            attachment.Unpin();
            Assert.Null(attachment.PinnedPath);
            Assert.True(attachment.DetachesOnProcessExit);
            Assert.False(File.Exists(pins["egress"]));
            Assert.Throws<InvalidOperationException>(attachment.Unpin);
            attachment.Pin(pins["egress"]);
            Assert.Equal(pins["egress"], attachment.PinnedPath);
        }

        // Disposed, and still attached.
        for (int i = 0; i < Datagrams; i++)
            TrySend(inside);
        Assert.Equal((ulong)Datagrams, Hits(obj, 0));

        using (var link = BpfLink.Open(pins["egress"]))
        {
            // Links say their type from 5.8 on.
            var saysType = KernelReleaseGate.Has("5.8", KernelAnswers.Lists("bpf_link_type", "BPF_LINK_TYPE_CGROUP"));
            Assert.Equal(saysType ? BpfLinkType.Cgroup : BpfLinkType.Unspecified, link.Type);
        }

        BpfFs.Unpin(pins["egress"]);
        DetachSettle.Settle(() => TrySend(inside), () => Hits(obj, 0));
    }

    private static UdpClient Receiver()
    {
        var client = FixedPort.UdpReceiver(new IPEndPoint(IPAddress.Loopback, BlockedPort));
        client.Client.ReceiveTimeout = (int)Timeout.TotalMilliseconds;
        return client;
    }

    private static void Send(UdpClient sender)
        => sender.Send(Payload, Payload.Length, new IPEndPoint(IPAddress.Loopback, BlockedPort));

    private static void TrySend(UdpClient sender)
    {
        try
        {
            Send(sender);
        }
        catch (SocketException)
        {
            // The kernel reports a cgroup egress drop to the sender (EPERM).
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
