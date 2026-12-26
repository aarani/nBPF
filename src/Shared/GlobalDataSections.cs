using System;
using System.Collections.Generic;
using System.Linq;
using Nbpf.Elf;

namespace Nbpf.Shared;

/// <summary>In the order the loader makes their maps.</summary>
internal enum GlobalDataKind { ReadOnly, Data, Bss, PerCpu }

/// <summary>Which sections of an object hold global data, by libbpf's rule: each becomes a map of its own.</summary>
internal static class GlobalDataSections
{
    /// <summary>What the section of this name holds, or null when it is not global data.</summary>
    internal static GlobalDataKind? Classify(string name)
    {
        // .data.rel.ro is constants with pointers in them: nothing writes to it, so it is read-only despite its name.
        if (Is(name, ".rodata") || Is(name, ".data.rel.ro"))
            return GlobalDataKind.ReadOnly;
        if (Is(name, ".data"))
            return GlobalDataKind.Data;
        if (Is(name, ".bss"))
            return GlobalDataKind.Bss;
        return Is(name, ".percpu") ? GlobalDataKind.PerCpu : null;
    }

    /// <summary>The object's global-data sections that have something in them, read-only ones first, then in the object's order.</summary>
    internal static IEnumerable<(IElfSection Section, GlobalDataKind Kind)> Of(IElfObject elf) =>
        from section in elf.Sections
        where section.Size > 0 && section.Type is ElfSectionType.ProgBits or ElfSectionType.NoBits
            && (section.Flags & ElfSectionFlags.Execute) == 0
        let kind = Classify(section.Name)
        // libbpf takes per-CPU data only from a section the file holds the bytes of.
        where kind is not null && (kind != GlobalDataKind.PerCpu || section.Type == ElfSectionType.ProgBits)
        orderby kind.Value
        select (section, kind.Value);

    private static bool Is(string name, string prefix) =>
        name.StartsWith(prefix, StringComparison.Ordinal) && (name.Length == prefix.Length || name[prefix.Length] == '.');
}
