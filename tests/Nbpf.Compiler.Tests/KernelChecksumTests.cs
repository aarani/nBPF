using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// <c>bpf_l3_csum_replace</c> and <c>bpf_l4_csum_replace</c> in a real kernel, on the rewrites a NAT makes (the <c>ChecksumRewrite</c> fixture). The expected
/// packet is built here from scratch with the new fields, checksums included, and the kernel's has to be the same bytes. A test run hands the program a packet
/// whose checksums are in it and which no device has summed. The last tests cover the other states a packet can be in, where
/// <see cref="L4CsumReplaceFlags.PseudoHdr"/> and <see cref="L4CsumReplaceFlags.Ipv6"/> make their difference: one a device has summed (CHECKSUM_COMPLETE),
/// whose sum the kernel checks after the run, and one whose TCP or UDP checksum is left to the device (CHECKSUM_PARTIAL).
/// </summary>
public class KernelChecksumTests
{
    private const int EthernetLength = 14;
    private const long Invalid = -22, Fault = -14, BadMessage = -74; // EINVAL, EFAULT, EBADMSG
    private const uint ChecksumComplete = 1u << 2; // BPF_F_TEST_SKB_CHECKSUM_COMPLETE

    private static readonly Lazy<byte[]> Object = new(() => ObjectWriterTests.WriteObject("ChecksumRewrite"));

    private static readonly byte[] SourceMac = [2, 0, 0, 0, 0, 1];

    // ------------------------------------------------------------ packets

    private sealed record Flow(string Source, string Dest, byte Protocol)
    {
        public ushort SourcePort { get; init; } = 40000;
        public ushort DestPort { get; init; } = 443;
        public ushort EchoId { get; init; } = 0x1111;
        public byte Ttl { get; init; } = 64;
        public bool IpOptions { get; init; }
        public byte[] Payload { get; init; } = "nbpf-csum!!"u8.ToArray(); // an odd length, which a checksum pads

        public bool Ipv6 => Source.Contains(':');
    }

    private static Flow V4(int protocol) => new("10.1.2.3", "192.168.7.9", (byte)protocol);

    private static Flow V6(int protocol) => new("2001:db8:1:2:3:4:5:6", "fd00:aaaa:bbbb:cccc:dddd:eeee:ffff:1", (byte)protocol);

    private static Flow Translated(Flow flow, NatFields fields) => flow with
    {
        Source = fields.HasFlag(NatFields.SourceAddress) ? (flow.Ipv6 ? "2607:f8b0:9999:8888:7777:6666:5555:4444" : "203.0.113.200") : flow.Source,
        Dest = fields.HasFlag(NatFields.DestAddress) ? (flow.Ipv6 ? "fe80::f00d:cafe" : "172.31.255.254") : flow.Dest,
        SourcePort = fields.HasFlag(NatFields.SourcePort) ? (ushort)61000 : flow.SourcePort,
        DestPort = fields.HasFlag(NatFields.DestPort) ? (ushort)8443 : flow.DestPort,
        EchoId = fields.HasFlag(NatFields.EchoId) ? (ushort)0xBEEF : flow.EchoId,
        Ttl = fields.HasFlag(NatFields.Ttl) ? (byte)(flow.Ttl - 1) : flow.Ttl,
    };

    private static Ipv6Words Words(string address) => MemoryMarshal.Read<Ipv6Words>(IPAddress.Parse(address).GetAddressBytes());

    private static NatRule Rule(Flow flow, NatFields fields)
    {
        var to = Translated(flow, fields);
        var rule = new NatRule
        {
            Fields = fields,
            SourcePort = NetworkOrder.ToNetwork(to.SourcePort),
            DestPort = NetworkOrder.ToNetwork(to.DestPort),
            EchoId = NetworkOrder.ToNetwork(to.EchoId),
            UdpFlags = (ulong)L4CsumReplaceFlags.MarkMangled0,
            Ipv6StoreFlags = (ulong)SkbStoreBytesFlags.RecomputeCsum, // for the sum of a CHECKSUM_COMPLETE packet, which IPv6 has no header checksum to balance
        };
        if (flow.Ipv6)
            (rule.Source6, rule.Dest6) = (Words(to.Source), Words(to.Dest));
        else
            (rule.Source4, rule.Dest4) = (MemoryMarshal.Read<uint>(IPAddress.Parse(to.Source).GetAddressBytes()), MemoryMarshal.Read<uint>(IPAddress.Parse(to.Dest).GetAddressBytes()));
        return rule;
    }

