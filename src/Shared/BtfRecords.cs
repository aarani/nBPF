using System;
using System.Collections.Generic;
using System.Text;
using Nbpf.Btf;

namespace Nbpf.Shared;

/// <summary>One type record of a <c>.BTF</c> section: where it starts, and what its info word says.</summary>
internal readonly struct BtfRecord
{
    internal BtfRecord(int id, int offset, BtfKind kind, int vlen, bool kindFlag, int length)
    {
        Id = id;
        Offset = offset;
        Kind = kind;
        Vlen = vlen;
        KindFlag = kindFlag;
        Length = length;
    }

    internal int Id { get; }

    /// <summary>Where the record starts in the section: the name offset, then the info word, then a size or a type id.</summary>
    internal int Offset { get; }

    internal BtfKind Kind { get; }
    internal int Vlen { get; }
    internal bool KindFlag { get; }

    /// <summary>Bytes in the record, its 12-byte head included.</summary>
    internal int Length { get; }

    /// <summary>Where what follows the head starts.</summary>
    internal int Tail => Offset + 12;
}

/// <summary>
/// The raw records of a little-endian <c>.BTF</c> section, for the passes that rewrite one before the kernel sees it (the type graph of Nbpf.Btf is read
/// only). A section that is not little-endian BTF, or is cut short, has no records past the point where it stops making sense: the BTF reader says what is wrong with it.
/// </summary>
internal static class BtfRecords
{
    internal static List<BtfRecord> Read(byte[] btf)
    {
        var records = new List<BtfRecord>();
        if (!TryHeader(btf, out var types, out var typesEnd, out _, out _))
            return records;

        var at = types;
        while (at + 12 <= typesEnd)
        {
            var info = U32(btf, at + 4);
            var kind = (BtfKind)((info >> 24) & 0x1F);
            var vlen = (int)(info & 0xFFFF);
            var tail = kind switch
            {
                BtfKind.Int or BtfKind.Var or BtfKind.DeclTag => 4,
                BtfKind.Array => 12,
                BtfKind.Struct or BtfKind.Union or BtfKind.Datasec or BtfKind.Enum64 => vlen * 12,
                BtfKind.Enum or BtfKind.FuncProto => vlen * 8,
                BtfKind.Ptr or BtfKind.Fwd or BtfKind.Typedef or BtfKind.Volatile or BtfKind.Const or BtfKind.Restrict
                    or BtfKind.Func or BtfKind.Float or BtfKind.TypeTag => 0,
                _ => -1, // a kind nothing here knows the length of
            };
            if (tail < 0 || at + 12 + tail > typesEnd)
                break;

            records.Add(new BtfRecord(records.Count + 1, at, kind, vlen, (info & 0x80000000) != 0, 12 + tail));
            at += 12 + tail;
        }

        return records;
    }

    /// <summary>Where the type and string sections are, in bytes from the start of the blob.</summary>
    internal static bool TryHeader(byte[] btf, out int typesStart, out int typesEnd, out int stringsStart, out int stringsEnd)
    {
        typesStart = typesEnd = stringsStart = stringsEnd = 0;
        if (btf.Length < 24 || btf[0] != 0x9F || btf[1] != 0xEB)
            return false;

        long header = U32(btf, 4), types = header + U32(btf, 8), strings = header + U32(btf, 16);
        long typesLimit = types + U32(btf, 12), stringsLimit = strings + U32(btf, 20);
        if (typesLimit > btf.Length || stringsLimit > btf.Length)
            return false;

        typesStart = (int)types;
        typesEnd = (int)typesLimit;
        stringsStart = (int)strings;
        stringsEnd = (int)stringsLimit;
        return true;
    }

    /// <summary>The string at <paramref name="offset"/> of the string section, or empty when there is none there.</summary>
    internal static string String(byte[] btf, uint offset)
    {
        if (!TryHeader(btf, out _, out _, out var start, out var end) || offset >= (uint)(end - start))
            return "";

        var from = start + (int)offset;
        var to = from;
        while (to < end && btf[to] != 0)
            to++;
        return Encoding.UTF8.GetString(btf, from, to - from);
    }

    /// <summary>Every string of the string section and the offset it is at: what turns a name read from BTF back into the offset the kernel wants.</summary>
    internal static Dictionary<string, uint> StringOffsets(byte[] btf)
    {
        var offsets = new Dictionary<string, uint>(StringComparer.Ordinal);
        if (!TryHeader(btf, out _, out _, out var start, out var end))
            return offsets;

        for (var from = start; from < end; from++)
        {
            var to = from;
            while (to < end && btf[to] != 0)
                to++;
            var text = Encoding.UTF8.GetString(btf, from, to - from);
            if (!offsets.ContainsKey(text))
                offsets.Add(text, (uint)(from - start));
            from = to;
        }

        return offsets;
    }

    internal static uint U32(byte[] bytes, int at) =>
        (uint)(bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16) | (bytes[at + 3] << 24));

    internal static void SetU32(byte[] bytes, int at, uint value)
    {
        bytes[at] = (byte)value;
        bytes[at + 1] = (byte)(value >> 8);
        bytes[at + 2] = (byte)(value >> 16);
        bytes[at + 3] = (byte)(value >> 24);
    }
}
