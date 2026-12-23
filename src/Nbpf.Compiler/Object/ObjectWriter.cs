using System.Buffers.Binary;
using System.Text;
using Nbpf.Btf;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Core.Insns;

namespace Nbpf.Compiler.Object;

/// <summary>
/// Assembles compiled functions into a BPF object file the loader can read: program sections, <c>.text</c>
/// for the functions they call, <c>.maps</c> with BTF map definitions, <c>.rodata</c>/<c>.data</c>/<c>.bss</c>,
/// <c>license</c>, <c>.BTF</c> and <c>.BTF.ext</c>, symbols, and the relocations that name maps, globals
/// and call targets. The shape follows clang's, which is the shape the loader (and libbpf) expects.
/// </summary>
public static class ObjectWriter
{
    private const int MapDefinitionSize = 32; // four pointers, as in a libbpf map struct

    /// <summary>A map's definition: four pointers (type, key, value, max_entries), and a fifth, map_flags, for the maps that need creation flags.</summary>
    private static int DefinitionSize(MapInfo map) => map.Flags != 0 ? MapDefinitionSize + 8 : MapDefinitionSize;

    private static int DefinitionOffset(IReadOnlyList<MapInfo> maps, int index) => maps.Take(index).Sum(DefinitionSize);
    private const int MapTypeHash = 1, MapTypeArray = 2, MapTypeProgArray = 3, MapTypeRingBuf = 27;

