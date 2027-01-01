using Nbpf.Btf;
using Nbpf.Compiler.Frontend;

namespace Nbpf.Compiler.Object;

/// <summary>
/// The type of a kernel variable (<c>[Ksym]</c>), as clang writes it from <c>vmlinux.h</c>. libbpf's static linker (<c>bpftool gen object</c>) takes two objects'
/// declarations of one variable for the same only if they agree on everything it holds by value, member by member, so that is written in full; of what it points at
/// the linker compares the name, so that is written by name alone. The types are the pinned kernel's (eng/vmlinux): a C object declares the same ones where its
/// <c>vmlinux.h</c> has the variable's type as that kernel does. Nothing else reads them, since a loader resolves the variable by its name.
/// </summary>
internal sealed class KernelVariableTypes(BtfBuilder btf)
{
    private readonly Dictionary<IBtfType, int> _held = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(string Name, bool Union), int> _named = [];

    /// <summary>The structure or union of this name, defined, or null where the pinned kernel has none.</summary>
    internal int? Define(string name) => KernelPrototypes.Aggregate(name) is { } type ? Held(type) : null;

    private static IBtfType? Strip(IBtfType? type)
    {
        while (type is IBtfTypedef or IBtfQualifier or IBtfTypeTag) // which the linker passes over
            type = type switch { IBtfTypedef t => t.Target, IBtfQualifier q => q.Target, _ => ((IBtfTypeTag)type).Target };
        return type;
    }

    /// <summary>A type held by value: a member, an element, the variable itself.</summary>
    private int Held(IBtfType? type)
    {
        type = Strip(type);
        if (type is null)
            return 0;
        if (_held.TryGetValue(type, out var known))
            return known;
        return _held[type] = type switch
        {
            IBtfStruct s => btf.Struct(s.Name, s.SizeBytes, Members(s.Members)),
            IBtfUnion u => btf.Union(u.Name, u.SizeBytes, Members(u.Members)),
            IBtfArray a => btf.Array(Held(a.ElementType), btf.Int("__ARRAY_SIZE_TYPE__", 4, signed: false), (int)a.Length),
            IBtfPtr p => btf.Pointer(Named(p.Pointee)),
            IBtfInt i => btf.Int(i.Name, (int)i.SizeBytes, i.IsSigned, i.IsBool),
            IBtfEnum e => btf.Enum(e.Name, (int)e.SizeBytes),
            IBtfEnum64 e => btf.NamedEnum64(e.Name, e.SizeBytes),
            _ => throw new NotSupportedException($"a kernel variable that holds a {type.Kind}"),
        };
    }

    private List<BtfMemberSpec> Members(IReadOnlyList<BtfMember> members) =>
        members.Select(m => new BtfMemberSpec(m.Name, Held(m.Type), (int)m.BitOffset, m.BitfieldSize)).ToList();

    /// <summary>A type behind a pointer: a structure or union by name, and what a function pointer takes likewise.</summary>
    private int Named(IBtfType? type)
    {
        type = Strip(type);
        return type switch
        {
            null => 0,
            IBtfStruct => ByName(type.Name, union: false),
            IBtfUnion => ByName(type.Name, union: true),
            IBtfFwd f => ByName(f.Name, f.IsUnion),
            IBtfPtr p => btf.Pointer(Named(p.Pointee)),
            IBtfArray a => btf.Array(Named(a.ElementType), btf.Int("__ARRAY_SIZE_TYPE__", 4, signed: false), (int)a.Length),
            IBtfFuncProto f => btf.FuncProto(Named(f.ReturnType), [.. f.Params.Select(p => (p.Name, Named(p.Type)))]),
            _ => Held(type),
        };
    }

    private int ByName(string name, bool union) =>
        _named.TryGetValue((name, union), out var known) ? known : _named[(name, union)] = union ? btf.Union(name) : btf.Struct(name, 0, []);
}
