using System.Text;
using Nbpf.Btf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Rewrites the externs of an object's BTF into what the kernel accepts, as libbpf does: a function listed in <c>.ksyms</c> becomes a placeholder variable,
/// extern linkage becomes global, and <c>.kconfig</c> gets the layout of its map.
/// </summary>
internal static class BtfExternFixup
{
    private const int Extern = 2, Global = 1;

    internal static byte[] Apply(byte[] btf, IReadOnlyDictionary<string, (int Offset, int Size)> config)
    {
        var records = BtfRecords.Read(btf);
        byte[]? copy = null;
        byte[] Copy() => copy ??= (byte[])btf.Clone();
        var placeholders = new List<BtfRecord>(); // .ksyms sections that list functions

        foreach (var record in records)
        {
            switch (record.Kind)
            {
                case BtfKind.Var when BtfRecords.U32(btf, record.Tail) == Extern:
                    BtfRecords.SetU32(Copy(), record.Tail, Global);
                    break;

                case BtfKind.Func when record.Vlen == Extern:
                    BtfRecords.SetU32(Copy(), record.Offset + 4, ((uint)BtfKind.Func << 24) | Global);
                    NameParameters(Copy(), records, record);
                    break;

                case BtfKind.Datasec when BtfRecords.String(btf, BtfRecords.U32(btf, record.Offset)) == ".ksyms":
                    placeholders.Add(record);
                    break;

                case BtfKind.Datasec when BtfRecords.String(btf, BtfRecords.U32(btf, record.Offset)) == ".kconfig":
                    var size = 0;
                    var entries = new List<(uint Type, uint Offset, uint Size)>();
                    for (var i = 0; i < record.Vlen; i++)
                    {
                        var type = BtfRecords.U32(btf, record.Tail + i * 12);
                        var name = BtfRecords.String(btf, BtfRecords.U32(btf, records[(int)type - 1].Offset));
                        var (offset, length) = config.GetValueOrDefault(name);
                        entries.Add((type, (uint)offset, (uint)length));
                        size = Math.Max(size, offset + length);
                    }

                    BtfRecords.SetU32(Copy(), record.Offset + 8, (uint)size);
                    var at = record.Tail;
                    foreach (var (type, offset, length) in entries.OrderBy(e => e.Offset))
                    {
                        BtfRecords.SetU32(Copy(), at, type);
                        BtfRecords.SetU32(Copy(), at + 4, offset);
                        BtfRecords.SetU32(Copy(), at + 8, length);
                        at += 12;
                    }

                    break;
            }
        }

        if (placeholders.Count == 0)
            return copy ?? btf;

        // One integer and one variable of it, added at the end, which stand for every function and untyped symbol .ksyms lists.
        var result = Append(Copy(), records.Count);
        var dummy = (uint)records.Count + 2;
        foreach (var section in placeholders)
        {
            for (var i = 0; i < section.Vlen; i++)
            {
                var at = section.Tail + i * 12;
                // The variables .ksyms lists are given the integer too: an untyped symbol has type void, which the kernel refuses (libbpf does the same).
                var entry = records[(int)BtfRecords.U32(btf, at) - 1];
                if (entry.Kind == BtfKind.Var)
                    BtfRecords.SetU32(result, entry.Offset + 8, dummy - 1);
                BtfRecords.SetU32(result, at, dummy);
                BtfRecords.SetU32(result, at + 4, (uint)i * 4);
                BtfRecords.SetU32(result, at + 8, 4);
            }

            BtfRecords.SetU32(result, section.Offset + 8, (uint)section.Vlen * 4);
        }

        return result;
    }

    /// <summary>clang leaves the parameters of an extern function unnamed, and the kernel refuses a function with an unnamed one: each gets the function's name.</summary>
    private static void NameParameters(byte[] btf, IReadOnlyList<BtfRecord> records, BtfRecord function)
    {
        var prototype = records[(int)BtfRecords.U32(btf, function.Offset + 8) - 1];
        for (var i = 0; i < prototype.Vlen; i++)
        {
            var at = prototype.Tail + i * 8;
            if (BtfRecords.U32(btf, at) == 0 && BtfRecords.U32(btf, at + 4) != 0)
                BtfRecords.SetU32(btf, at, BtfRecords.U32(btf, function.Offset));
        }
    }

    /// <summary>Adds <c>int __ksym_int</c> (id <paramref name="count"/> + 1) and the variable <c>__ksym</c> of it (id + 2).</summary>
    private static byte[] Append(byte[] btf, int count)
    {
        BtfRecords.TryHeader(btf, out var typesStart, out var typesEnd, out var stringsStart, out var stringsEnd);
        var names = Encoding.ASCII.GetBytes("__ksym_int\0__ksym\0");
        int typesLength = typesEnd - typesStart, stringsLength = stringsEnd - stringsStart;
        const int added = 16 + 16; // an INT and a VAR, each 12 bytes and 4 more

        var result = new byte[typesStart + typesLength + added + stringsLength + names.Length];
        Array.Copy(btf, result, typesEnd);
        var at = typesEnd;
        foreach (var word in new uint[]
        {
            (uint)stringsLength, (uint)BtfKind.Int << 24, 4, 32,                                   // int: 4 bytes of 32 bits
            (uint)stringsLength + 11, (uint)BtfKind.Var << 24, (uint)count + 1, Global,            // the variable of it
        })
        {
            BtfRecords.SetU32(result, at, word);
            at += 4;
        }

        Array.Copy(btf, stringsStart, result, at, stringsLength);
        names.CopyTo(result, at + stringsLength);

        var headerLength = BtfRecords.U32(btf, 4);
        BtfRecords.SetU32(result, 12, (uint)(typesLength + added));
        BtfRecords.SetU32(result, 16, (uint)(typesStart - headerLength + typesLength + added));
        BtfRecords.SetU32(result, 20, (uint)(stringsLength + names.Length));
        return result;
    }
}