    /// <summary>Writes the object, or returns null with the reason in <paramref name="diagnostics"/>.</summary>
    public static byte[]? Write(CompiledModule module, BpfObjectModel obj, DiagnosticBag diagnostics)
    {
        var elf = new ElfBuilder();
        var btf = new BtfBuilder();
        var ext = new BtfExtBuilder(btf);
        var types = new BtfTypes(btf);
        var sources = new SourceText();

        // ---- code sections: programs by section name, then .text for whatever they call
        var groups = module.Functions
            .GroupBy(f => f.Source.Program?.Section ?? ".text")
            .OrderBy(g => g.Key == ".text")
            .ToList();
        // Programs, maps, globals and externs are found by their names; every other symbol is given a name none of them has.
        var taken = new HashSet<string>(
            [.. obj.Programs.Select(p => p.Method.Name), .. obj.Maps.Select(m => m.Name), .. obj.Globals.Select(g => g.Name)], StringComparer.Ordinal);
        foreach (var relocation in module.Functions.SelectMany(f => f.Relocations))
        {
            if (relocation.Kind == RelocKind.Kfunc && relocation.Target is string kfunc && !taken.Add(kfunc)
                && (obj.Programs.Any(p => p.Method.Name == kfunc) || obj.FindMap(kfunc) is not null || obj.FindGlobal(kfunc) is not null))
            {
                diagnostics.Error(DiagnosticCodes.AmbiguousName,
                    $"'{obj.Name}.{kfunc}' has the name of a kernel function the object calls, and one object cannot have both: rename it.", null);
                return null;
            }

            if (relocation.Target is KernelVariable variable)
                taken.Add(variable.Name);
        }

        string Unused(string name)
        {
            var candidate = name;
            for (var i = 2; !taken.Add(candidate); i++)
                candidate = $"{name}_{i}";
            return candidate;
        }

        // Overloads, and classes of one simple name, would otherwise share a subprogram's name.
        var names = module.Functions.ToDictionary(
            f => f.Source, f => f.Source.Program is not null ? SymbolName(f.Source) : Unused(SymbolName(f.Source)));
        var placed = new Dictionary<CompiledFunction, (ElfSection Section, ulong Offset)>();
        var functionSymbols = new Dictionary<IrFunction, ElfSym>();
        var codeSections = new List<(ElfSection Section, List<CompiledFunction> Functions)>();
        foreach (var group in groups)
        {
            var bytes = new List<byte>();
            var section = new ElfSection(group.Key, ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc | ElfBuilder.ShfExec, 8, []);
            var functions = group.ToList();
            foreach (var function in functions)
            {
                placed[function] = (section, (ulong)bytes.Count);
                bytes.AddRange(Encode(function.Instructions));
            }

            section.Data = [.. bytes];
            var index = elf.Add(section);
            foreach (var function in functions)
            {
                var (_, offset) = placed[function];
                functionSymbols[function.Source] = elf.AddSymbol(new ElfSym(
                    names[function.Source], ElfSymbolKind.Func, global: function.Source.Program is not null,
                    index, offset, (ulong)function.Instructions.Length * 8));
            }

            codeSections.Add((section, functions));
        }

        // ---- global data
        var globalSymbols = new Dictionary<GlobalInfo, ElfSym>();
        var sections = new Dictionary<string, (List<byte> Bytes, ulong Align, ulong Size)>();
        var placedGlobals = new List<(GlobalInfo Global, string Section, int Offset, int Size)>();
        foreach (var global in obj.Globals)
        {
            var size = global.Literal?.Length ?? TypeLayouts.Of(global.Type!, out _)?.Size ?? 8;
            var alignment = global.Literal is null ? (ulong)size : 1;
            var name = global.ReadOnly ? ".rodata" : global.Initial is not (null or 0) ? ".data" : ".bss";
            var (bytes, align, current) = sections.GetValueOrDefault(name, ([], 1, 0));
            var offset = (int)((current + alignment - 1) / alignment * alignment);
            if (name != ".bss")
            {
                bytes.AddRange(new byte[offset - bytes.Count]);
                var value = new byte[8];
                BinaryPrimitives.WriteInt64LittleEndian(value, global.Initial ?? 0);
                bytes.AddRange(global.Literal ?? value.AsSpan(0, size).ToArray());
            }

            sections[name] = (bytes, Math.Max(align, alignment), (ulong)(offset + size));
            placedGlobals.Add((global, name, offset, size));
        }

        var dataIndex = new Dictionary<string, int>();
        foreach (var name in new[] { ".rodata", ".data", ".bss" })
        {
            if (!sections.TryGetValue(name, out var s))
                continue;

            var flags = ElfBuilder.ShfAlloc | (name == ".rodata" ? 0 : ElfBuilder.ShfWrite);
            var section = name == ".bss"
                ? new ElfSection(name, ElfBuilder.ShtNoBits, flags, s.Align, []) { NoBitsSize = s.Size }
                : new ElfSection(name, ElfBuilder.ShtProgBits, flags, s.Align, [.. s.Bytes]);
            dataIndex[name] = elf.Add(section);
        }

        foreach (var (global, section, offset, size) in placedGlobals)
        {
            globalSymbols[global] = elf.AddSymbol(new ElfSym(global.Name, ElfSymbolKind.Object, true, dataIndex[section], (ulong)offset, (ulong)size));
        }

        // ---- maps
        var mapSymbols = new Dictionary<MapInfo, ElfSym>();
        if (obj.Maps.Count > 0)
        {
            var maps = new ElfSection(".maps", ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc | ElfBuilder.ShfWrite, 8, new byte[obj.Maps.Sum(DefinitionSize)]);
            var index = elf.Add(maps);
            for (var i = 0; i < obj.Maps.Count; i++)
            {
                mapSymbols[obj.Maps[i]] = elf.AddSymbol(new ElfSym(obj.Maps[i].Name, ElfSymbolKind.Object, true, index, (ulong)DefinitionOffset(obj.Maps, i), (ulong)DefinitionSize(obj.Maps[i])));
            }
        }

        // ---- license
        var license = Encoding.ASCII.GetBytes(obj.License + "\0");
        var licenseIndex = elf.Add(new ElfSection("license", ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc | ElfBuilder.ShfWrite, 1, license));
        elf.AddSymbol(new ElfSym(Unused("_license"), ElfSymbolKind.Object, true, licenseIndex, 0, (ulong)license.Length));

        // The address of a function (a callback) is relocated against .text itself, with the function's offset in the instruction: libbpf takes a
        // function's own symbol for an address only where it is global.
        ElfSym? text = null;
        ElfSym Address(ElfSection section, ulong instruction, ElfSym function)
        {
            BinaryPrimitives.WriteInt32LittleEndian(section.Data.AsSpan((int)instruction + 4), (int)function.Value);
            return text ??= elf.AddSymbol(new ElfSym("", ElfSymbolKind.Section, global: false, function.Section, 0, 0));
        }

        // A kernel function is an undefined symbol; the loader finds it in the running kernel by name.
        var kfuncs = new SortedDictionary<string, ElfSym>(StringComparer.Ordinal);
        ElfSym Kfunc(string name) =>
            kfuncs.TryGetValue(name, out var symbol) ? symbol : kfuncs[name] = elf.AddSymbol(new ElfSym(name, ElfSymbolKind.NoType, global: true, 0, 0, 0));

        // So is a kernel variable ([Ksym]).
        var ksyms = new SortedDictionary<string, (KernelVariable Variable, ElfSym Symbol)>(StringComparer.Ordinal);
        ElfSym Ksym(KernelVariable variable) =>
            (ksyms.TryGetValue(variable.Name, out var known) ? known : ksyms[variable.Name] = (variable, elf.AddSymbol(new ElfSym(variable.Name, ElfSymbolKind.NoType, global: true, 0, 0, 0)))).Symbol;

        // ---- relocations
        foreach (var (section, functions) in codeSections)
        {
            foreach (var function in functions)
            {
                var (_, baseOffset) = placed[function];
                foreach (var relocation in function.Relocations.Where(r => !r.Kind.IsCore()))
                {
                    var (symbol, type) = relocation.Target switch
                    {
                        MapInfo map when mapSymbols.TryGetValue(map, out var s) => (s, ElfBuilder.RBpf6464),
                        GlobalInfo global when globalSymbols.TryGetValue(global, out var s) => (s, ElfBuilder.RBpf6464),
                        IrFunction callee when functionSymbols.TryGetValue(callee, out var s) && relocation.Kind == RelocKind.Function => (Address(section, baseOffset + (ulong)relocation.Index * 8, s), ElfBuilder.RBpf6464),
                        IrFunction callee when functionSymbols.TryGetValue(callee, out var s) => (s, ElfBuilder.RBpf6432),
                        string name when relocation.Kind == RelocKind.Kfunc => (Kfunc(name), ElfBuilder.RBpf6432),
                        KernelVariable variable => (Ksym(variable), ElfBuilder.RBpf6464),
                        _ => (null, 0u),
                    };
                    if (symbol is null)
                    {
                        diagnostics.Error(DiagnosticCodes.BackendLimit,
                            $"'{function.Name}' refers to {relocation}, which is not part of the object being written.", null);
                        return null;
                    }

                    elf.AddRelocation(section, new ElfRel(baseOffset + (ulong)relocation.Index * 8, symbol, type));
                }
            }
        }

        // ---- BTF
        try
        {
            DescribeMaps(btf, types, obj);
            DescribeGlobals(btf, types, placedGlobals);
            var kernelStructs = DescribeKernelStructs(btf, codeSections);
            DescribeFunctions(btf, ext, types, codeSections, names, sources, kernelStructs);
            DescribeExterns(btf, types, kfuncs.Keys, ksyms.Values.Select(k => k.Variable));
        }
        catch (NotSupportedException e)
        {
            diagnostics.Error(DiagnosticCodes.BackendLimit, $"cannot describe the object in BTF: {e.Message}", null);
            return null;
        }

        // .BTF.ext names its strings in .BTF's table, so it is built first: building it adds them.
        var extBytes = ext.Build();
        elf.Add(new ElfSection(".BTF", ElfBuilder.ShtProgBits, 0, 4, btf.Build()));
        elf.Add(new ElfSection(".BTF.ext", ElfBuilder.ShtProgBits, 0, 4, extBytes));
        return elf.Build();
    }

