using System.Runtime.InteropServices;

namespace Nbpf.Kernel;

/// <summary>A UDP header (<c>struct udphdr</c>, 8 bytes).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct UdpHdr
{
    /// <summary>Size on the wire, in bytes.</summary>
    public const int Size = 8;

    private readonly ushort _source;
    private readonly ushort _dest;
    private readonly ushort _length;
    private readonly ushort _checksum;

    public ushort SourcePort => NetworkOrder.ToHost(_source);
    public ushort DestPort => NetworkOrder.ToHost(_dest);

    /// <summary>The datagram length, header included.</summary>
    public ushort Length => NetworkOrder.ToHost(_length);

    public ushort Checksum => NetworkOrder.ToHost(_checksum);
}