    private static int L4Offset(byte[] frame) =>
        BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) == EtherType.Ipv6 ? EthernetLength + 40 : EthernetLength + (frame[EthernetLength] & 0x0F) * 4;

    private static byte Protocol(byte[] frame) =>
        BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) == EtherType.Ipv6 ? frame[EthernetLength + 6] : frame[EthernetLength + 9];

    private static int CheckOffset(byte[] frame) => L4Offset(frame) + Protocol(frame) switch
    {
        IpProto.Tcp => 16,
        IpProto.Udp => 6,
        _ => 2,
    };

    private static ushort Check(byte[] frame) => BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(CheckOffset(frame)));

    private static byte[] WithCheck(byte[] frame, ushort check)
    {
        var copy = frame.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(copy.AsSpan(CheckOffset(copy)), check);
        return copy;
    }

    /// <summary>An Ethernet frame of the flow, every checksum computed from scratch.</summary>
    private static byte[] Build(Flow flow)
    {
        var segment = new byte[(flow.Protocol == IpProto.Tcp ? 20 : 8) + flow.Payload.Length];
        flow.Payload.CopyTo(segment, segment.Length - flow.Payload.Length);
        var span = segment.AsSpan();
        switch (flow.Protocol)
        {
            case IpProto.Tcp:
                BinaryPrimitives.WriteUInt16BigEndian(span, flow.SourcePort);
                BinaryPrimitives.WriteUInt16BigEndian(span[2..], flow.DestPort);
                BinaryPrimitives.WriteUInt32BigEndian(span[4..], 0x01020304);
                BinaryPrimitives.WriteUInt32BigEndian(span[8..], 0x0A0B0C0D);
                segment[12] = 5 << 4;
                segment[13] = 0x18; // PSH, ACK
                BinaryPrimitives.WriteUInt16BigEndian(span[14..], 512);
                break;
            case IpProto.Udp:
                BinaryPrimitives.WriteUInt16BigEndian(span, flow.SourcePort);
                BinaryPrimitives.WriteUInt16BigEndian(span[2..], flow.DestPort);
                BinaryPrimitives.WriteUInt16BigEndian(span[4..], (ushort)segment.Length);
                break;
            default: // an ICMP or ICMPv6 echo request
                segment[0] = (byte)(flow.Ipv6 ? 128 : 8);
                BinaryPrimitives.WriteUInt16BigEndian(span[4..], flow.EchoId);
                BinaryPrimitives.WriteUInt16BigEndian(span[6..], 7);
                break;
        }

        var ipLength = flow.Ipv6 ? 40 : flow.IpOptions ? 24 : 20;
        var frame = new byte[EthernetLength + ipLength + segment.Length];
        new byte[] { 2, 0, 0, 0, 0, 2 }.CopyTo(frame, 0);
        SourceMac.CopyTo(frame, 6);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), flow.Ipv6 ? EtherType.Ipv6 : EtherType.Ip);
        var ip = frame.AsSpan(EthernetLength, ipLength);
        if (flow.Ipv6)
        {
            ip[0] = 0x60;
            BinaryPrimitives.WriteUInt16BigEndian(ip[4..], (ushort)segment.Length);
            ip[6] = flow.Protocol;
            ip[7] = flow.Ttl;
            IPAddress.Parse(flow.Source).GetAddressBytes().CopyTo(ip[8..]);
            IPAddress.Parse(flow.Dest).GetAddressBytes().CopyTo(ip[24..]);
        }
        else
        {
            ip[0] = (byte)(0x40 | ipLength / 4);
            BinaryPrimitives.WriteUInt16BigEndian(ip[2..], (ushort)(ipLength + segment.Length));
            BinaryPrimitives.WriteUInt16BigEndian(ip[4..], 0x1234);
            BinaryPrimitives.WriteUInt16BigEndian(ip[6..], 0x4000); // don't fragment
            ip[8] = flow.Ttl;
            ip[9] = flow.Protocol;
            IPAddress.Parse(flow.Source).GetAddressBytes().CopyTo(ip[12..]);
            IPAddress.Parse(flow.Dest).GetAddressBytes().CopyTo(ip[16..]);
            ip[20..].Fill(1); // no-operation options
            BinaryPrimitives.WriteUInt16BigEndian(ip[10..], (ushort)~Sum(ip));
        }

        segment.CopyTo(frame, EthernetLength + ipLength);
        var check = (ushort)~Sum(segment, PseudoHeader(frame));
        // A UDP checksum of zero says there is none, so one that comes out as zero is sent as its other form.
        return WithCheck(frame, check == 0 && flow.Protocol == IpProto.Udp ? (ushort)0xFFFF : check);
    }

    // ------------------------------------------------------------ the Internet checksum (RFC 1071)

    /// <summary>The ones'-complement sum of the big-endian 16-bit words of <paramref name="data"/>, added to <paramref name="seed"/>.</summary>
    private static ushort Sum(ReadOnlySpan<byte> data, uint seed = 0)
    {
        ulong sum = seed;
        for (; data.Length >= 2; data = data[2..])
            sum += BinaryPrimitives.ReadUInt16BigEndian(data);
        if (data.Length == 1)
            sum += (ulong)(data[0] * 0x100);
        while (sum > 0xFFFF)
            sum = (sum & 0xFFFF) + sum / 0x1_0000;
        return (ushort)sum;
    }

    /// <summary>The sum of the pseudo-header of the frame's TCP, UDP or ICMPv6 segment; ICMP over IPv4 has none, so 0.</summary>
    private static ushort PseudoHeader(byte[] frame)
    {
        var ipv6 = BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) == EtherType.Ipv6;
        if (!ipv6 && Protocol(frame) == IpProto.Icmp)
            return 0;
        var addresses = ipv6 ? frame.AsSpan(EthernetLength + 8, 32) : frame.AsSpan(EthernetLength + 12, 8);
        return Sum(addresses, (uint)(Protocol(frame) + frame.Length - L4Offset(frame)));
    }

    /// <summary>A block with a correct checksum sums, checksum included, to 0xFFFF.</summary>
    private static void AssertChecksumsAreValid(byte[] frame)
    {
        if (BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) == EtherType.Ip)
            Assert.Equal(0xFFFF, Sum(frame.AsSpan(EthernetLength, L4Offset(frame) - EthernetLength)));
        Assert.Equal(0xFFFF, Sum(frame.AsSpan(L4Offset(frame)), PseudoHeader(frame)));
    }

    // ------------------------------------------------------------ running

    /// <summary>The attributes of BPF_PROG_TEST_RUN with the flags after them, which the loader has no use for.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FlaggedTestRun
    {
        public ProgTestRunAttr Run;
        public uint Flags;
    }

    /// <summary>BPF_PROG_TEST_RUN, with the packet the program leaves, or the negative errno the run ends with (and no packet).</summary>
    private static (long Error, uint Action, byte[] Frame) TestRun(BpfProgram program, byte[] frame, uint flags = 0)
    {
        var output = new byte[frame.Length + 256];
        var input = GCHandle.Alloc(frame, GCHandleType.Pinned);
        var pinned = GCHandle.Alloc(output, GCHandleType.Pinned);
        try
        {
            var attr = new FlaggedTestRun
            {
                Run = new ProgTestRunAttr
                {
                    ProgFd = (uint)program.Handle.Fd,
                    DataSizeIn = (uint)frame.Length,
                    DataIn = (ulong)input.AddrOfPinnedObject(),
                    DataSizeOut = (uint)output.Length,
                    DataOut = (ulong)pinned.AddrOfPinnedObject(),
                },
                Flags = flags,
            };
            var error = BpfSyscall.Invoke(BpfCmd.ProgTestRun, ref attr);
            return error < 0 ? (error, 0, []) : (0, attr.Run.Retval, output[..(int)attr.Run.DataSizeOut]);
        }
        finally
        {
            input.Free();
            pinned.Free();
        }
    }

    private static (byte[] Frame, NatResult Result) Rewrite(string program, byte[] frame, NatRule rule)
    {
        var (error, output, result) = TryRewrite(program, frame, rule);
        Assert.Equal(0, error);
        return (output, result);
    }

    private static (long Error, byte[] Frame, NatResult Result) TryRewrite(string program, byte[] frame, NatRule rule, uint flags = 0)
    {
        using var obj = BpfObject.Load(Object.Value);
        obj.Maps["rule"].AsTyped<uint, NatRule>()[0u] = rule;
        var results = obj.Maps["results"].AsTyped<uint, NatResult>();
        const long not = NatResult.NotCalled;
        results[0u] = new NatResult { L3 = not, L4Address = not, L4Port = not, Store = not, Diff = not };

        var (error, action, output) = TestRun(obj.Programs[program], frame, flags);

        Assert.Equal((uint)TcAction.Ok, action); // 0, which a run that failed leaves too
        return (error, output, results[0u]);
    }

    // ------------------------------------------------------------ the rewrites

    private static readonly Dictionary<string, (Flow Flow, NatFields Fields)> Cases = BuildCases();

    private static Dictionary<string, (Flow, NatFields)> BuildCases()
    {
        const NatFields addresses = NatFields.SourceAddress | NatFields.DestAddress;
        const NatFields ports = NatFields.SourcePort | NatFields.DestPort;
        var cases = new Dictionary<string, (Flow, NatFields)>();
        foreach (var (version, make) in new (string, Func<int, Flow>)[] { ("IPv4", V4), ("IPv6", V6) })
        {
            foreach (var (name, protocol) in new[] { ("TCP", IpProto.Tcp), ("UDP", IpProto.Udp) })
            {
                var flow = make(protocol);
                cases[$"{version} {name} source address"] = (flow, NatFields.SourceAddress);
                cases[$"{version} {name} destination address"] = (flow, NatFields.DestAddress);
                cases[$"{version} {name} source port"] = (flow, NatFields.SourcePort);
                cases[$"{version} {name} destination port"] = (flow, NatFields.DestPort);
                cases[$"{version} {name} addresses and ports"] = (flow, addresses | ports);
            }
        }

        cases["IPv4 TCP with IP options, addresses and ports"] = (V4(IpProto.Tcp) with { IpOptions = true }, addresses | ports);
        cases["IPv4 TCP TTL"] = (V4(IpProto.Tcp), NatFields.Ttl);
        cases["IPv4 ICMP addresses"] = (V4(IpProto.Icmp), addresses);
        cases["IPv4 ICMP echo identifier"] = (V4(IpProto.Icmp), NatFields.EchoId);
        cases["IPv6 ICMPv6 addresses"] = (V6(IpProto.Icmpv6), addresses);
        cases["IPv6 ICMPv6 echo identifier"] = (V6(IpProto.Icmpv6), NatFields.EchoId);
        return cases;
    }

    public static IEnumerable<object[]> Rewrites() =>
        from program in new[] { "Nat", "NatByDiff" }
        from name in Cases.Keys
        select new object[] { program, name };

    [KernelTheory(ProgType = BpfProgType.SchedCls)]
    [MemberData(nameof(Rewrites))]
    public void A_rewritten_packet_has_the_new_fields_and_checksums_that_are_valid(string program, string name)
    {
        var (flow, fields) = Cases[name];
        var frame = Build(flow);
        AssertChecksumsAreValid(frame);

        var (output, result) = Rewrite(program, frame, Rule(flow, fields));

        AssertChecksumsAreValid(output);
        Assert.Equal(Build(Translated(flow, fields)), output);

        // Which helpers ran, and that each of them returned 0.
        var address = (fields & (NatFields.SourceAddress | NatFields.DestAddress)) != 0;
        var ipv4Header = !flow.Ipv6 && (address || fields == NatFields.Ttl);
        var port = (fields & (NatFields.SourcePort | NatFields.DestPort | NatFields.EchoId)) != 0;
        Assert.Equal(ipv4Header ? 0 : NatResult.NotCalled, result.L3);
        Assert.Equal(address && flow.Protocol != IpProto.Icmp ? 0 : NatResult.NotCalled, result.L4Address);
        Assert.Equal(port ? 0 : NatResult.NotCalled, result.L4Port);
        Assert.Equal(0, result.Store);
        Assert.Equal(NatResult.NotCalled, result.Diff); // no bpf_csum_diff failed
    }

    [KernelTheory(ProgType = BpfProgType.SchedCls)]
    [InlineData("Nat")]
    [InlineData("NatByDiff")]
    public void A_UDP_checksum_of_zero_stays_zero_only_with_MarkMangled0(string program)
    {
        const NatFields fields = NatFields.SourceAddress | NatFields.DestAddress | NatFields.SourcePort | NatFields.DestPort;
        var flow = V4(IpProto.Udp);
        var none = WithCheck(Build(flow), 0); // the sender computed no checksum
        var expected = Build(Translated(flow, fields));

        var (kept, result) = Rewrite(program, none, Rule(flow, fields));
        Assert.Equal(WithCheck(expected, 0), kept);
        Assert.Equal((0L, 0L, 0L), (result.L3, result.L4Address, result.L4Port));

        // Without the flag the helper updates the zero as if it were a checksum, which makes a wrong one.
        var (broken, _) = Rewrite(program, none, Rule(flow, fields) with { UdpFlags = 0 });
        Assert.NotEqual(0, Check(broken));
        Assert.NotEqual(Check(expected), Check(broken));

        // MarkEnforce asks for exactly that, the flag or not.
        var (enforced, _) = Rewrite(program, none, Rule(flow, fields) with { UdpFlags = (ulong)(L4CsumReplaceFlags.MarkMangled0 | L4CsumReplaceFlags.MarkEnforce) });
        Assert.Equal(broken, enforced);
    }

    [KernelTheory(ProgType = BpfProgType.SchedCls)]
    [InlineData("Nat")]
    [InlineData("NatByDiff")]
    public void A_UDP_checksum_that_comes_out_as_zero_is_written_as_all_ones_with_MarkMangled0(string program)
    {
        // A payload word equal to the checksum the rewritten packet has with zero there makes that checksum zero.
        var flow = V4(IpProto.Udp) with { Payload = new byte[4] };
        var fill = Check(Build(Translated(flow, NatFields.DestAddress)));
        BinaryPrimitives.WriteUInt16BigEndian(flow.Payload, fill);
        var expected = Build(Translated(flow, NatFields.DestAddress));
        Assert.Equal(0xFFFF, Check(expected));

        var (output, _) = Rewrite(program, Build(flow), Rule(flow, NatFields.DestAddress));
        Assert.Equal(expected, output);

        var (unmarked, _) = Rewrite(program, Build(flow), Rule(flow, NatFields.DestAddress) with { UdpFlags = 0 });
        Assert.Equal(WithCheck(expected, 0), unmarked); // which a receiver takes to mean "no checksum"
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_size_an_offset_or_a_flag_the_kernel_refuses_is_returned_as_an_error_and_changes_nothing()
    {
        using var obj = BpfObject.Load(Object.Value);
        var frame = Build(V4(IpProto.Tcp));

        var (error, action, output) = TestRun(obj.Programs["Errors"], frame);

        Assert.Equal((0L, (uint)TcAction.Ok), (error, action));
        Assert.Equal(frame, output);
        var errors = obj.Maps["errors"].AsTyped<uint, long>();
        long[] expected = [Invalid, Invalid, Fault, Fault, Fault, Invalid, Invalid, Invalid, Fault, Fault, Fault, Invalid];
        Assert.Equal(expected, Enumerable.Range(0, expected.Length).Select(i => errors[(uint)i]));
    }

    // ------------------------------------------------------------ a packet the device has summed

    // The run flag is newer than 6.6, the newest of the older kernels tested.
    [KernelTheory(ProgType = BpfProgType.SchedCls, MinKernel = "6.12")]
    [InlineData("Nat")]
    [InlineData("NatByDiff")]
    public void On_a_CHECKSUM_COMPLETE_packet_the_sk_buffs_sum_stays_true(string program)
    {
        const NatFields fields = NatFields.SourceAddress | NatFields.DestAddress | NatFields.SourcePort | NatFields.DestPort;
        foreach (var flow in new[] { V4(IpProto.Tcp), V4(IpProto.Udp), V4(IpProto.Icmp), V6(IpProto.Tcp), V6(IpProto.Udp), V6(IpProto.Icmpv6) })
        {
            var all = flow.Ipv6 ? fields : fields | NatFields.Ttl;

            // The kernel sums the packet before the run and compares skb->csum with its sum after it: EBADMSG when they differ.
            var (error, output, _) = TryRewrite(program, Build(flow), Rule(flow, all), ChecksumComplete);

            Assert.Equal(0, error);
            Assert.Equal(Build(Translated(flow, all)), output);

            // An IPv6 address stored without RecomputeCsum leaves the sum where PseudoHdr moved it, with nothing to balance that.
            if (flow.Ipv6)
                Assert.Equal(BadMessage, TryRewrite(program, Build(flow), Rule(flow, all) with { Ipv6StoreFlags = 0 }, ChecksumComplete).Error);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.12")]
    public void For_a_difference_the_Ipv6_flag_keeps_the_sum_of_an_IPv6_CHECKSUM_COMPLETE_packet_true()
    {
        const NatFields fields = NatFields.SourceAddress | NatFields.DestAddress;
        foreach (var flow in new[] { V6(IpProto.Tcp), V6(IpProto.Udp), V6(IpProto.Icmpv6) })
        {
            var rule = Rule(flow, fields) with { Ipv6Flags = (ulong)L4CsumReplaceFlags.Ipv6, Ipv6StoreFlags = 0 };

            var (error, output, result) = TryRewrite("NatByDiff", Build(flow), rule, ChecksumComplete);

            // The flag is of 6.16 and of the stable kernels it was backported to.
            if (result.L4Address == Invalid && Environment.OSVersion.Version < new Version(6, 16))
                continue;
            Assert.Equal((0L, 0L), (result.L4Address, error));
            Assert.Equal(Build(Translated(flow, fields)), output);
        }
    }

    // ------------------------------------------------------------ a checksum left to the device

    /// <summary>
    /// A socket on an interface that sends frames the way the stack sends its own on a device that computes checksums: the checksum field holds the sum of the
    /// pseudo-header, and the device is to add the segment's (CHECKSUM_PARTIAL). A veth passes such a frame to its peer as it is.
    /// </summary>
    private sealed class PartialChecksumSocket : IDisposable
    {
        private const int AF_PACKET = 17, SOCK_RAW = 3, SOL_PACKET = 263, PACKET_VNET_HDR = 15;
        private const ushort ETH_P_ALL = 0x0003;
        private const byte VIRTIO_NET_HDR_F_NEEDS_CSUM = 1;
        private const int HeaderLength = 10; // struct virtio_net_hdr: u8 flags, u8 gso_type, u16 hdr_len, gso_size, csum_start, csum_offset

        private readonly int _fd;

        public PartialChecksumSocket(int interfaceIndex)
        {
            _fd = socket(AF_PACKET, SOCK_RAW, NetworkOrder.ToNetwork(ETH_P_ALL));
            Assert.True(_fd >= 0, $"socket(AF_PACKET): errno {Marshal.GetLastPInvokeError()}");
            var on = 1;
            Assert.Equal(0, setsockopt(_fd, SOL_PACKET, PACKET_VNET_HDR, ref on, sizeof(int)));
            var address = new byte[20]; // struct sockaddr_ll: u16 family, u16 protocol (network order), s32 ifindex, ...
            BinaryPrimitives.WriteUInt16LittleEndian(address, AF_PACKET);
            BinaryPrimitives.WriteUInt16BigEndian(address.AsSpan(2), ETH_P_ALL);
            BinaryPrimitives.WriteInt32LittleEndian(address.AsSpan(4), interfaceIndex);
            Assert.Equal(0, bind(_fd, address, address.Length));
        }

        public void Send(byte[] frame)
        {
            var message = new byte[HeaderLength + frame.Length];
            message[0] = VIRTIO_NET_HDR_F_NEEDS_CSUM;
            BinaryPrimitives.WriteUInt16LittleEndian(message.AsSpan(6), (ushort)L4Offset(frame));
            BinaryPrimitives.WriteUInt16LittleEndian(message.AsSpan(8), (ushort)(CheckOffset(frame) - L4Offset(frame)));
            frame.CopyTo(message, HeaderLength);
            Assert.Equal(message.Length, (int)send(_fd, message, message.Length, 0));
        }

        public void Dispose() => close(_fd);

        [DllImport("libc", SetLastError = true)]
        private static extern int socket(int domain, int type, int protocol);

        [DllImport("libc", SetLastError = true)]
        private static extern int setsockopt(int fd, int level, int name, ref int value, int length);

        [DllImport("libc", SetLastError = true)]
        private static extern int bind(int fd, byte[] address, int length);

        [DllImport("libc", SetLastError = true)]
        private static extern long send(int fd, byte[] buffer, long length, int flags);

        [DllImport("libc")]
        private static extern int close(int fd);
    }

    /// <summary>The frame with its checksum as the stack leaves it for the device.</summary>
    private static byte[] Partial(byte[] frame) => WithCheck(frame, PseudoHeader(frame));

    private static byte[] Receive(TestPacketSocket socket, byte[] like)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < TimeSpan.FromSeconds(5))
        {
            // The interfaces send frames of their own (IPv6 neighbour discovery); ours have our source address.
            var frame = socket.Drain().FirstOrDefault(f => f.Length == like.Length && f.AsSpan(6, 6).SequenceEqual(SourceMac));
            if (frame is not null)
                return frame;
            Thread.Sleep(5);
        }

        throw new TimeoutException("the frame did not arrive");
    }

    [KernelTheory(ProgType = BpfProgType.SchedCls)]
    [InlineData("Nat")]
    [InlineData("NatByDiff")]
    public void On_a_checksum_left_to_the_device_PseudoHdr_follows_the_addresses_and_the_ports_leave_it_alone(string program)
    {
        const NatFields fields = NatFields.SourceAddress | NatFields.DestAddress | NatFields.SourcePort | NatFields.DestPort;
        using var obj = BpfObject.Load(Object.Value);
        using var pair = TestVethPair.Create();
        using var attachment = obj.Programs[program].AttachTc(pair.Index, TcAttachType.Egress);
        using var receiver = new TestPacketSocket(pair.PeerIndex);
        using var sender = new PartialChecksumSocket(pair.Index);
        var rules = obj.Maps["rule"].AsTyped<uint, NatRule>();

        foreach (var flow in new[] { V4(IpProto.Tcp), V4(IpProto.Udp), V6(IpProto.Tcp), V6(IpProto.Udp) })
        {
            rules[0u] = Rule(flow, fields);
            var frame = Partial(Build(flow));

            sender.Send(frame);

            // The new addresses in the pseudo-header sum, and nothing of the ports, which the device adds with the rest of the segment.
            Assert.Equal(Partial(Build(Translated(flow, fields))), Receive(receiver, frame));
        }
    }
}
