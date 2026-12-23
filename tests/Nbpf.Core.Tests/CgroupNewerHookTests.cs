using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>A fact that needs cgroup v2 and a kernel with a cgroup hook, which a program that only allows loads for; skipped otherwise.</summary>
public sealed class CgroupHookFactAttribute : FactAttribute
{
    public CgroupAttachType Hook { get; set; }

    public override string? Skip
    {
        get => base.Skip ?? CgroupHookRequirement.SkipReason(Hook);
        set => base.Skip = value;
    }
}

internal static class CgroupHookRequirement
{
    internal static string? SkipReason(CgroupAttachType hook)
    {
        if (KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.Unspec, cgroup2: true) is { } reason)
            return reason;
        try
        {
            using var program = BpfProgram.LoadCgroup(hook, [Asm.MovImm(Reg.R0, 1), Asm.Exit()]);
            return null;
        }
        catch (BpfException e)
        {
            return $"The running kernel has no {hook} cgroup hook: {e.Message}";
        }
    }
}

/// <summary>
/// The cgroup hooks newer than Linux 5.4 and the socket option ones, attached to a throwaway cgroup, and the programs of a cgroup
/// attachment replaced while it stays attached.
/// </summary>
[Collection(TestCgroup.Collection)]
public class CgroupNewerHookTests
{
    // Mirror cgroup-newer.bpf.c.
    private const int SocknameReal = 13149, SocknameShown = 13150, PeernameReal = 13151, PeernameShown = 13152;
    private const int ReleasedMark = 0x6E42, SolSocket = 1, SoMark = 36;
    private const int OwnLevel = 0x6E42, Answer = 42, Refused = 13;
    private const int EPERM = 1, Peer = 13154;

    private static readonly byte[] NewerObject = Fixture("cgroup-newer.bpf.o");
    private static readonly byte[] SockoptObject = Fixture("cgroup-sockopt.bpf.o");
    private static readonly byte[] UnixObject = Fixture("cgroup-unix.bpf.o");

    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [DllImport("libc", SetLastError = true)]
    private static extern int getsockname(int fd, byte[] address, ref int length);

    [DllImport("libc", SetLastError = true)]
    private static extern int getpeername(int fd, byte[] address, ref int length);

    [Theory]
    [InlineData("cgroup/sock_release", CgroupAttachType.InetSockRelease, 34u, BpfProgType.CgroupSock)]
    [InlineData("cgroup/getpeername4", CgroupAttachType.Inet4Getpeername, 29u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getpeername6", CgroupAttachType.Inet6Getpeername, 30u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockname4", CgroupAttachType.Inet4Getsockname, 31u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockname6", CgroupAttachType.Inet6Getsockname, 32u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/connect_unix", CgroupAttachType.UnixConnect, 49u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/sendmsg_unix", CgroupAttachType.UnixSendmsg, 50u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/recvmsg_unix", CgroupAttachType.UnixRecvmsg, 51u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getpeername_unix", CgroupAttachType.UnixGetpeername, 52u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockname_unix", CgroupAttachType.UnixGetsockname, 53u, BpfProgType.CgroupSockAddr)]
    [InlineData("cgroup/getsockopt", CgroupAttachType.Getsockopt, 21u, BpfProgType.CgroupSockopt)]
    [InlineData("cgroup/setsockopt", CgroupAttachType.Setsockopt, 22u, BpfProgType.CgroupSockopt)]
    public void Section_names_give_the_hooks(string section, CgroupAttachType hook, uint attachType, BpfProgType type)
    {
        Assert.Equal(hook, CgroupAttachment.ParseSection(section));
        Assert.Equal(attachType, (uint)hook);
        Assert.Equal(type, CgroupAttachment.ProgramTypeFor(hook));
    }

    [Fact]
    public void Sockopt_programs_need_their_hook_to_load()
    {
        var refused = Assert.Throws<ArgumentException>(
            () => BpfProgram.Load(BpfProgType.CgroupSockopt, [Asm.MovImm(Reg.R0, 1), Asm.Exit()]));
        Assert.Contains("LoadCgroup", refused.Message);
    }

