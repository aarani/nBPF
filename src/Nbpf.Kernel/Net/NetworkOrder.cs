using System.Buffers.Binary;

namespace Nbpf.Kernel;

/// <summary>
/// Byte-order conversion for header fields. The header types in this namespace already
/// return host-order values; this is for code that handles raw fields itself. The compiler
/// treats these methods as intrinsics, one byte swap each (the BPF target is little-endian),
/// so their bodies, which are for host-side use, are never compiled.
/// </summary>
public static class NetworkOrder
{
    public static ushort ToHost(ushort value) =>
        BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;

    public static uint ToHost(uint value) =>
        BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;

    public static ushort ToNetwork(ushort value) => ToHost(value);

    public static uint ToNetwork(uint value) => ToHost(value);
}
