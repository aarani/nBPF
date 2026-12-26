using System.Net;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Testing;

/// <summary>What a test run of a program handed back.</summary>
public class ProgramRunResult
{
    internal ProgramRunResult(uint returnValue, uint durationNanoseconds)
    {
        ReturnValue = returnValue;
        DurationNanoseconds = durationNanoseconds;
    }

    /// <summary>What the program returned, as the 32 bits the kernel reports.</summary>
    public uint ReturnValue { get; }

    /// <summary>How long one run took, the mean of the repeats, in nanoseconds; 0 where the kernel does not time the program type.</summary>
    public uint DurationNanoseconds { get; }

    /// <summary><see cref="DurationNanoseconds"/> as a <see cref="TimeSpan"/>, whose step is 100 ns.</summary>
    public TimeSpan Duration => TimeSpan.FromTicks(DurationNanoseconds / 100);
}

/// <summary>A run of a program that sees a packet: the verdict, and the packet as the program left it.</summary>
public class PacketRunResult : ProgramRunResult
{
    private readonly bool _fromIp;
    private ParsedPacket? _packet;

    internal PacketRunResult(uint returnValue, uint duration, byte[] data, bool fromIp)
        : base(returnValue, duration)
    {
        Data = data;
        _fromIp = fromIp;
    }

    /// <summary>
    /// The packet after the run: from the Ethernet header for XDP and tc programs, from the network header for socket filters, cgroup_skb and lightweight tunnel
    /// programs, which see no link-layer header.
    /// </summary>
    public byte[] Data { get; }

    /// <summary><see cref="Data"/> read header by header.</summary>
    public ParsedPacket Packet => _packet ??= _fromIp ? ParsedPacket.ParseIp(Data) : ParsedPacket.Parse(Data);
}

/// <summary>A run of an XDP program.</summary>
public sealed class XdpRunResult : PacketRunResult
{
    internal XdpRunResult(uint returnValue, uint duration, byte[] data, byte[] metadata)
        : base(returnValue, duration, data, fromIp: false) => Metadata = metadata;

    public XdpAction Action => (XdpAction)ReturnValue;

    /// <summary>
    /// The metadata in front of the packet after the run (<c>bpf_xdp_adjust_meta</c>). Kernels before 5.15 take no XDP context and hand no metadata back: it is
    /// then empty, and <see cref="PacketRunResult.Data"/> is the packet alone.
    /// </summary>
    public byte[] Metadata { get; }
}

/// <summary>A run of a tc classifier or action.</summary>
public sealed class TcRunResult : PacketRunResult
{
    internal TcRunResult(uint returnValue, uint duration, byte[] data, SkbContext context)
        : base(returnValue, duration, data, fromIp: false) => Context = context;

    public TcAction Action => (TcAction)unchecked((int)ReturnValue);

    /// <summary>The context after the run: the mark, priority, control buffer and the rest of what the kernel hands back of <c>__sk_buff</c>.</summary>
    public SkbContext Context { get; }
}

/// <summary>A run of another program that sees a socket buffer.</summary>
public class SkbRunResult : PacketRunResult
{
    internal SkbRunResult(uint returnValue, uint duration, byte[] data, bool fromIp, SkbContext context)
        : base(returnValue, duration, data, fromIp) => Context = context;

    /// <summary>The context after the run.</summary>
    public SkbContext Context { get; }
}

/// <summary>A run of a socket filter, whose return value is how many bytes of the packet the socket gets.</summary>
public sealed class SocketFilterRunResult : SkbRunResult
{
    internal SocketFilterRunResult(uint returnValue, uint duration, byte[] data, SkbContext context)
        : base(returnValue, duration, data, fromIp: true, context)
    {
    }

    /// <summary>The number of bytes the filter keeps, counted as the kernel counts them for the socket it is on.</summary>
    public uint BytesKept => ReturnValue;

    public bool Dropped => ReturnValue == 0;
}

/// <summary>A run of a cgroup_skb program: bit 0 of its return value lets the packet through, bit 1 (egress) asks TCP to slow down.</summary>
public sealed class CgroupSkbRunResult : SkbRunResult
{
    internal CgroupSkbRunResult(uint returnValue, uint duration, byte[] data, SkbContext context)
        : base(returnValue, duration, data, fromIp: true, context)
    {
    }

