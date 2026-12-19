using System.Runtime.InteropServices;

namespace Nbpf.Kernel;

/// <summary>IP protocol numbers.</summary>
public enum IpProto : byte
{
    Icmp = 1,
    Tcp = 6,
    Udp = 17,
}

/// <summary>An IPv4 header without options (<c>struct iphdr</c>, 20 bytes).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct Ipv4Hdr
{
    /// <summary>Size of the fixed part, in bytes. Options follow it when <see cref="HeaderLength"/> is larger.</summary>
    public const int Size = 20;

    private readonly byte _versionIhl;
    private readonly byte _tos;
    private readonly ushort _totalLength;
    private readonly ushort _id;
    private readonly ushort _fragOff;
    private readonly byte _ttl;
    private readonly byte _protocol;
    private readonly ushort _checksum;
    private readonly uint _source;
    private readonly uint _dest;

    public int Version => _versionIhl >> 4;

    /// <summary>The header's length in bytes, options included: the IHL field times four.</summary>
    public int HeaderLength => (_versionIhl & 0x0F) * 4;

    public byte TypeOfService => _tos;
    public ushort TotalLength => NetworkOrder.ToHost(_totalLength);
    public ushort Id => NetworkOrder.ToHost(_id);

    /// <summary>The flags and fragment offset word, in host order.</summary>
    public ushort FragmentField => NetworkOrder.ToHost(_fragOff);

    public byte Ttl => _ttl;
    public IpProto Protocol => (IpProto)_protocol;
    public ushort Checksum => NetworkOrder.ToHost(_checksum);
    public uint SourceAddress => NetworkOrder.ToHost(_source);
    public uint DestAddress => NetworkOrder.ToHost(_dest);
}
