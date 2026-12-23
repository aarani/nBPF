namespace Nbpf.Btf;

/// <summary>
/// One BTF-defined map decoded from a ".maps" datasec. Numeric fields carry the raw
/// linux/bpf.h values (BPF_MAP_TYPE_*, BPF_F_*); this library deliberately has no
/// syscall-layer enums to hand out — the loader owns that mapping.
/// <see cref="Pinning"/> is <c>LIBBPF_PIN_BY_NAME</c> (1) for a map to be pinned by its name, 0 for one that is not.
/// <see cref="KeySize"/>/<see cref="ValueSize"/> are 0 when the definition supplies
/// neither a size nor a type (legitimate for e.g. ringbuf maps).
/// </summary>
public readonly record struct BtfMapDef(
    string Name,
    uint MapType,
    uint MaxEntries,
    uint KeySize,
    uint ValueSize,
    IBtfType? KeyType,
    IBtfType? ValueType,
    uint MapFlags,
    uint Pinning = 0)
{
    /// <summary><c>map_extra</c>: what a few map types take beyond the rest, such as a bloom filter's number of hashes or an arena's user address. 0 when not given.</summary>
    public ulong MapExtra { get; init; }

    /// <summary>
    /// What each element of the <c>values</c> member points at: the definition of the inner maps of a map-of-maps, or the prototype of the programs of a
    /// program array. Null without <c>values</c>.
    /// </summary>
    public IBtfType? ValuesType { get; init; }

    /// <summary>Where <c>values</c> is in the definition struct, in bytes: the place its static initializers are relocated against. 0 without <c>values</c>.</summary>
    public uint ValuesOffset { get; init; }
}

/// <summary>
/// Decodes the libbpf map-definition idiom from a ".maps" datasec: each map is a
/// struct variable whose members encode attributes *in their types* — scalar
/// attributes (<c>__uint</c>) as pointer-to-array where the array length is the
/// value, and key/value (<c>__type</c>) as plain pointers whose pointee is the
/// key/value type.
/// </summary>
public static class BtfMapDefReader
{
    /// <summary>
    /// Decodes every variable of the ".maps" datasec, in datasec order.
    /// Returns an empty list when the graph has no ".maps" datasec.
    /// </summary>
    public static IReadOnlyList<BtfMapDef> Read(IBtfTypeGraph graph)
    {
        if (graph == null) throw new ArgumentNullException(nameof(graph));

        if (graph.Find(".maps", BtfKind.Datasec) is not IBtfDatasec datasec)
            return Array.Empty<BtfMapDef>();

        var defs = new List<BtfMapDef>(datasec.Variables.Count);
        foreach (var entry in datasec.Variables)
            defs.Add(ReadOne(entry.Variable));
        return defs;
    }

    /// <summary>
    /// The definition of the inner maps of a map-of-maps: the struct its <c>values</c> member points at, decoded like any other definition and named
    /// <c>&lt;outer&gt;.inner</c>. Null when <paramref name="outer"/> has no <c>values</c>, or its <c>values</c> are programs.
    /// </summary>
    public static BtfMapDef? ReadInner(in BtfMapDef outer)
    {
        if (Peel(outer.ValuesType) is not IBtfStruct inner)
            return null;

        var definition = ReadDefinition(outer.Name + ".inner", inner);
        return definition.Pinning == 0
            ? definition
            : throw new BtfFormatException($"Map '{outer.Name}': the inner maps of a map of maps cannot be pinned, and their definition asks for it.");
    }

    private static BtfMapDef ReadOne(IBtfVar variable)
    {
        if (Peel(variable.Type) is not IBtfStruct definition)
            throw new BtfFormatException(
                $"Map '{variable.Name}' in .maps is a {variable.Type.Kind}, not a struct definition.");

        return ReadDefinition(variable.Name, definition);
    }

    private static BtfMapDef ReadDefinition(string name, IBtfStruct definition)
    {
        uint mapType = 0, maxEntries = 0, keySize = 0, valueSize = 0, mapFlags = 0, pinning = 0, valuesOffset = 0;
        ulong mapExtra = 0;
        IBtfType? keyType = null, valueType = null, valuesType = null;

        foreach (var member in definition.Members)
        {
            switch (member.Name)
            {
                case "type": mapType = ScalarAttribute(name, member); break;
                case "max_entries": maxEntries = ScalarAttribute(name, member); break;
                case "map_flags": mapFlags = ScalarAttribute(name, member); break;
                case "map_extra": mapExtra = LongAttribute(name, member); break;
                case "pinning": pinning = Pinning(name, member); break;
                case "key_size": keySize = ScalarAttribute(name, member); break;
                case "value_size": valueSize = ScalarAttribute(name, member); break;
                case "key": keyType = TypeAttribute(name, member, ref keySize); break;
                case "value": valueType = TypeAttribute(name, member, ref valueSize); break;
                case "values":
                    valuesType = ValuesAttribute(name, member);
                    valuesOffset = member.BitOffset / 8;
                    break;
                default:
                    // Silently ignoring a member would turn a typo (or an idiom we
                    // don't handle yet) into a map with quietly wrong attributes.
                    // Refuse instead, like libbpf.
                    throw new BtfFormatException(
                        $"Map '{name}' in .maps has unsupported member '{member.Name}'.");
            }
        }

        if (valuesType != null)
        {
            // An element of values is a map or a program, which the host names by a four-byte descriptor.
            if (valueSize != 0 && valueSize != 4)
                throw new BtfFormatException($"Map '{name}' has values and a value_size of {valueSize}; it has to be 4 or left out.");
            valueSize = 4;
        }

        return new BtfMapDef(name, mapType, maxEntries, keySize, valueSize, keyType, valueType, mapFlags, pinning)
        {
            MapExtra = mapExtra,
            ValuesType = valuesType,
            ValuesOffset = valuesOffset,
        };
    }