    [LinuxFact]
    public void A_hook_the_kernel_lacks_is_named_with_its_release()
    {
        if (KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.CgroupSockAddr) is not null
            || CgroupHookRequirement.SkipReason(CgroupAttachType.UnixConnect) is null || TestCgroup.Root is null)
            return;

        var refused = Assert.Throws<BpfFeatureUnsupportedException>(
            () => BpfProgram.LoadCgroup(CgroupAttachType.UnixConnect, [Asm.MovImm(Reg.R0, 1), Asm.Exit()]));
        Assert.Equal("6.7", refused.MinimumKernel);
    }

    [CgroupHookFact(Hook = CgroupAttachType.InetSockRelease)]
    public void Names_of_sockets_and_peers_are_rewritten_and_releases_counted()
    {
        using var obj = BpfObject.Load(NewerObject);
        using var cgroup = TestCgroup.Create();
        using var sockname = obj.Programs["show_sockname4"].AttachCgroup(cgroup.Path);
        using var peername = obj.Programs["show_peername4"].AttachCgroup(cgroup.Path);
        using var release = obj.Programs["count_release"].AttachCgroup(cgroup.Path);

        using (var bound = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)))
        {
            bound.Bind(new IPEndPoint(IPAddress.Loopback, SocknameReal));
            Assert.Equal(SocknameShown, Port(bound, getsockname));
        }

        using var listener = new TcpListener(IPAddress.Loopback, PeernameReal);
        listener.Start();
        using (var client = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)))
        {
            client.Connect(IPAddress.Loopback, PeernameReal);
            Assert.Equal(PeernameShown, Port(client, getpeername));
        }

        var released = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp));
        released.SetRawSocketOption(SolSocket, SoMark, BitConverter.GetBytes(ReleasedMark));
        released.Dispose();
        Assert.True(SpinWait.SpinUntil(() => Hits(obj, 2) == 1, TimeSpan.FromSeconds(5)), $"{Hits(obj, 2)} releases counted.");
    }

    [CgroupHookFact(Hook = CgroupAttachType.Setsockopt)]
    public void A_socket_option_of_the_programs_own_is_answered_by_them()
    {
        using var obj = BpfObject.Load(SockoptObject);
        using var cgroup = TestCgroup.Create();
        using var get = obj.Programs["own_getsockopt"].AttachCgroup(cgroup.Path);
        using var set = obj.Programs["own_setsockopt"].AttachCgroup(cgroup.Path);
        using var inside = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp));
        using var outside = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

        inside.SetRawSocketOption(OwnLevel, 1, BitConverter.GetBytes(7));
        var refused = Assert.Throws<SocketException>(() => inside.SetRawSocketOption(OwnLevel, 1, BitConverter.GetBytes(Refused)));
        Assert.Equal(SocketError.AccessDenied, refused.SocketErrorCode);
        var value = new byte[4];
        Assert.Equal(4, inside.GetRawSocketOption(OwnLevel, 1, value));
        Assert.Equal(Answer, BitConverter.ToInt32(value));

        // Outside the cgroup the kernel answers, and knows no such level.
        Assert.Throws<SocketException>(() => outside.SetRawSocketOption(OwnLevel, 1, BitConverter.GetBytes(7)));
        Assert.Throws<SocketException>(() => outside.GetRawSocketOption(OwnLevel, 1, value));
    }

    [CgroupHookFact(Hook = CgroupAttachType.UnixConnect)]
    public void Unix_socket_hooks_load_and_connect_is_refused()
    {
        using var obj = BpfObject.Load(UnixObject);
        using var cgroup = TestCgroup.Create();
        var path = Path.Combine(Path.GetTempPath(), $"nbpf-{Guid.NewGuid():N}"[..24]);
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen();
        try
        {
            var attachments = obj.Programs.Values.Select(p => p.AttachCgroup(cgroup.Path)).ToList();
            using var client = cgroup.Inside(() => new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified));
            var refused = Assert.Throws<SocketException>(() => client.Connect(new UnixDomainSocketEndPoint(path)));
            Assert.Equal(SocketError.AccessDenied, refused.SocketErrorCode);
            Assert.Equal(1u, Hits(obj, 0));
            attachments.ForEach(a => a.Dispose());
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- Replacing the program of an attachment ----------------------------------------

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void A_cgroup_attachment_takes_another_program(CgroupAttachMechanism mechanism)
    {
        using var allow = BpfProgram.LoadCgroup(CgroupAttachType.Inet4Connect, [Asm.MovImm(Reg.R0, 1), Asm.Exit()]);
        using var deny = BpfProgram.LoadCgroup(CgroupAttachType.Inet4Connect, [Asm.MovImm(Reg.R0, 0), Asm.Exit()]);
        using var bind = BpfProgram.LoadCgroup(CgroupAttachType.Inet4Bind, [Asm.MovImm(Reg.R0, 1), Asm.Exit()]);
        using var cgroup = TestCgroup.Create();
        using var socket = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp));

        using (var attachment = allow.AttachCgroup(cgroup.Path, mechanism))
        {
            Assert.Equal(0, Connect(socket, Peer));
            attachment.Update(deny);
            Assert.Equal(EPERM, Connect(socket, Peer));
            attachment.Update(deny); // the same again is nothing to do
            attachment.Update(allow);
            Assert.Equal(0, Connect(socket, Peer));
            attachment.Update(deny);

            var refused = Assert.Throws<ArgumentException>(() => attachment.Update(bind));
            Assert.Contains("Inet4Bind", refused.Message);
        }

        // Detached, the program it last had.
        DetachSettle.Until(() => Connect(socket, Peer) == 0, "the cgroup still refused to connect");
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true, Pinning = true)]
    public void A_pinned_link_takes_another_program_only_in_the_expected_ones_place()
    {
        using var pins = new PinDirectory();
        using var allow = BpfProgram.LoadCgroup(CgroupAttachType.Inet4Connect, [Asm.MovImm(Reg.R0, 1), Asm.Exit()]);
        using var deny = BpfProgram.LoadCgroup(CgroupAttachType.Inet4Connect, [Asm.MovImm(Reg.R0, 0), Asm.Exit()]);
        using var cgroup = TestCgroup.Create();
        using var socket = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp));

        using (var attachment = allow.AttachCgroup(cgroup.Path))
        {
            if (attachment.Mechanism != CgroupAttachMechanism.Link)
                return; // no cgroup links before 5.7
            attachment.Pin(pins["connect"]);
        }

        using var link = BpfLink.Open(pins["connect"]);
        var mismatch = Assert.Throws<BpfException>(() => link.Update(deny, expected: deny));
        Assert.Equal(1, mismatch.Errno); // EPERM
        Assert.Equal(0, Connect(socket, Peer));
        link.Update(deny, expected: allow);
        Assert.Equal(EPERM, Connect(socket, Peer));
        Assert.True(BpfFs.Unpin(pins["connect"]));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void A_probe_keeps_its_program()
    {
        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        using var program = BpfProgram.Load(BpfProgType.Kprobe, insns);
        using var other = BpfProgram.Load(BpfProgType.Kprobe, insns);
        using var attachment = program.AttachKprobe("do_nanosleep");

        var refused = Record.Exception(() => attachment.Update(other));

        // A perf link refuses BPF_LINK_UPDATE; without one there is no link at all.
        Assert.True(refused is BpfException or InvalidOperationException, $"{refused}");
        Assert.Contains("attach the new", refused!.Message);
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int connect(int fd, byte[] address, int length);

    /// <summary>connect(2) of a UDP socket: 0, or the errno. .NET's own refuses a second try after a failed one.</summary>
    private static int Connect(Socket socket, int port)
    {
        // struct sockaddr_in: the family, the port in network order, 127.0.0.1.
        byte[] address = [2, 0, (byte)(port >> 8), (byte)port, 127, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0];
        return connect((int)socket.Handle, address, address.Length) == 0 ? 0 : Marshal.GetLastPInvokeError();
    }

    private delegate int NameOf(int fd, byte[] address, ref int length);

    private static int Port(Socket socket, NameOf nameOf)
    {
        var address = new byte[16];
        var length = address.Length;
        Assert.Equal(0, nameOf((int)socket.Handle, address, ref length));
        return address[2] << 8 | address[3];
    }

    private static ulong Hits(BpfObject obj, uint slot) => obj.Maps["hits"].AsTyped<uint, ulong>()[slot];
}