    /// <summary>
    /// The ELF symbol for a function: a program is its method's name, anything it calls is qualified by its type. A callee whose name is taken gets a
    /// number after it when the object is written.
    /// </summary>
    internal static string SymbolName(IrFunction function) =>
        function.Program is not null ? function.Method.Name : function.Name.Replace('.', '_');

    private static byte[] Encode(BpfInsn[] instructions)
    {
        var bytes = new byte[instructions.Length * 8];
        for (var i = 0; i < instructions.Length; i++)
        {
            var span = bytes.AsSpan(i * 8);
            span[0] = instructions[i].OpCode;
            span[1] = instructions[i].Regs;
            BinaryPrimitives.WriteInt16LittleEndian(span[2..], instructions[i].Offset);
            BinaryPrimitives.WriteInt32LittleEndian(span[4..], instructions[i].Imm);
        }

        return bytes;
    }

    // ------------------------------------------------------------------ BTF

    /// <summary>Each map as libbpf's idiom: a struct of pointers whose types carry the attributes.</summary>
    private static void DescribeMaps(BtfBuilder btf, BtfTypes types, BpfObjectModel obj)
    {
        if (obj.Maps.Count == 0)
            return;

        var variables = new List<BtfSectionVar>();
        for (var i = 0; i < obj.Maps.Count; i++)
        {
            var map = obj.Maps[i];
            var mapType = map.Kind switch { MapKind.ProgramArray => MapTypeProgArray, MapKind.RingBuffer => MapTypeRingBuf, MapKind.Queue or MapKind.Stack => KernelSurface.SequenceMaps.Values.First(m => m.Kind == map.Kind).BpfType, var keyed => KernelSurface.KeyedMaps.Values.First(m => m.Kind == keyed).BpfType };
            // A ring buffer has no keys or values: its size is all there is.
            BtfMemberSpec[] members = map.Kind == MapKind.RingBuffer
                ?
                [
                    new BtfMemberSpec("type", btf.Pointer(btf.Array(types.Int32, types.ArrayIndex, mapType)), 0),
                    new BtfMemberSpec("max_entries", btf.Pointer(btf.Array(types.Int32, types.ArrayIndex, map.MaxEntries)), 64),
                ]
                : map.Kind is MapKind.Queue or MapKind.Stack
                ?
                [
                    // Values and no keys: a key_size of 0, which is what leaving "key" out says.
                    new BtfMemberSpec("type", btf.Pointer(btf.Array(types.Int32, types.ArrayIndex, mapType)), 0),
                    new BtfMemberSpec("value", btf.Pointer(types.For(map.Value)), 64),
                    new BtfMemberSpec("max_entries", btf.Pointer(btf.Array(types.Int32, types.ArrayIndex, map.MaxEntries)), 128),
                ]
                :
                [
                    new BtfMemberSpec("type", btf.Pointer(btf.Array(types.Int32, types.ArrayIndex, mapType)), 0),
                    new BtfMemberSpec("key", btf.Pointer(types.For(map.Key)), 64),
                    new BtfMemberSpec("value", btf.Pointer(types.For(map.Value)), 128),
                    new BtfMemberSpec("max_entries", btf.Pointer(btf.Array(types.Int32, types.ArrayIndex, map.MaxEntries)), 192),
                ];
            if (map.Flags != 0)
                // The creation flags, as libbpf's __uint(map_flags, N) writes them: a pointer to an array of N ints. A trie's BPF_F_NO_PREALLOC (1) is here whether the program asked or not.
                members = [.. members, new BtfMemberSpec("map_flags", btf.Pointer(btf.Array(types.Int32, types.ArrayIndex, checked((int)map.Flags))), members[^1].BitOffset + 64)];
            var definition = btf.Struct("", DefinitionSize(map), members);
            variables.Add(new BtfSectionVar(btf.Var(map.Name, definition, global: true), DefinitionOffset(obj.Maps, i), DefinitionSize(map)));
        }

        btf.Datasec(".maps", obj.Maps.Sum(DefinitionSize), variables);

        // A ring buffer's definition has no room for what it carries (libbpf would give the map a value size, which the kernel refuses for one), so the event's type says it
        // instead: the struct is tagged with the map's name, and a host reads the tag to type the buffer.
        foreach (var map in obj.Maps)
            if (map.Kind == MapKind.RingBuffer && map.CarriesOneEvent)
                btf.DeclTag(RingBufferEventTag + map.Name, types.For(map.Value));
    }