    public bool Allowed => (ReturnValue & 1) != 0;

    public bool CongestionNotification => (ReturnValue & 2) != 0;
}

/// <summary>A run of a lightweight tunnel program (lwt_in, lwt_out, lwt_xmit).</summary>
public sealed class LwtRunResult : SkbRunResult
{
    internal LwtRunResult(uint returnValue, uint duration, byte[] data, SkbContext context)
        : base(returnValue, duration, data, fromIp: true, context)
    {
    }

    public BpfRetCode Verdict => (BpfRetCode)ReturnValue;
}

/// <summary>A run of a flow dissector: its verdict and the flow keys it filled in.</summary>
public sealed class FlowDissectorRunResult : ProgramRunResult
{
    internal FlowDissectorRunResult(uint returnValue, uint duration, BpfFlowKeysLayout keys)
        : base(returnValue, duration) => Keys = keys;

    /// <summary>
    /// <c>BPF_OK</c>, <c>BPF_DROP</c>, or <c>BPF_FLOW_DISSECTOR_CONTINUE</c> (leave it to the kernel). Before Linux 6.1 the kernel says only whether the program
    /// returned <c>BPF_OK</c>, and anything else is <c>BPF_DROP</c> here.
    /// </summary>
    public BpfRetCode Verdict => (BpfRetCode)ReturnValue;

    /// <summary>The keys, ports and addresses as <c>struct bpf_flow_keys</c> holds them.</summary>
    public BpfFlowKeysLayout Keys { get; }

    /// <summary>The source address of the keys, when <c>addr_proto</c> says IPv4 or IPv6.</summary>
    public IPAddress? SourceAddress => Address(source: true);

    /// <summary>The destination address of the keys, when <c>addr_proto</c> says IPv4 or IPv6.</summary>
    public IPAddress? DestinationAddress => Address(source: false);

    private IPAddress? Address(bool source)
    {
        var keys = Keys;
        ReadOnlySpan<byte> bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(new ReadOnlySpan<BpfFlowKeysLayout>(in keys));
        // The addresses are in a union at the offsets of ipv4_src and ipv4_dst, as they are on the wire.
        return keys.AddrProto switch
        {
            EtherType.Ip => new IPAddress(bytes.Slice(OffsetOfAddresses + (source ? 0 : 4), 4)),
            EtherType.Ipv6 => new IPAddress(bytes.Slice(OffsetOfAddresses + (source ? 0 : 16), 16)),
            _ => null,
        };
    }

    private static readonly int OffsetOfAddresses =
        (int)System.Runtime.InteropServices.Marshal.OffsetOf<BpfFlowKeysLayout>(nameof(BpfFlowKeysLayout.Ipv6Src));
}

/// <summary>A run of an sk_lookup program.</summary>
public sealed class SkLookupRunResult : ProgramRunResult
{
    internal SkLookupRunResult(uint returnValue, uint duration, ulong socketCookie)
        : base(returnValue, duration) => SocketCookie = socketCookie;

    public SkAction Verdict => (SkAction)ReturnValue;

    /// <summary>The cookie (<c>SO_COOKIE</c>) of the socket the program chose with <c>bpf_sk_assign</c>; 0 when it chose none.</summary>
    public ulong SocketCookie { get; }
}

/// <summary>A run of a netfilter program.</summary>
public sealed class NetfilterRunResult : ProgramRunResult
{
    internal NetfilterRunResult(uint returnValue, uint duration)
        : base(returnValue, duration)
    {
    }

    public NfVerdict Verdict => (NfVerdict)ReturnValue;
}

/// <summary>A run of an fentry, fexit or fmod_ret test (<see cref="ProgramTestRun.Run(Nbpf.Core.TracingProgram)"/>).</summary>
public sealed class TracingRunResult : ProgramRunResult
{
    internal TracingRunResult(uint returnValue)
        : base(returnValue, 0)
    {
    }

    /// <summary>For fmod_ret: what the kernel's test functions returned, with what the program made of it. 0 for fentry and fexit.</summary>
    public ushort TestFunctionsReturned => (ushort)ReturnValue;

    /// <summary>For fmod_ret: how many of the test functions still ran their body. 0 for fentry and fexit.</summary>
    public ushort TestFunctionsThatRan => (ushort)(ReturnValue >> 16);
}
