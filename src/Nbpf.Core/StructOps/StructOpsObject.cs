using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Elf;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// One struct_ops variable of an object: an implementation of a structure of function pointers, declared in <c>.struct_ops</c> or
/// <c>.struct_ops.link</c>. <see cref="Data"/> is the variable's bytes in the object's own layout, and <see cref="Programs"/> the program each function
/// member names, by the member's byte offset there.
/// </summary>
internal sealed record StructOpsDefinition(
    string Name, string Structure, bool Link, IBtfStruct Type, byte[] Data, IReadOnlyDictionary<int, string> Programs);

/// <summary>
/// A definition in the running kernel's layout: the types it names, the map value with its data members set, and where the programs' fds go in it. For a
/// structure of a module, the type ids are in <see cref="Module"/>'s BTF, which the programs and the map are given.
/// </summary>
internal sealed record StructOpsLayout(
    int KernelTypeId, int ValueTypeId, byte[] Value, IReadOnlyList<(int Offset, string Program, int MemberIndex)> Functions, ModuleBtf? Module = null);

/// <summary>
/// Reads an object's struct_ops variables (as libbpf does) and lays them out for the running kernel, matching members by name. Pure: no syscalls.
/// </summary>
internal static class StructOpsObject
{
    private static readonly (string Section, bool Link)[] Sections = [(".struct_ops", false), (".struct_ops.link", true)];

    internal static IReadOnlyList<StructOpsDefinition> Read(IElfObject elf, IBtfTypeGraph? btf)
    {
        var definitions = new List<StructOpsDefinition>();
        foreach (var (name, link) in Sections)
        {
            if (elf.FindSection(name) is not { } section)
                continue;
            if (btf?.Find(name, BtfKind.Datasec) is not IBtfDatasec datasec)
                throw new InvalidDataException($"The object has a {name} section but no BTF that describes it.");

            foreach (var variable in datasec.Variables)
            {
                var variableName = variable.Variable.Name;
                if (Strip(variable.Variable.Type) is not IBtfStruct type)
                    throw new InvalidDataException($"'{variableName}' in {name} is not a structure.");
                // Against what the section holds, not the size it says: a NOBITS section has a size and no bytes.
                if (type.SizeBytes < 0 || variable.Offset + (ulong)type.SizeBytes > (ulong)section.Data.Length)
                    throw new InvalidDataException($"'{variableName}' does not fit its section, {name}.");

                var data = section.Data.AsSpan((int)variable.Offset, type.SizeBytes).ToArray();
                var programs = new Dictionary<int, string>();
                foreach (var relocation in section.Relocations)
                {
                    if (relocation.Offset < variable.Offset || relocation.Offset >= variable.Offset + (ulong)type.SizeBytes)
                        continue;
                    programs[(int)(relocation.Offset - variable.Offset)] = ProgramAt(elf, relocation, variableName);
                }

                // As libbpf: "tcp_congestion_ops___local" is a program's own declaration of tcp_congestion_ops.
                var flavor = type.Name.IndexOf("___", StringComparison.Ordinal);
                var structure = flavor > 0 ? type.Name[..flavor] : type.Name;
                definitions.Add(new StructOpsDefinition(variableName, structure, link, type, data, programs));
            }
        }

        return definitions;
    }

    private static string ProgramAt(IElfObject elf, in ElfRelocation relocation, string variable)
    {
        if (relocation.SymbolIndex >= elf.Symbols.Count)
            throw new InvalidDataException($"A relocation of '{variable}' names a symbol outside the symbol table.");
        var symbol = elf.Symbols[(int)relocation.SymbolIndex];
        if (symbol.Type == ElfSymbolType.Func)
            return symbol.Name;
        // A static function is referred to by its section and place.
        foreach (var candidate in elf.Symbols)
        {
            if (candidate.Type == ElfSymbolType.Func && candidate.SectionIndex == symbol.SectionIndex && candidate.Value == symbol.Value)
                return candidate.Name;
        }

        throw new InvalidDataException($"A member of '{variable}' points at '{symbol.Name}', which is not a program.");
    }