    /// <summary>The text of the decl tag on the event struct of a <c>RingBuffer&lt;TEvent&gt;</c>, before the map's name.</summary>
    internal const string RingBufferEventTag = "nbpf:ringbuf:";

    private static void DescribeGlobals(BtfBuilder btf, BtfTypes types, List<(GlobalInfo Global, string Section, int Offset, int Size)> placed)
    {
        foreach (var section in placed.GroupBy(p => p.Section))
        {
            var variables = new List<BtfSectionVar>();
            foreach (var (global, _, offset, size) in section)
            {
                var type = global.Literal is { } text ? btf.Array(btf.Int("char", 1, signed: true), btf.Int("__ARRAY_SIZE_TYPE__", 4, signed: false), text.Length) : types.For(global.Type!);
                variables.Add(new BtfSectionVar(btf.Var(global.Name, global.ReadOnly ? btf.Const(type) : type, global: true), offset, size));
            }

            btf.Datasec(section.Key, section.Max(p => p.Offset + p.Size), variables);
        }
    }

    /// <summary>
    /// The kernel structures the program reads, as CO-RE local types: each a struct of only the members touched, each at the
    /// offset the generated accessor names (the pinned kernel's, which the loader's relocation replaces). A relocation's access
    /// string is the index of its member in that struct, so the order is by offset and the same for every function.
    /// </summary>
    private static Dictionary<string, (int TypeId, Dictionary<string, int> MemberIndex)> DescribeKernelStructs(
        BtfBuilder btf, List<(ElfSection Section, List<CompiledFunction> Functions)> codeSections)
    {
        var reads = codeSections.SelectMany(s => s.Functions)
            .SelectMany(f => f.Relocations)
            .Where(r => r.Kind.IsCore())
            .Select(r => r.Target)
            .OfType<KernelFieldRead>()
            .GroupBy(r => r.Field.Struct);
        var result = new Dictionary<string, (int, Dictionary<string, int>)>();

        // What a pointer or an embedded structure names is an empty struct of that name: a CO-RE matcher compares the kinds of a member's
        // type with the kernel's (struct against struct, any pointer against any pointer, an enum by its name), not the contents.
        var empties = new Dictionary<string, int>(StringComparer.Ordinal);
        int Empty(string name) => empties.TryGetValue(name, out var id) ? id : empties[name] = btf.Struct(name, 0, []);

        // One element, or the whole member: its type, whatever the member is.
        int Element(KernelFieldKind kind, KernelFieldRead r) => kind switch
        {
            KernelFieldKind.Pointer => btf.Pointer(r.Field.Other switch
            {
                "void" => 0,
                "int" => btf.Int("int", 4, true),
                _ => Empty(r.Field.Other!),
            }),
            KernelFieldKind.Address => Empty(r.Field.Other!),
            // A 64-bit enum is an ENUM64 in the kernel, which only 6.0 and newer read; the local type is a 32-bit ENUM of the same name,
            // which is a compatible kind and one every kernel accepts. The read's width comes from the accessor's C# type, not from this.
            KernelFieldKind.Enum => btf.Enum(r.Field.Other!, Math.Min(r.Size, 4)),
            _ => KernelScalar(btf, r.Size, r.Signed),
        };
        int MemberType(KernelFieldRead r) => r.Field.Kind == KernelFieldKind.Array
            ? btf.Array(Element(r.Field.ElementKind, r), btf.Int("__ARRAY_SIZE_TYPE__", 4, false), r.Field.Length)
            : Element(r.Field.Kind == KernelFieldKind.Bits ? KernelFieldKind.Scalar : r.Field.Kind, r);

        // Offsets in bits: a bit-field's is its own; everything else is a byte offset.
        static int BitOffsetOf(KernelFieldRead r) => r.Field.Kind == KernelFieldKind.Bits ? r.Field.Offset : r.Field.Offset * 8;
        static int EndByte(KernelFieldRead r) => r.Field.Kind switch
        {
            KernelFieldKind.Bits => (r.Field.Offset + r.Field.Length + 7) / 8,
            KernelFieldKind.Array => r.Field.Offset + Math.Max(r.Size, r.Field.ElementSize) * Math.Max(1, r.Field.Length),
            _ => r.Field.Offset + r.Size,
        };

        foreach (var group in reads)
        {
            var members = group.GroupBy(r => r.Field.Member).Select(g => g.First()).OrderBy(BitOffsetOf).ToList();
            var specs = members.Select(r => new BtfMemberSpec(r.Field.Member, MemberType(r), BitOffsetOf(r), r.Field.Kind == KernelFieldKind.Bits ? r.Field.Length : 0)).ToList();
            var size = members.Max(EndByte);
            var id = btf.Struct(group.Key, size, specs);
            result[group.Key] = (id, members.Select((r, i) => (r.Field.Member, i)).ToDictionary(p => p.Member, p => p.i));
        }

        // A type asked for by id alone is an empty struct of its name: the loader matches it by name.
        foreach (var named in codeSections.SelectMany(s => s.Functions).SelectMany(f => f.Relocations).Select(r => r.Target).OfType<string>().Distinct())
        {
            if (!result.ContainsKey(named))
                result[named] = (Empty(named), []);
        }

        return result;
    }

