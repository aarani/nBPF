using System;
using System.Collections.Generic;
using System.Linq;
using Nbpf.Btf;
using Nbpf.Elf;

namespace Nbpf.Shared;

/// <summary>
/// Fills in what an object that has not been linked leaves out of its BTF: clang writes each <c>DATASEC</c> with a size of 0, and each global
/// variable in it at offset 0 (the place is in an ELF relocation). The size comes from the ELF section and the offset from the variable's symbol, as libbpf
/// does it; without this the kernel refuses the BTF, and a global's offset cannot be read from it.
/// </summary>
internal static class BtfDatasecFixup
{
    /// <summary>A copy of <paramref name="btf"/> with every section of <paramref name="elf"/> it describes filled in, its variables in offset order.</summary>
    internal static byte[] Apply(byte[] btf, IElfObject elf)
    {
        var copy = (byte[])btf.Clone();
        var records = BtfRecords.Read(copy);
        foreach (var record in records)
        {
            if (record.Kind != BtfKind.Datasec)
                continue;
            // A section the object does not have (.ksyms, .kconfig) holds externs, which there is nothing to take a place from.
            if (elf.FindSection(BtfRecords.String(copy, BtfRecords.U32(copy, record.Offset))) is not { } section)
                continue;

            BtfRecords.SetU32(copy, record.Offset + 8, (uint)section.Size);

            var entries = new List<(uint Type, uint Offset, uint Size)>(record.Vlen);
            for (var i = 0; i < record.Vlen; i++)
            {
                var at = record.Tail + i * 12;
                var type = BtfRecords.U32(copy, at);
                var offset = BtfRecords.U32(copy, at + 4);
                // A static variable's offset is already there; so is every offset of an object that was fixed up before. A symbol of the
                // variable's name says the same or says more, and without exactly one the value stays.
                if (type > 0 && type <= records.Count && records[(int)type - 1] is { Kind: BtfKind.Var } variable
                    && SymbolOffset(elf, section, BtfRecords.String(copy, BtfRecords.U32(copy, variable.Offset))) is { } found)
                    offset = found;
                entries.Add((type, offset, BtfRecords.U32(copy, at + 8)));
            }

            var sorted = entries.OrderBy(e => e.Offset).ToList();
            for (var i = 0; i < sorted.Count; i++)
            {
                var at = record.Tail + i * 12;
                BtfRecords.SetU32(copy, at, sorted[i].Type);
                BtfRecords.SetU32(copy, at + 4, sorted[i].Offset);
                BtfRecords.SetU32(copy, at + 8, sorted[i].Size);
            }
        }

        return copy;
    }

    private static uint? SymbolOffset(IElfObject elf, IElfSection section, string name)
    {
        uint? found = null;
        foreach (var symbol in elf.Symbols)
        {
            if (symbol.SectionIndex != section.Index || symbol.Type is ElfSymbolType.Section or ElfSymbolType.Func || symbol.Name != name)
                continue;
            if (found is not null)
                return null; // two of one name: which is which cannot be told
            found = (uint)Math.Min(symbol.Value, uint.MaxValue); // too large stays too large, for the loader to refuse
        }

        return found;
    }
}
