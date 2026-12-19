using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Text;

namespace Nbpf.Compiler.IL;

/// <summary>What <see cref="IlDumper"/> prints.</summary>
public sealed class DumpOptions
{
    /// <summary>Only types whose full name contains this text (case-insensitive).</summary>
    public string? TypeFilter { get; init; }

    /// <summary>Only methods whose name contains this text (case-insensitive).</summary>
    public string? MethodFilter { get; init; }

    /// <summary>Print method bodies. Off, the dump is just the shape of the types.</summary>
    public bool ShowIL { get; init; } = true;
}

/// <summary>
/// Writes an assembly as readable text: types, fields, methods, attributes, and each
/// body's locals, instructions, handlers and source lines. This is what the rest of the
/// compiler is debugged against, and what the milestone tests read.
/// </summary>
public static class IlDumper
{
    public static void Dump(LoadedAssembly assembly, TextWriter output, DumpOptions options)
    {
        var name = assembly.Metadata.GetAssemblyDefinition();
        output.WriteLine($"assembly {assembly.Name} {name.Version}{(assembly.Pdb is null ? " (no PDB)" : "")}");

        foreach (var type in assembly.Types)
        {
            if (options.TypeFilter is { } typeFilter && !Contains(type.FullName, typeFilter))
                continue;
            if (type.FullName == "<Module>" && type.Fields.Count == 0 && type.Methods.Count == 0)
                continue;

            DumpType(type, output, options);
        }
    }

    private static void DumpType(ClrType type, TextWriter output, DumpOptions options)
    {
        output.WriteLine();
        output.WriteLine($"{TypeKind(type)} {TypeFlags(type.Attributes)}{type.FullName}" +
                         (type.BaseType is { } baseType && !IsImplicitBase(baseType) ? $" : {baseType}" : ""));
        WriteAttributes(type.CustomAttributes, output, "  ");

        foreach (var field in type.Fields)
        {
            output.WriteLine($"  field {FieldFlags(field.Attributes)}{field.FieldType} {field.Name}");
            WriteAttributes(field.CustomAttributes, output, "    ");
        }

        foreach (var method in type.Methods)
        {
            if (options.MethodFilter is { } methodFilter && !Contains(method.Name, methodFilter))
                continue;

            var parameters = method.Signature.Parameters.Select((p, i) => $"{p} {method.ParameterNames[i]}");
            output.WriteLine($"  method {MethodFlags(method.Attributes)}{method.Signature.ReturnType} {method.Name}({string.Join(", ", parameters)})");
            WriteAttributes(method.CustomAttributes, output, "    ");

            if (options.ShowIL && method.Body is { } body)
                DumpBody(method, body, output);
        }
    }

    private static void DumpBody(ClrMethod method, MethodBodyIL body, TextWriter output)
    {
        output.WriteLine($"    .maxstack {body.MaxStack}");
        if (body.Locals.Length > 0)
        {
            output.WriteLine($"    .locals{(body.InitLocals ? " init" : "")}");
            for (var i = 0; i < body.Locals.Length; i++)
                output.WriteLine($"      V_{i}: {body.Locals[i]}");
        }

        foreach (var region in body.Regions)
        {
            var handler = $"handler IL_{region.HandlerOffset:X4}-IL_{region.HandlerOffset + region.HandlerLength:X4}";
            var kind = region.Kind switch
            {
                ExceptionRegionKind.Catch => $"catch {region.CatchType}",
                ExceptionRegionKind.Filter => $"filter IL_{region.FilterOffset:X4}",
                ExceptionRegionKind.Finally => "finally",
                _ => "fault",
            };
            output.WriteLine($"    .try IL_{region.TryOffset:X4}-IL_{region.TryOffset + region.TryLength:X4} {kind} {handler}");
        }

        var sourcePoints = body.SequencePoints.Where(p => !p.IsHidden).ToLookup(p => p.Offset);
        foreach (var instruction in body.Instructions)
        {
            foreach (var point in sourcePoints[instruction.Offset])
            {
                var lines = point.EndLine == point.StartLine ? $"{point.StartLine}" : $"{point.StartLine}-{point.EndLine}";
                output.WriteLine($"    // {Path.GetFileName(point.Document)}:{lines}");
            }

            output.WriteLine($"    {FormatInstruction(instruction, method, body)}");
        }
    }

    /// <summary>One instruction as <c>IL_0000: ldarg.0</c>, operand rendered by kind.</summary>
    public static string FormatInstruction(Instruction instruction, ClrMethod method, MethodBodyIL body)
    {
        var text = new StringBuilder($"IL_{instruction.Offset:X4}: {instruction.OpCode.Name,-12}");
        var operand = FormatOperand(instruction, method);
        if (operand.Length > 0)
            text.Append(' ').Append(operand);
        return text.ToString().TrimEnd();
    }

