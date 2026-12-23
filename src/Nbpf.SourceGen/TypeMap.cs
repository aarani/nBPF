using System.Text;
using Nbpf.Btf;

namespace Nbpf.SourceGen;

/// <summary>A struct of the object's BTF, as a host type could be told apart from another: its name, its size and the names of its members, and the struct itself for its layout.</summary>
internal sealed record StructShape(string Name, int Size, IReadOnlyList<string> Members, IBtfStruct Btf);

/// <summary>
/// Turns BTF types into C# types for the generated class. An integer is the C# integer of its size and sign, a struct is the host's own type of that name when it has one
/// (a struct shared with the program, declared once) and otherwise a struct generated into the class from the BTF, with the members at the offsets the object has them.
/// What has no C# form (a pointer, an array, a union, a bit-field, something wider than 8 bytes) has no type here, and the member that would have it is left untyped.
/// </summary>
internal sealed class TypeMap(Func<StructShape, string?> findHostType)
{
    private readonly Dictionary<string, string> _generated = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _generatedSize = new(StringComparer.Ordinal);
    private readonly Dictionary<IBtfStruct, string?> _host = new(); // asked once each, so a refusal is reported once

    /// <summary>The structs written into the class, in the order they were asked for: their C# source.</summary>
    public IReadOnlyList<string> GeneratedStructs => _generated.Values.ToList();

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
        foreach (var member in structure.Members)
        {
            // A bit-field has no C# member of its own, and what is not a plain value is not generated: the struct is still its full size, so the rest sits where it does.
            if (member.BitfieldSize != 0 || member.BitOffset % 8 != 0 || member.Name.Length == 0)
                continue;
            if (Describe(member.Type) is { } type)
                members.Add((member.Name, type, (int)(member.BitOffset / 8)));
        }

        if (_generated.ContainsKey(name))
            return _generatedSize[name] == structure.SizeBytes ? Names.Member(name) : null; // two structs of one name and different sizes: the second is not expressed

        var text = new StringBuilder();
        text.AppendLine($"        /// <summary>The object's <c>{name}</c>: {structure.SizeBytes} bytes, laid out as the object has it.</summary>");
        text.AppendLine($"        [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = {structure.SizeBytes})]");
        text.AppendLine($"        public struct {Names.Member(name)}");
        text.AppendLine("        {");
        foreach (var (memberName, type, offset) in members)
            text.AppendLine($"            [global::System.Runtime.InteropServices.FieldOffset({offset})] public {type} {Names.Member(memberName)};");
        text.AppendLine("        }");
        _generated.Add(name, text.ToString());
        _generatedSize.Add(name, structure.SizeBytes);
        return Names.Member(name);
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
