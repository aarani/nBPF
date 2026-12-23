using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using Microsoft.CodeAnalysis;
using Nbpf.Btf;

namespace Nbpf.SourceGen;

/// <summary>
/// Whether a struct of the host lies in memory as a struct of the object does, which is what lets it be read over the kernel's bytes. The host's layout is
/// computed from its symbol by the rules of the compiler's <c>TypeLayouts</c>, which answers the same question from IL.
/// </summary>
internal sealed class HostLayouts(Compilation compilation)
{
    private sealed record Field(ITypeSymbol Type, int Offset, int Size);

    /// <summary><paramref name="Fields"/> is null for what is not a struct with members of its own (a primitive, an enum, a pointer, an inline array).</summary>
    private sealed record Layout(int Size, int Align, Dictionary<string, Field>? Fields = null);

    /// <summary>Null when <paramref name="type"/> can stand for <paramref name="structure"/>, else the first thing that keeps it from doing so.</summary>
    internal string? Difference(INamedTypeSymbol type, IBtfStruct structure)
    {
        if (Of(type, 0, out var why) is not { } layout)
            return why;
        return Members(layout, structure, "")
            ?? (layout.Size == structure.SizeBytes ? null : $"it is {layout.Size} bytes in the host and {structure.SizeBytes} in the object");
    }

    private string? Members(Layout host, IBtfStruct structure, string prefix)
    {
        foreach (var member in structure.Members)
        {
            if (member.Name.Length == 0)
                continue;
            var name = prefix + member.Name;
            if (host.Fields is null || !host.Fields.TryGetValue(member.Name, out var field))
                return $"it has no field '{name}'";
            if (member.BitfieldSize != 0 || member.BitOffset % 8 != 0)
                return $"'{name}' is a bit-field in the object, which a field cannot be";

            var offset = (int)(member.BitOffset / 8);
            var type = TypeMap.Peel(member.Type);
            var size = SizeOf(type);
            if (field.Offset != offset || (size >= 0 && field.Size != size))
                return $"field '{name}' is {field.Size} bytes at offset {field.Offset} in the host and {(size >= 0 ? size + " bytes " : "")}at offset {offset} in the object";

            var real = field.Type.SpecialType is SpecialType.System_Single or SpecialType.System_Double;
            var integer = type is IBtfInt or IBtfEnum or IBtfEnum64;
            if ((real && integer) || (type is IBtfFloat && !real && Scalar(field.Type) is not null))
                return $"field '{name}' is {(real ? "a floating-point number" : "an integer")} in the host and {(real ? "an integer" : "a floating-point number")} in the object";

            if (Nested(field.Type, type, name) is { } inner)
                return inner;
        }

        return null;
    }

    /// <summary>A struct inside, or an array of them, is compared member by member too: the same size says nothing about the order within.</summary>
    private string? Nested(ITypeSymbol host, IBtfType? type, string name)
    {
        if (type is IBtfArray array)
        {
            return host is INamedTypeSymbol named && InlineArrayLength(named) is not null && InstanceFields(named) is { Count: 1 } elements
                ? Nested(elements[0].Type, TypeMap.Peel(array.ElementType), name)
                : null;
        }

        if (type is not IBtfStruct structure || Of(host, 0, out _) is not { Fields: not null } layout)
            return null;
        return Members(layout, structure, name + ".");
    }

    private static int SizeOf(IBtfType? type) => TypeMap.Peel(type) switch
    {
        IBtfInt i => i.SizeBytes,
        IBtfEnum e => e.SizeBytes,
        IBtfEnum64 e => e.SizeBytes,
        IBtfFloat f => f.SizeBytes,
        IBtfStruct s => s.SizeBytes,
        IBtfUnion u => u.SizeBytes,
        IBtfPtr => 8,
        IBtfArray a => SizeOf(a.ElementType) is var each && each >= 0 ? each * (int)a.Length : -1,
        _ => -1,
    };

    private static int? Scalar(ITypeSymbol type) => type.SpecialType switch
    {
        SpecialType.System_Boolean or SpecialType.System_Byte or SpecialType.System_SByte => 1,
        SpecialType.System_Char or SpecialType.System_Int16 or SpecialType.System_UInt16 => 2,
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single => 4,
        SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Double or SpecialType.System_IntPtr or SpecialType.System_UIntPtr => 8,
        _ => null,
    };

    /// <summary>The layout of a type, or null with <paramref name="why"/> when it has none that can be known here or that bytes can be read as.</summary>
    private Layout? Of(ITypeSymbol type, int depth, out string? why)
    {
        why = null;
        if (Scalar(type) is { } size)
            return new Layout(size, size);
        if (type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
            return new Layout(8, 8);
        if (type is INamedTypeSymbol { EnumUnderlyingType: { } underlying })
            return Of(underlying, depth, out why);
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Struct } structure || depth > 32)
        {
            why = $"'{type.ToDisplayString()}' is not a value type with a fixed layout";
            return null;
        }

        // The framework is compiled against reference assemblies, whose private fields are not the real ones: only these are known.
        if (type.SpecialType == SpecialType.System_Decimal)
            return new Layout(16, 8);
        if (structure.ContainingAssembly.Name is var assembly && (assembly.StartsWith("System.", StringComparison.Ordinal) || assembly is "mscorlib" or "netstandard"))
        {
            switch (structure.ToDisplayString())
            {
                case "System.Guid": return new Layout(16, 4);
                case "System.Int128" or "System.UInt128": return new Layout(16, 16);
                case "System.Half": return new Layout(2, 2);
            }
            why = $"the layout of '{type.ToDisplayString()}' is not known";
            return null;
        }