    private static string FormatOperand(Instruction instruction, ClrMethod method)
    {
        var op = instruction.OpCode;
        switch (instruction.Operand)
        {
            case null:
                return "";
            case int target when op.OperandType is OperandType.InlineBrTarget or OperandType.ShortInlineBrTarget:
                return $"IL_{target:X4}";
            case int[] targets:
                return "(" + string.Join(", ", targets.Select(t => $"IL_{t:X4}")) + ")";
            case int index when op.OperandType is OperandType.ShortInlineVar or OperandType.InlineVar:
                return IsArgument(op) ? ArgumentName(method, index) : $"V_{index}";
            case string s:
                return Quote(s);
            case float f:
                return f.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            case double d:
                return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            case MethodSig signature:
                return signature.ToString();
            default:
                return Convert.ToString(instruction.Operand, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        }
    }

    private static bool IsArgument(OpCode op) =>
        op == OpCodes.Ldarg_S || op == OpCodes.Ldarga_S || op == OpCodes.Starg_S
        || op == OpCodes.Ldarg || op == OpCodes.Ldarga || op == OpCodes.Starg;

    private static string ArgumentName(ClrMethod method, int index)
    {
        if (method.Signature.HasThis)
        {
            if (index == 0)
                return "this";
            index--;
        }

        return index < method.ParameterNames.Count ? method.ParameterNames[index] : $"A_{index}";
    }

    private static void WriteAttributes(IEnumerable<ClrAttribute> attributes, TextWriter output, string indent)
    {
        foreach (var attribute in attributes)
            output.WriteLine($"{indent}[{FormatAttribute(attribute)}]");
    }

    private static string FormatAttribute(ClrAttribute attribute)
    {
        var arguments = attribute.FixedArguments.Select(a => FormatValue(a.Value))
            .Concat(attribute.NamedArguments.Select(a => $"{a.Name} = {FormatValue(a.Value)}"))
            .ToList();
        return arguments.Count == 0 ? attribute.TypeName : $"{attribute.TypeName}({string.Join(", ", arguments)})";
    }

    private static string FormatValue(object? value) => value switch
    {
        null => "null",
        string s => Quote(s),
        bool b => b ? "true" : "false",
        TypeSig type => $"typeof({type})",
        System.Collections.Immutable.ImmutableArray<CustomAttributeTypedArgument<TypeSig>> array =>
            "{" + string.Join(", ", array.Select(a => FormatValue(a.Value))) + "}",
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "",
    };

    private static string Quote(string s)
    {
        var text = new StringBuilder("\"");
        foreach (var c in s)
        {
            text.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                < ' ' => $"\\u{(int)c:X4}",
                _ => c.ToString(),
            });
        }

        return text.Append('"').ToString();
    }

    private static bool Contains(string text, string filter) => text.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private static bool IsImplicitBase(TypeSig baseType) =>
        baseType is NamedSig { FullName: "System.Object" or "System.ValueType" or "System.Enum" };

    private static string TypeKind(ClrType type)
    {
        if ((type.Attributes & TypeAttributes.Interface) != 0)
            return "interface";
        return type.BaseType is NamedSig { FullName: "System.Enum" } ? "enum"
            : type.BaseType is NamedSig { FullName: "System.ValueType" } ? "struct"
            : "class";
    }

    private static string TypeFlags(TypeAttributes a)
    {
        var flags = new List<string>();
        flags.Add((a & TypeAttributes.VisibilityMask) switch
        {
            TypeAttributes.Public or TypeAttributes.NestedPublic => "public",
            TypeAttributes.NestedPrivate => "private",
            TypeAttributes.NestedFamily => "protected",
            TypeAttributes.NestedAssembly => "internal",
            TypeAttributes.NestedFamANDAssem => "private protected",
            TypeAttributes.NestedFamORAssem => "protected internal",
            _ => "internal",
        });
        if ((a & TypeAttributes.Abstract) != 0 && (a & TypeAttributes.Sealed) != 0)
            flags.Add("static");
        else if ((a & TypeAttributes.Abstract) != 0 && (a & TypeAttributes.Interface) == 0)
            flags.Add("abstract");
        else if ((a & TypeAttributes.Sealed) != 0)
            flags.Add("sealed");
        return string.Join(' ', flags) + " ";
    }

    private static string FieldFlags(FieldAttributes a)
    {
        var flags = new List<string>
        {
            (a & FieldAttributes.FieldAccessMask) switch
            {
                FieldAttributes.Public => "public",
                FieldAttributes.Private => "private",
                FieldAttributes.Family => "protected",
                FieldAttributes.Assembly => "internal",
                FieldAttributes.FamANDAssem => "private protected",
                FieldAttributes.FamORAssem => "protected internal",
                _ => "compilercontrolled",
            },
        };
        if ((a & FieldAttributes.Static) != 0)
            flags.Add("static");
        if ((a & FieldAttributes.InitOnly) != 0)
            flags.Add("initonly");
        if ((a & FieldAttributes.Literal) != 0)
            flags.Add("literal");
        return string.Join(' ', flags) + " ";
    }

    private static string MethodFlags(MethodAttributes a)
    {
        var flags = new List<string>
        {
            (a & MethodAttributes.MemberAccessMask) switch
            {
                MethodAttributes.Public => "public",
                MethodAttributes.Private => "private",
                MethodAttributes.Family => "protected",
                MethodAttributes.Assembly => "internal",
                MethodAttributes.FamANDAssem => "private protected",
                MethodAttributes.FamORAssem => "protected internal",
                _ => "compilercontrolled",
            },
        };
        if ((a & MethodAttributes.Static) != 0)
            flags.Add("static");
        if ((a & MethodAttributes.Abstract) != 0)
            flags.Add("abstract");
        else if ((a & MethodAttributes.Virtual) != 0)
            flags.Add("virtual");
        return string.Join(' ', flags) + " ";
    }
}