    /// <summary>__uint(pinning, N): LIBBPF_PIN_NONE (0) or LIBBPF_PIN_BY_NAME (1), the two libbpf knows.</summary>
    private static uint Pinning(string mapName, in BtfMember member)
    {
        var value = ScalarAttribute(mapName, member);
        return value <= 1
            ? value
            : throw new BtfFormatException($"Map '{mapName}' has pinning {value}; only LIBBPF_PIN_NONE (0) and LIBBPF_PIN_BY_NAME (1) exist.");
    }

    /// <summary>The __array(values, T) idiom: <c>T *values[]</c>, the last member. Returns T.</summary>
    private static IBtfType ValuesAttribute(string mapName, in BtfMember member)
    {
        if (Peel(member.Type) is IBtfArray array && Peel(array.ElementType) is IBtfPtr ptr && Peel(ptr.Pointee) is { } element
            && element is IBtfStruct or IBtfFuncProto)
            return element;

        throw new BtfFormatException(
            $"Map '{mapName}' member '{member.Name}' is not an array of pointers to a map definition or a function (the __array idiom).");
    }

    /// <summary>A 64-bit attribute: the __ulong idiom (an enum with one value, the value) or the __uint one.</summary>
    private static ulong LongAttribute(string mapName, in BtfMember member) => Peel(member.Type) switch
    {
        IBtfEnum64 { Values.Count: 1 } e => e.Values[0].Value,
        IBtfEnum { Values.Count: 1 } e => (uint)e.Values[0].Value,
        _ => ScalarAttribute(mapName, member),
    };

    /// <summary>The __uint idiom: <c>int (*name)[N]</c>, where N is the value.</summary>
    private static uint ScalarAttribute(string mapName, in BtfMember member)
    {
        if (Peel(member.Type) is IBtfPtr ptr && Peel(ptr.Pointee) is IBtfArray array)
            return array.Length;

        throw new BtfFormatException(
            $"Map '{mapName}' member '{member.Name}' is not the pointer-to-array __uint idiom.");
    }

    /// <summary>The __type idiom: a plain pointer whose pointee is the key/value type.
    /// Also fills in the size from the pointee unless an explicit *_size already did.</summary>
    private static IBtfType? TypeAttribute(string mapName, in BtfMember member, ref uint size)
    {
        if (Peel(member.Type) is not IBtfPtr ptr)
            throw new BtfFormatException(
                $"Map '{mapName}' member '{member.Name}' is not a pointer (__type idiom).");

        if (ptr.Pointee is null) // void* — size must come from key_size/value_size
            return null;

        if (size == 0)
            size = SizeOf(ptr.Pointee, mapName, member.Name);
        return ptr.Pointee;
    }

    /// <summary>Byte size of a BTF type, following the C sizeof rules for the kinds
    /// that can appear in a map key/value.</summary>
    private static uint SizeOf(IBtfType type, string mapName, string memberName)
    {
        var peeled = Peel(type) ?? throw new BtfFormatException(
            $"Map '{mapName}' member '{memberName}' resolves to void, which has no size.");

        return peeled switch
        {
            IBtfInt i => (uint)i.SizeBytes,
            IBtfStruct s => (uint)s.SizeBytes,
            IBtfUnion u => (uint)u.SizeBytes,
            IBtfEnum e => (uint)e.SizeBytes,
            IBtfEnum64 e => (uint)e.SizeBytes,
            IBtfFloat f => (uint)f.SizeBytes,
            IBtfPtr => 8, // BPF is a 64-bit target
            IBtfArray a => a.Length * SizeOf(a.ElementType, mapName, memberName),
            _ => throw new BtfFormatException(
                $"Map '{mapName}' member '{memberName}' has a {peeled.Kind}, which has no size."),
        };
    }

    /// <summary>Follows typedefs, qualifiers, and type tags to the underlying type.
    /// Null in, null out (void stays void).</summary>
    private static IBtfType? Peel(IBtfType? type)
    {
        while (true)
        {
            switch (type)
            {
                case IBtfTypedef t: type = t.Target; break;
                case IBtfQualifier q: type = q.Target; break;
                case IBtfTypeTag t: type = t.Target; break;
                default: return type;
            }
        }
    }
}
