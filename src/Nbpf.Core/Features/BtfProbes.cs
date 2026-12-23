using System.Buffers.Binary;
using System.Text;
using Nbpf.Btf;

namespace Nbpf.Core;

/// <summary>For each <see cref="BpfBtfFeature"/>, the smallest BTF that uses it: a kernel that loads it has it (libbpf's <c>probe_kern_btf_*</c>).</summary>
internal static class BtfProbes
{
    private const uint Int32Encoding = (1u << 24) | 32; // signed, 32 bits

    /// <summary>[1] int: what the storage maps of a feature probe take as their keys and values.</summary>
    internal static byte[] Int() =>
        Build([1, Info(BtfKind.Int), 4, Int32Encoding], "\0int\0"u8.ToArray());

    internal static byte[] Blob(BpfBtfFeature feature)
    {
        // Strings by offset: "" at 0, "int" at 1, "x" at 5, "a" at 7.
        const string strings = "\0int\0x\0a\0";
        const uint integer = 1, x = 5, a = 7;

        uint[] types = feature switch
        {
            // [1] int, [2] int (int a), [3] global func x
            BpfBtfFeature.GlobalFunctions =>
            [
                integer, Info(BtfKind.Int), 4, Int32Encoding,
                0, Info(BtfKind.FuncProto, 1), 1, a, 1,
                x, Info(BtfKind.Func, (int)BtfLinkage.Global), 2,
            ],
            BpfBtfFeature.Float => [x, Info(BtfKind.Float), 4],
            // [1] int, [2] var x, [3] a tag on the var itself
            BpfBtfFeature.DeclTag =>
            [
                integer, Info(BtfKind.Int), 4, Int32Encoding,
                x, Info(BtfKind.Var), 1, (uint)BtfLinkage.Static,
                a, Info(BtfKind.DeclTag), 2, uint.MaxValue,
            ],
            // [1] int, [2] tagged int, [3] pointer to it
            BpfBtfFeature.TypeTag =>
            [
                integer, Info(BtfKind.Int), 4, Int32Encoding,
                a, Info(BtfKind.TypeTag), 1,
                0, Info(BtfKind.Ptr), 2,
            ],
            BpfBtfFeature.Enum64 => [x, Info(BtfKind.Enum64, 1), 8, a, 1, 0],
            _ => throw new ArgumentOutOfRangeException(nameof(feature), feature, null),
        };

        return Build(types, Encoding.ASCII.GetBytes(strings));
    }

    private static uint Info(BtfKind kind, int vlen = 0) => ((uint)kind << 24) | (uint)vlen;

    private static byte[] Build(uint[] types, byte[] strings)
    {
        var typeBytes = types.Length * 4;
        var blob = new byte[24 + typeBytes + strings.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(blob, 0xEB9F);
        blob[2] = 1; // version
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(4), 24);
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(12), (uint)typeBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(16), (uint)typeBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(20), (uint)strings.Length);
        for (var i = 0; i < types.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(24 + i * 4), types[i]);
        strings.CopyTo(blob, 24 + typeBytes);
        return blob;
    }
}