        if (Declared(structure) is not { } declared)
        {
            why = $"the layout of '{type.ToDisplayString()}' cannot be read from its assembly";
            return null;
        }

        if (declared.Kind == TypeAttributes.AutoLayout)
        {
            why = $"'{type.ToDisplayString()}' is LayoutKind.Auto, so the runtime chooses where its fields are";
            return null;
        }

        var instance = InstanceFields(structure);
        if (InlineArrayLength(structure) is { } length)
        {
            if (instance.Count == 1 && Of(instance[0].Type, depth + 1, out why) is { } each)
                return new Layout(each.Size * length, each.Align);
            why ??= $"'{type.ToDisplayString()}' is not a valid inline array";
            return null;
        }

        var pack = declared.Pack == 0 ? int.MaxValue : declared.Pack;
        var fields = new Dictionary<string, Field>(StringComparer.Ordinal);
        int offset = 0, end = 0, align = 1;
        foreach (var field in instance)
        {
            Layout? layout;
            if (field.IsFixedSizeBuffer && field.Type is IPointerTypeSymbol buffer && Scalar(buffer.PointedAtType) is { } element)
                layout = new Layout(element * field.FixedSize, element);
            else
                layout = Of(field.Type, depth + 1, out why);
            if (layout is null)
            {
                why = $"field '{field.Name}': {why}";
                return null;
            }

            var fieldAlign = Math.Min(layout.Align, pack);
            if (declared.Kind != TypeAttributes.ExplicitLayout)
                offset = RoundUp(offset, fieldAlign);
            else if (declared.Offset(field) is { } at)
                offset = at;
            else
            {
                why = $"field '{field.Name}' has no offset";
                return null;
            }

            fields[field.Name] = new Field(field.Type, offset, layout.Size);
            offset += layout.Size;
            end = Math.Max(end, offset);
            align = Math.Max(align, fieldAlign);
        }

        return new Layout(Math.Max(1, Math.Max(RoundUp(end, align), declared.Size)), align, fields);
    }

    /// <summary>The instance fields, in the order they are declared (a symbol read from metadata lists its members by name).</summary>
    private static List<IFieldSymbol> InstanceFields(INamedTypeSymbol type)
    {
        var fields = type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic && !f.IsConst);
        return type.OriginalDefinition.DeclaringSyntaxReferences.Length > 0 ? fields.ToList() : fields.OrderBy(f => f.OriginalDefinition.MetadataToken).ToList();
    }

    private static int? InlineArrayLength(INamedTypeSymbol type) =>
        Argument(type.OriginalDefinition, "System.Runtime.CompilerServices.InlineArrayAttribute");

    private static AttributeData? Attribute(ISymbol symbol, string name) => symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == name);

    /// <summary>The integer an attribute on the symbol was made with, or null when it has no such attribute.</summary>
    private static int? Argument(ISymbol symbol, string name) =>
        Attribute(symbol, name) is { } attribute && attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is int value ? value : null;

    private static int RoundUp(int value, int align) => (value + align - 1) / align * align;

    private sealed record StructLayout(TypeAttributes Kind, int Pack, int Size, Func<IFieldSymbol, int?> Offset);

    /// <summary>
    /// What <c>StructLayout</c> and <c>FieldOffset</c> say. A symbol of source has them as attributes; one of an assembly does not, since they are flags and tables
    /// of the metadata, which is read directly. Null when it cannot be.
    /// </summary>
    private StructLayout? Declared(INamedTypeSymbol type)
    {
        var definition = type.OriginalDefinition;
        if (definition.DeclaringSyntaxReferences.Length > 0)
        {
            var kind = TypeAttributes.SequentialLayout;
            int pack = 0, size = 0;
            if (Attribute(definition, "System.Runtime.InteropServices.StructLayoutAttribute") is { } attribute)
            {
                // LayoutKind: Sequential = 0, Explicit = 2, Auto = 3.
                kind = Convert.ToInt32(attribute.ConstructorArguments[0].Value) switch { 0 => TypeAttributes.SequentialLayout, 2 => TypeAttributes.ExplicitLayout, _ => TypeAttributes.AutoLayout };
                foreach (var argument in attribute.NamedArguments)
                {
                    if (argument.Key == "Pack" && argument.Value.Value is int p)
                        pack = p;
                    if (argument.Key == "Size" && argument.Value.Value is int s)
                        size = s;
                }
            }

            return new StructLayout(kind, pack, size, field =>
                Argument(field.OriginalDefinition, "System.Runtime.InteropServices.FieldOffsetAttribute"));
        }

        if (compilation.GetMetadataReference(definition.ContainingAssembly) is not PortableExecutableReference reference || reference.GetMetadata() is not AssemblyMetadata metadata)
            return null;
        var reader = metadata.GetModules()[0].GetMetadataReader();
        var row = reader.GetTypeDefinition((TypeDefinitionHandle)MetadataTokens.EntityHandle(definition.MetadataToken));
        // Every field must have been imported: one left out would move the ones after it.
        if (row.GetFields().Count(f => (reader.GetFieldDefinition(f).Attributes & FieldAttributes.Static) == 0) != InstanceFields(type).Count)
            return null;
        var layout = row.GetLayout();
        return new StructLayout(row.Attributes & TypeAttributes.LayoutMask, layout.PackingSize, layout.Size, field =>
            reader.GetFieldDefinition((FieldDefinitionHandle)MetadataTokens.EntityHandle(field.OriginalDefinition.MetadataToken)).GetOffset() is var at && at >= 0 ? at : null);
    }
}