    private static int KernelScalar(BtfBuilder btf, int size, bool signed) => (size, signed) switch
    {
        (1, true) => btf.Int("char", 1, true),
        (1, false) => btf.Int("unsigned char", 1, false),
        (2, true) => btf.Int("short", 2, true),
        (2, false) => btf.Int("unsigned short", 2, false),
        (4, true) => btf.Int("int", 4, true),
        (4, false) => btf.Int("unsigned int", 4, false),
        (_, true) => btf.Int("long long", 8, true),
        _ => btf.Int("unsigned long long", 8, false),
    };

    /// <summary>
    /// The kernel functions the object calls, each an extern function with the pinned kernel's prototype, and the kernel variables it uses, each an extern
    /// variable of the declared type: all listed in <c>.ksyms</c> as libbpf expects.
    /// </summary>
    private static void DescribeExterns(BtfBuilder btf, BtfTypes declared, IEnumerable<string> names, IEnumerable<KernelVariable> variables)
    {
        var types = new Dictionary<IBtfType, int>(ReferenceEqualityComparer.Instance);
        int Convert(IBtfType? type)
        {
            while (type is IBtfTypedef or IBtfQualifier or IBtfTypeTag)
                type = type switch { IBtfTypedef t => t.Target, IBtfQualifier q => q.Target, _ => ((IBtfTypeTag)type).Target };
            if (type is null)
                return 0;
            if (types.TryGetValue(type, out var known))
                return known;
            // A structure is only its name here: what libbpf compares is the kinds and names, not the members.
            return types[type] = type switch
            {
                IBtfInt i => btf.Int(i.Name, (int)i.SizeBytes, i.IsSigned, i.IsBool),
                IBtfPtr p => btf.Pointer(Convert(p.Pointee)),
                IBtfStruct or IBtfFwd => btf.Struct(type.Name, 0, []),
                IBtfUnion => btf.Union(type.Name),
                IBtfEnum e => btf.Enum(e.Name.Length > 0 ? e.Name : "__anon_enum", (int)e.SizeBytes),
                IBtfEnum64 => btf.Int("unsigned long long", 8, false),
                IBtfFuncProto f => btf.FuncProto(Convert(f.ReturnType), [.. f.Params.Select(a => (a.Name, Convert(a.Type)))]),
                _ => throw new NotSupportedException($"a kfunc prototype with a {type.Kind}"),
            };
        }

        var functions = names.Select(name =>
        {
            var proto = KernelPrototypes.Find(name)[0].Proto;
            var parameters = proto.Params.Select(a => (a.Name, Convert(a.Type))).ToList();
            return new BtfSectionVar(btf.ExternFunc(name, btf.FuncProto(Convert(proto.ReturnType), parameters)), 0, 0);
        }).ToList();
        functions.AddRange(variables.Select(v => new BtfSectionVar(
            btf.ExternVar(v.Name, declared.Extern(v.Type)), 0, TypeLayouts.Of(v.Type, out _)?.Size ?? 0)));
        if (functions.Count > 0)
            btf.Datasec(".ksyms", 0, functions);
    }