    internal static StructOpsLayout Layout(StructOpsDefinition definition, KernelTypes types)
    {
        var (name, structure) = (definition.Name, definition.Structure);
        // As libbpf: the map's value type, which the kernel declares where the structure may be implemented, says whose BTF has both, the kernel's or a module's.
        var module = types.Find("bpf_struct_ops_" + structure, BtfKind.Struct)?.Module;
        var kernel = module?.Btf ?? types.Vmlinux;
        if (kernel.Find(structure, BtfKind.Struct) is not IBtfStruct type)
            throw new InvalidOperationException($"'{name}': the running kernel's BTF has no 'struct {structure}'. {types.ModulesSearched}");
        // The map's value is the structure inside the kernel's own bookkeeping, which it declares for each structure BPF may implement.
        if (kernel.Find("bpf_struct_ops_" + structure, BtfKind.Struct) is not IBtfStruct value ||
            value.Members.Where(m => Strip(m.Type)?.Id == type.Id).ToList() is not [var data])
            throw new BpfFeatureUnsupportedException($"implementing 'struct {structure}' with BPF (struct_ops)", errno: 95);

        var bytes = new byte[value.SizeBytes];
        var dataOffset = (int)data.BitOffset / 8;
        var functions = new List<(int, string, int)>();
        var placed = 0;
        foreach (var member in definition.Type.Members)
        {
            var offset = (int)member.BitOffset / 8;
            var local = Strip(member.Type) ?? throw new InvalidDataException($"'{name}': member '{member.Name}' has no type.");
            var size = member.BitfieldSize != 0 ? (member.BitfieldSize + 7) / 8 : SizeOf(local);
            if (offset < 0 || size < 0 || (long)offset + size > definition.Data.Length)
                throw new InvalidDataException($"'{name}': member '{member.Name}' does not fit the variable, which is {definition.Data.Length} bytes.");
            var content = definition.Data.AsSpan(offset, size);
            var zero = content.IndexOfAnyExcept((byte)0) < 0;
            var program = definition.Programs.GetValueOrDefault(offset);
            if (program is not null)
                placed++;

            var index = -1;
            for (var i = 0; i < type.Members.Count && member.Name.Length > 0; i++)
            {
                if (type.Members[i].Name == member.Name)
                {
                    index = i;
                    break;
                }
            }

            // What the object declares and leaves unset need not be in this kernel.
            if (program is null && zero)
                continue;
            if (index < 0)
                throw new InvalidOperationException($"'{name}' sets '{member.Name}', which 'struct {structure}' of the running kernel does not have.");

            var theirs = type.Members[index];
            var kernelType = Strip(theirs.Type)!;
            var kernelOffset = dataOffset + (int)theirs.BitOffset / 8;
            if (local is IBtfPtr)
            {
                if (program is null)
                    throw new InvalidOperationException($"'{name}' sets the pointer '{member.Name}'; only a function can be given to a pointer.");
                if (kernelType is not IBtfPtr pointer || Strip(pointer.Pointee) is not IBtfFuncProto)
                    throw new InvalidOperationException($"'{name}': '{member.Name}' of 'struct {structure}' is not a function in the running kernel.");
                functions.Add((kernelOffset, program, index));
                continue;
            }

            if (member.BitfieldSize != 0 || theirs.BitfieldSize != 0 || Shape(local) != Shape(kernelType) || SizeOf(kernelType) != size)
                throw new InvalidOperationException($"'{name}': '{member.Name}' of 'struct {structure}' is not of the same type in the running kernel.");
            content.CopyTo(bytes.AsSpan(kernelOffset, size));
        }

        if (placed != definition.Programs.Count)
            throw new InvalidDataException($"'{name}' has a relocation that is at no member of 'struct {structure}'.");

        return new StructOpsLayout(type.Id, value.Id, bytes, functions, module);
    }

    /// <summary>
    /// How far a member's type is followed, through modifiers and through arrays of arrays (libbpf's MAX_RESOLVE_DEPTH). The object's BTF is what it says it is: a
    /// chain may be longer than any compiler writes. (One that comes back to itself is refused when the BTF is read.)
    /// </summary>
    private const int MaxTypeDepth = 32;

    private static InvalidDataException TooDeep(IBtfType? type) =>
        new($"The object's BTF type {type?.Id} does not come to an end within {MaxTypeDepth} steps.");

    private static IBtfType? Strip(IBtfType? type)
    {
        for (var depth = 0; depth < MaxTypeDepth; depth++)
        {
            switch (type)
            {
                case IBtfTypedef typedef: type = typedef.Target; break;
                case IBtfQualifier qualifier: type = qualifier.Target; break;
                case IBtfTypeTag tag: type = tag.Target; break;
                default: return type;
            }
        }

        throw TooDeep(type);
    }

    /// <summary>What two member types must agree on for bytes to mean the same, sizes aside.</summary>
    private static int Shape(IBtfType type) => type.Kind switch
    {
        BtfKind.Int or BtfKind.Enum or BtfKind.Enum64 => 0,
        _ => (int)type.Kind,
    };

    private static int SizeOf(IBtfType? type, int depth = 0) => Strip(type) switch
    {
        IBtfInt i => i.SizeBytes,
        IBtfEnum e => e.SizeBytes,
        IBtfEnum64 e => e.SizeBytes,
        IBtfFloat f => f.SizeBytes,
        IBtfStruct s => s.SizeBytes,
        IBtfUnion u => u.SizeBytes,
        IBtfArray a => ArraySize(a, depth),
        IBtfPtr => 8,
        _ => 0,
    };

    private static int ArraySize(IBtfArray array, int depth)
    {
        if (depth >= MaxTypeDepth)
            throw TooDeep(array);
        var element = SizeOf(array.ElementType, depth + 1);
        var size = (long)array.Length * element;
        return size is >= 0 and <= int.MaxValue ? (int)size : throw new InvalidDataException($"The object's BTF type {array.Id} is an array of {array.Length} elements of {element} bytes.");
    }
}
