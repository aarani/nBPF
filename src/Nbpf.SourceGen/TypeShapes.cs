using Nbpf.Btf;

namespace Nbpf.SourceGen;

/// <summary>
/// A type of the object's BTF as far as a skeleton reads it: sizes, signs, names and where members are, with typedefs and qualifiers gone. Two shapes are equal
/// when they say the same, whatever the ids of the types they were read from, so an object whose programs changed and whose types did not has the shapes it had.
/// What a pointer points at is not kept, since nothing is read through one. A type with no shape here (void, a function, a forward declaration) is null.
/// </summary>
internal abstract record TypeShape
{
    /// <summary>The size in bytes, or -1 when it is not known.</summary>
    internal abstract int ByteSize { get; }

    /// <summary>The shape of <paramref name="type"/>. <paramref name="read"/> has the shapes of the types already read, which makes reading an object's types one pass.</summary>
    internal static TypeShape? Of(IBtfType? type, Dictionary<IBtfType, TypeShape?> read)
    {
        // A chain of typedefs or qualifiers that closes on itself is not a type; no compiler writes one, and no chain of theirs is long.
        for (var depth = 0; depth < 64; depth++)
        {
            switch (type)
            {
                case IBtfTypedef typedef: type = typedef.Target; continue;
                case IBtfQualifier qualifier: type = qualifier.Target; continue;
                case IBtfTypeTag tag: type = tag.Target; continue;
            }
            break;
        }
        if (type is null)
            return null;
        if (read.TryGetValue(type, out var known))
            return known;

        read[type] = null; // a struct or array that has itself by value, which only broken BTF has, has no shape there
        return read[type] = type switch
        {
            IBtfInt integer => new IntegerShape(integer.SizeBytes, integer.IsSigned, integer.IsBool),
            IBtfEnum enumeration => new IntegerShape(enumeration.SizeBytes, enumeration.IsSigned, false),
            IBtfEnum64 wide => new IntegerShape(wide.SizeBytes, wide.IsSigned, false),
            IBtfFloat real => new FloatShape(real.SizeBytes),
            IBtfStruct structure => new StructShape(structure.Name, structure.SizeBytes,
                structure.Members.Select(m => new MemberShape(m.Name, Of(m.Type, read), (int)m.BitOffset, (int)m.BitfieldSize)).ToEquatableArray()),
            IBtfUnion union => new UnionShape(union.SizeBytes),
            IBtfArray array => new ArrayShape(Of(array.ElementType, read), (int)array.Length),
            IBtfPtr => new PointerShape(),
            _ => null,
        };
    }
}

/// <summary>An integer or an enum.</summary>
internal sealed record IntegerShape(int Size, bool IsSigned, bool IsBool) : TypeShape
{
    internal override int ByteSize => Size;
}

internal sealed record FloatShape(int Size) : TypeShape
{
    internal override int ByteSize => Size;
}

internal sealed record PointerShape : TypeShape
{
    internal override int ByteSize => 8;
}

internal sealed record UnionShape(int Size) : TypeShape
{
    internal override int ByteSize => Size;
}

internal sealed record ArrayShape(TypeShape? Element, int Length) : TypeShape
{
    internal override int ByteSize => Element?.ByteSize is { } each && each >= 0 ? each * Length : -1;
}

/// <summary>A struct: its name (empty for an anonymous one), its size and its members.</summary>
internal sealed record StructShape(string Name, int Size, EquatableArray<MemberShape> Members) : TypeShape
{
    internal override int ByteSize => Size;

    /// <summary>The names of the members that have one, which is what a struct of the host is looked for by.</summary>
    internal IEnumerable<string> MemberNames => Members.Where(m => m.Name.Length > 0).Select(m => m.Name);

    // Not every member's whole type: a struct is a key of the writer's dictionaries, and structs alike in this much are few.
    public override int GetHashCode() => unchecked((Name.GetHashCode() * 31 + Size) * 31 + Members.Count);
}

internal sealed record MemberShape(string Name, TypeShape? Type, int BitOffset, int BitfieldSize);