    private static void DescribeFunctions(
        BtfBuilder btf, BtfExtBuilder ext, BtfTypes types,
        List<(ElfSection Section, List<CompiledFunction> Functions)> codeSections, Dictionary<IrFunction, string> names, SourceText sources,
        Dictionary<string, (int TypeId, Dictionary<string, int> MemberIndex)> kernelStructs)
    {
        foreach (var (section, functions) in codeSections)
        {
            var funcInfo = new List<(uint, int)>();
            var lineInfo = new List<(uint, string, string, int, int)>();
            var coreInfo = new List<(uint, int, string, uint)>();
            uint offset = 0;
            foreach (var function in functions)
            {
                foreach (var relocation in function.Relocations.Where(r => r.Kind.IsCore()))
                {
                    if (relocation.Target is TypeSig local) // the id of one of the program's own types, in the instruction
                    {
                        var localId = types.For(local);
                        BinaryPrimitives.WriteInt32LittleEndian(section.Data.AsSpan((int)offset + relocation.Index * 8 + 4), localId);
                        coreInfo.Add((offset + (uint)relocation.Index * 8, localId, "0", relocation.Kind.CoreKind()));
                        continue;
                    }

                    if (relocation.Target is string named) // a type's id: the type itself, with no member
                    {
                        coreInfo.Add((offset + (uint)relocation.Index * 8, kernelStructs[named].TypeId, "0", relocation.Kind.CoreKind()));
                        continue;
                    }

                    var read = (KernelFieldRead)relocation.Target;
                    var (typeId, index) = kernelStructs[read.Field.Struct];
                    coreInfo.Add((offset + (uint)relocation.Index * 8, typeId, $"0:{index[read.Field.Member]}", relocation.Kind.CoreKind()));
                }

                var method = function.Source.Method;
                // A program on a kernel function takes one parameter, its context, whatever its C# method declares (the rest are read from it).
                var parameters = function.Source.Program is { Kind: var kind } && ProgramParameters.IsOnKernelFunction(kind)
                    ? [("ctx", kind == ProgramKind.Kprobe ? btf.Pointer(0) : btf.Pointer(btf.Int("unsigned long long", 8, false)))]
                    : method.Signature.Parameters
                        .Select((p, i) => (method.ParameterNames[i], ParameterType(btf, types, p)))
                        .ToList();
                var returns = method.Signature.ReturnType.IsVoid() ? 0 : Try(types, method.Signature.ReturnType) ?? btf.Int("long long", 8, true);
                var proto = btf.FuncProto(returns, parameters);
                var id = btf.Func(names[function.Source], proto, global: function.Source.Program is not null);
                funcInfo.Add((offset, id));

                SourceLocation? last = null;
                for (var slot = 0; slot < function.Lines.Length; slot++)
                {
                    // The first record of a function must be at its first instruction, whatever has a line.
                    var line = function.Lines[slot] ?? (slot == 0 ? function.Lines.FirstOrDefault(l => l is not null) : null);
                    if (line is not { } location || (last is { } previous && previous == location))
                        continue;

                    lineInfo.Add((offset + (uint)slot * 8, location.File, sources.Line(location), location.Line, location.Column));
                    last = location;
                }

                offset += (uint)function.Instructions.Length * 8;
            }

            ext.AddFunctions(section.Name, funcInfo);
            ext.AddLines(section.Name, lineInfo);
            ext.AddCoreRelocations(section.Name, coreInfo);
        }
    }

