using System.Buffers.Binary;

namespace Nbpf.Kernel;

/// <summary>
/// Byte-order conversion for header fields. The header types in this namespace already
/// return host-order values; this is for code that handles raw fields itself. The BPF
/// target is little-endian, so the compiler folds <see cref="BitConverter.IsLittleEndian"/>
/// to true and each conversion becomes one byte swap.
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
