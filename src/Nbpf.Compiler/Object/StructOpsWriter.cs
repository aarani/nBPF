using Nbpf.Btf;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Object;

// An interface implementation (struct_ops) as clang writes one and libbpf reads it: a variable of the kernel's structure in .struct_ops or .struct_ops.link,
// its data members in the section's bytes and a relocation at each function member naming the program. The variable's type is a local structure of the members the
// object sets, which a loader matches with the kernel's by name.
public static partial class ObjectWriter
{
    private static List<(StructOpsInfo Info, int Offset)> PlaceStructOps(ElfBuilder elf, BpfObjectModel obj, Dictionary<IrFunction, ElfSym> functionSymbols)
    {
        var placed = new List<(StructOpsInfo, int)>();
        var symbols = functionSymbols.Where(f => f.Key.Program is not null).ToDictionary(f => f.Key.Program!, f => f.Value);
        foreach (var group in obj.StructOps.GroupBy(s => s.Section))
        {
            var offsets = new List<(StructOpsInfo Info, int Offset)>();
            var size = 0;
            foreach (var info in group)
            {
                offsets.Add((info, size));
                size += (info.Size + 7) / 8 * 8;
            }

            var bytes = new byte[size];
            var section = new ElfSection(group.Key, ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc | ElfBuilder.ShfWrite, 8, bytes);
            var index = elf.Add(section);
            foreach (var (info, offset) in offsets)
            {
                elf.AddSymbol(new ElfSym(info.Name, ElfSymbolKind.Object, true, index, (ulong)offset, (ulong)info.Size));
                foreach (var data in info.Data)
                    data.Bytes.CopyTo(bytes, offset + data.Offset);
                // A program that did not compile has no symbol, and its diagnostics say why.
                foreach (var (_, member, program) in info.Functions)
                {
                    if (symbols.TryGetValue(program, out var symbol))
                        elf.AddRelocation(section, new ElfRel((ulong)(offset + member), symbol, ElfBuilder.RBpf64Abs64));
                }

                placed.Add((info, offset));
            }
        }

        return placed;
    }

    private static void DescribeStructOps(BtfBuilder btf, List<(StructOpsInfo Info, int Offset)> placed)
    {
        foreach (var section in placed.GroupBy(p => p.Info.Section))
        {
            var variables = new List<BtfSectionVar>();
            foreach (var (info, offset) in section)
            {
                // A function member is a pointer to a function; a loader takes its prototype from the kernel's structure.
                var members = info.Functions.Select(f => (f.Offset, Member: new BtfMemberSpec(f.Member, btf.Pointer(btf.FuncProto(0, [])), f.Offset * 8)))
                    .Concat(info.Data.Select(d => (d.Offset, Member: new BtfMemberSpec(d.Member, DataType(btf, d.Type), d.Offset * 8))))
                    .OrderBy(m => m.Offset)
                    .Select(m => m.Member)
                    .ToList();
                var structure = btf.Struct(info.Structure, info.Size, members);
                variables.Add(new BtfSectionVar(btf.Var(info.Name, structure, global: true), offset, info.Size));
            }

            btf.Datasec(section.Key, section.Max(p => p.Offset + p.Info.Size), variables);
        }
    }

    /// <summary>A data member's type: a loader compares its kind and size with the kernel's.</summary>
    private static int DataType(BtfBuilder btf, IBtfType type) => type switch
    {
        IBtfArray array => btf.Array(btf.Int("char", 1, signed: true), btf.Int("__ARRAY_SIZE_TYPE__", 4, signed: false), (int)array.Length),
        IBtfInt i => btf.Int(i.Name, (int)i.SizeBytes, i.IsSigned, i.IsBool),
        IBtfEnum e => btf.Enum(e.Name.Length > 0 ? e.Name : "__anon_enum", (int)e.SizeBytes),
        _ => btf.Int("long long", 8, signed: true),
    };
}
