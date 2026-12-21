using System.Buffers.Binary;

namespace Nbpf.Kernel;

/// <summary>
/// Byte-order conversion for the fields of packet headers. The structures of <c>Nbpf.Kernel.Structs</c> already return host-order values for their
/// <c>__be16</c>, <c>__be32</c> and <c>__be64</c> fields; this is for code that handles raw fields itself. The compiler treats these methods as intrinsics, one
/// byte swap each (the BPF target is little-endian), so their bodies, which are for host-side use, are never compiled.
/// </summary>
public static class NetworkOrder
{
    public static ushort ToHost(ushort value) =>
        BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;

    public static uint ToHost(uint value) =>
        BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;

    public static ulong ToHost(ulong value) =>
        BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;

    public static ushort ToNetwork(ushort value) => ToHost(value);

    public static uint ToNetwork(uint value) => ToHost(value);

    public static ulong ToNetwork(ulong value) => ToHost(value);
}

/// <summary>A 16-bit integer as it lies on the wire: the element type of a <c>__be16</c> array in a kernel structure.</summary>
public struct Be16
{
    private ushort _wire;

    /// <summary>The value in host order.</summary>
    public ushort Value { readonly get => NetworkOrder.ToHost(_wire); set => _wire = NetworkOrder.ToNetwork(value); }
}

/// <summary>A 32-bit integer as it lies on the wire: the element type of a <c>__be32</c> array in a kernel structure, such as an IPv6 address.</summary>
public struct Be32
{
    private uint _wire;

    /// <summary>The value in host order.</summary>
    public uint Value { readonly get => NetworkOrder.ToHost(_wire); set => _wire = NetworkOrder.ToNetwork(value); }
}

/// <summary>A 64-bit integer as it lies on the wire: the element type of a <c>__be64</c> array in a kernel structure.</summary>
public struct Be64
{
    private ulong _wire;

    /// <summary>The value in host order.</summary>
    public ulong Value { readonly get => NetworkOrder.ToHost(_wire); set => _wire = NetworkOrder.ToNetwork(value); }
}
