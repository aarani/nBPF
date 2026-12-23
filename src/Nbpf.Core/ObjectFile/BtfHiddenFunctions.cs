using Nbpf.Btf;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Marks in the BTF, as static, the global functions that no other object can see (<c>__hidden</c>), as libbpf does. The verifier checks a
/// global function by itself, for any arguments its prototype allows (a pointer may be null), and a static one with the arguments it is called
/// with; libbpf's <c>usdt.bpf.h</c> relies on the second.
/// </summary>
internal static class BtfHiddenFunctions
{
    /// <summary><paramref name="btf"/> itself when the object has no such function, otherwise a rewritten copy.</summary>
    internal static byte[] Apply(byte[] btf, IElfObject elf)
    {
        var hidden = elf.Symbols
            .Where(s => s.Type == ElfSymbolType.Func && s.Binding != ElfSymbolBinding.Local
                && s.Visibility is ElfSymbolVisibility.Hidden or ElfSymbolVisibility.Internal)
            .Select(s => s.Name)
            .ToHashSet(StringComparer.Ordinal);
        if (hidden.Count == 0)
            return btf;

        byte[]? copy = null;
        foreach (var record in BtfRecords.Read(btf))
        {
            // A function's linkage is in the vlen of its info word.
            if (record.Kind != BtfKind.Func || record.Vlen != (int)BtfLinkage.Global || !hidden.Contains(BtfRecords.String(btf, BtfRecords.U32(btf, record.Offset))))
                continue;
            copy ??= (byte[])btf.Clone();
            BtfRecords.SetU32(copy, record.Offset + 4, ((uint)BtfKind.Func << 24) | (uint)BtfLinkage.Static);
        }

        return copy ?? btf;
    }
}