    private static int ParameterType(BtfBuilder btf, BtfTypes types, TypeSig parameter) =>
        parameter is NamedSig { FullName: "Nbpf.Kernel.XdpContext" }
            ? btf.Pointer(types.XdpMd())
            : parameter is NamedSig { FullName: "Nbpf.Kernel.SkBuffContext" }
            ? btf.Pointer(types.SkBuff())
            : TracepointFields.EventOf(parameter) is not null
                ? btf.Pointer(0)
            : parameter is NamedSig { FullName: "Nbpf.Kernel.TracepointContext" }
                ? btf.Pointer(0) // void *, as clang writes a tracepoint program's context
                : Try(types, parameter) ?? btf.Int("unsigned long long", 8, false); // a Packet is two registers: described as one 64-bit word

    private static int? Try(BtfTypes types, TypeSig type)
    {
        try
        {
            return types.For(type);
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>The text of source lines, for <c>line_info</c>, read from the files the PDB names.</summary>
    private sealed class SourceText
    {
        private readonly Dictionary<string, string[]?> _files = [];

        internal string Line(SourceLocation location)
        {
            if (!_files.TryGetValue(location.File, out var lines))
                _files[location.File] = lines = File.Exists(location.File) ? File.ReadAllLines(location.File) : null;

            return lines is not null && location.Line >= 1 && location.Line <= lines.Length ? lines[location.Line - 1].Trim() : "<source not available>";
        }
    }
}
