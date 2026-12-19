using System.Runtime.InteropServices;

namespace Nbpf.Kernel;

/// <summary>EtherType values, in host order.</summary>
public enum EtherType : ushort
{
    IPv4 = 0x0800,
    Arp = 0x0806,
    Vlan = 0x8100,
    IPv6 = 0x86DD,
}

/// <summary>A 48-bit MAC address as it lies on the wire.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct MacAddress
{
    private readonly uint _high;
    private readonly ushort _low;

    /// <summary>The address as a number, first byte most significant.</summary>
    public ulong Value => ((ulong)NetworkOrder.ToHost(_high) << 16) | NetworkOrder.ToHost(_low);
}

/// <summary>An Ethernet header (<c>struct ethhdr</c>, 14 bytes).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct EthHdr
{
    /// <summary>Size on the wire, in bytes.</summary>
    public const int Size = 14;

    private readonly MacAddress _dest;
    private readonly MacAddress _source;
    private readonly ushort _proto;

    public MacAddress Dest => _dest;
    public MacAddress Source => _source;

    /// <summary>The EtherType, converted to host order.</summary>
    public EtherType Proto => (EtherType)NetworkOrder.ToHost(_proto);
}
