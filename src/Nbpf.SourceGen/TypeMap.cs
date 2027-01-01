using System.Text;
using Nbpf.Btf;

namespace Nbpf.SourceGen;

/// <summary>A struct of the object's BTF, as a host type could be told apart from another: its name, its size and the names of its members, and the struct itself for its layout.</summary>
internal sealed record StructShape(string Name, int Size, IReadOnlyList<string> Members, IBtfStruct Btf);

/// <summary>
/// Turns BTF types into C# types for the generated class. An integer is the C# integer of its size and sign, a struct is the host's own type of that name when it has one
/// (a struct shared with the program, declared once) and otherwise a struct generated into the class from the BTF, with the members at the offsets the object has them.
/// What has no C# form (a pointer, an array, a union, a bit-field, something wider than 8 bytes) has no type here, and the member that would have it is left untyped.
/// A generated struct has the object's name for it. When the class has a member or another struct of that name, the class itself has it, or one of the struct's own
/// fields does, the struct is <c>NameStruct</c> instead, then <c>NameStruct2</c>, <c>NameStruct3</c>. Two structs of the object that are written the same (name, size
/// and fields) are one type, and two of one name that are not are two.
/// </summary>
internal sealed class TypeMap(Func<StructShape, string?> findHostType, ICollection<string> declared)
{
    private readonly Dictionary<string, string> _generated = new(StringComparer.Ordinal);   // the C# name of each generated struct, by what it is written as
    private readonly List<string> _sources = new();                                         // their C#
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);                   // those names
    private readonly HashSet<string> _objects = new(StringComparer.Ordinal);                // the object's own, which a suffixed name must not be
    private readonly Dictionary<IBtfStruct, string?> _host = new(); // asked once each, so a refusal is reported once

    /// <summary>The structs written into the class, in the order they were asked for: their C# source.</summary>
    public IReadOnlyList<string> GeneratedStructs => _sources;

    /// <summary>Keeps the names of these types' structs, and of the structs in them, from being given to another struct with a suffix, whichever is written first.</summary>
    public void Reserve(IEnumerable<IBtfType?> types)
    {
        foreach (var type in types)
            if (Peel(type) is IBtfStruct structure && _objects.Add(Names.Identifier(structure.Name)))
                Reserve(structure.Members.Select(m => (IBtfType?)m.Type));
    }

    /// <summary>The C# type of <paramref name="type"/>, or null when it has none.</summary>
    public string? Describe(IBtfType? type)
    {
        type = Peel(type);
        switch (type)
        {
            case IBtfInt integer:
                return Integer(integer.SizeBytes, integer.IsSigned, integer.IsBool);
            case IBtfEnum enumeration:
                return Integer(enumeration.SizeBytes, enumeration.IsSigned, false);
            case IBtfEnum64 wide:
                return Integer(wide.SizeBytes, wide.IsSigned, false);
            case IBtfFloat real:
                return real.SizeBytes switch { 4 => "float", 8 => "double", _ => null };
            case IBtfStruct structure when structure.Name.Length > 0:
                return Struct(structure);
            default:
                return null;
        }
    }

    internal static string? Integer(int size, bool signed, bool isBool) => size switch
    {
        1 => isBool ? "bool" : signed ? "sbyte" : "byte",
        2 => signed ? "short" : "ushort",
        4 => signed ? "int" : "uint",
        8 => signed ? "long" : "ulong",
        _ => null,
    };

    private string? Struct(IBtfStruct structure)
    {
        var name = structure.Name;

        // The host's own type, when it has one that is this: the same name, every member of the object's by name, and the same layout.
        if (!_host.TryGetValue(structure, out var host))
        {
            var shape = new StructShape(name, structure.SizeBytes, structure.Members.Where(m => m.Name.Length > 0).Select(m => m.Name).ToList(), structure);
            _host.Add(structure, host = findHostType(shape));
        }
        if (host is not null)
            return host;

        var members = new List<(string Name, string Type, int Offset)>();
        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in structure.Members)
        {
            // A bit-field has no C# member of its own, and what is not a plain value is not generated: the struct is still its full size, so the rest sits where it does.
            if (member.BitfieldSize != 0 || member.BitOffset % 8 != 0 || member.Name.Length == 0)
                continue;
            if (Describe(member.Type) is { } type)
                members.Add((Names.Numbered(Names.Identifier(member.Name), fields), type, (int)(member.BitOffset / 8)));
        }

        var written = $"{name}\n{structure.SizeBytes}\n{string.Join("\n", members.Select(m => $"{m.Offset} {m.Type} {m.Name}"))}";
        if (_generated.TryGetValue(written, out var known))
            return known;

        var identifier = Names.TypeName(Identifier(name, fields));
        var text = new StringBuilder();
        text.AppendLine($"        /// <summary>The object's <c>{name}</c>: {structure.SizeBytes} bytes, laid out as the object has it.</summary>");
        text.AppendLine($"        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = {structure.SizeBytes})]");
        text.AppendLine($"        public struct {identifier}");
        text.AppendLine("        {");
        foreach (var (memberName, type, offset) in members)
            text.AppendLine($"            [global::System.Runtime.InteropServices.FieldOffset({offset})] public {type} {Names.Member(memberName)};");
        text.AppendLine("        }");
        _generated.Add(written, identifier);
        _sources.Add(text.ToString());
        return identifier;
    }

    private string Identifier(string name, HashSet<string> own)
    {
        bool Declared(string candidate) => Names.IsReserved(candidate) || declared.Contains(candidate);
        // A property also declares get_ and set_ of its name.
        bool Taken(string candidate) => own.Contains(candidate) || _used.Contains(candidate) || Declared(candidate)
            || ((candidate.StartsWith("get_", StringComparison.Ordinal) || candidate.StartsWith("set_", StringComparison.Ordinal)) && Declared(candidate.Substring(4)));

        // Names are compared as identifiers, without the @ a keyword is written with: <c>@file</c> and a field <c>file</c> are one name to C#.
        var result = Names.Identifier(name);
        var suffixed = result + "Struct";
        if (Taken(result))
        {
            result = suffixed;
            for (var i = 2; Taken(result) || _objects.Contains(result); i++)
                result = suffixed + i;
        }
        _used.Add(result);
        return result;
    }

    internal static IBtfType? Peel(IBtfType? type)
    {
        while (true)
        {
            switch (type)
            {
                case IBtfTypedef typedef: type = typedef.Target; break;
                case IBtfQualifier qualifier: type = qualifier.Target; break;
                case IBtfTypeTag tag: type = tag.Target; break;
                default: return type;
            }
        }
    }
}
