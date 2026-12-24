using System.Buffers.Binary;
using System.Text;
using Nbpf.Btf;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>The function of an interface one program implements: the kernel's structure and member, and the member's prototype in the pinned kernel.</summary>
internal sealed record StructOpsSlot(string Structure, string Member, IBtfFuncProto Prototype);

/// <summary>A data member a <c>[StructOps]</c> class sets: its bytes, and the pinned kernel's member they are for.</summary>
public sealed class StructOpsData(string member, int offset, IBtfType type, byte[] bytes)
{
    public string Member { get; } = member;

    /// <summary>The member's byte offset in the pinned kernel's structure.</summary>
    public int Offset { get; } = offset;

    /// <summary>The member's type in the pinned kernel, with typedefs and qualifiers taken off.</summary>
    internal IBtfType Type { get; } = type;

    public byte[] Bytes { get; } = bytes;
}

/// <summary>
/// A <c>[StructOps]</c> class: one implementation of an interface of the kernel's, which the object declares as a variable of the structure in <c>.struct_ops</c>
/// (or <c>.struct_ops.link</c>), the way clang writes it and libbpf reads it.
/// </summary>
public sealed class StructOpsInfo(string name, string structure, bool link, int size)
{
    /// <summary>The class's name, which is the variable's (and the map's, when it is loaded).</summary>
    public string Name { get; } = name;

    /// <summary>The kernel's structure: <c>tcp_congestion_ops</c>.</summary>
    public string Structure { get; } = structure;

    public bool Link { get; } = link;

    /// <summary>The structure's size in the pinned kernel.</summary>
    public int Size { get; } = size;

    public List<(string Member, int Offset, ProgramInfo Program)> Functions { get; } = [];

    public List<StructOpsData> Data { get; } = [];

    public string Section => Link ? ".struct_ops.link" : ".struct_ops";
}

/// <summary>Reads the <c>[StructOps]</c> classes nested in a <c>[BpfObject]</c> class.</summary>
internal static class StructOpsReader
{
    internal const string ClassAttribute = "Nbpf.Kernel.StructOpsAttribute";
    private const string MemberAttribute = "Nbpf.Kernel.StructOpsMemberAttribute";

    internal static void Read(BpfObjectModel model, ClrType type, DiagnosticBag diagnostics)
    {
        foreach (var method in type.Methods.Where(m => m.CustomAttributes.Any(a => a.TypeName == MemberAttribute)))
        {
            diagnostics.Error(DiagnosticCodes.Signature,
                $"'{method.Name}' is marked [StructOpsMember] outside a [StructOps] class: put it in a static class nested in '{type.FullName}' that says which structure it implements.", At(method));
        }

        foreach (var handle in type.Definition.GetNestedTypes())
        {
            var nested = type.Assembly.GetType(handle);
            if (nested.CustomAttributes.FirstOrDefault(a => a.TypeName == ClassAttribute) is { } attribute)
                ReadClass(model, nested, attribute, diagnostics);
        }
    }

    private static void ReadClass(BpfObjectModel model, ClrType type, ClrAttribute attribute, DiagnosticBag diagnostics)
    {
        var name = type.FullName[(type.FullName.LastIndexOf('+') + 1)..];
        var structure = attribute.FixedArguments[0].Value as string ?? "";
        var link = attribute.NamedArguments.FirstOrDefault(n => n.Name == "Link").Value is true;
        if (!KernelPrototypes.HasStructure(structure))
        {
            diagnostics.Error(DiagnosticCodes.UnsupportedType,
                $"[StructOps(\"{structure}\")] on '{name}': the kernel BTF the compiler knows has no 'struct {structure}'.", null, type.FullName);
            return;
        }

        var kernel = KernelPrototypes.Structure(structure);
        var members = kernel.Members.Where(m => m.Name.Length > 0).ToList();
        var info = new StructOpsInfo(name, structure, link, kernel.SizeBytes);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        // A method is reported where it starts. A constant has no position in a PDB, so its error names it.
        bool Find(string declared, bool exact, SourceLocation? location, string? about, out BtfMember member)
        {
            var found = members.Where(m => exact ? m.Name == declared : Normalize(m.Name) == Normalize(declared)).ToList();
            member = found.Count > 0 ? found[0] : default!;
            if (found.Count == 0)
            {
                diagnostics.Error(DiagnosticCodes.Signature, $"'{name}' declares '{declared}', and 'struct {structure}' has no member of that name.", location, about);
                return false;
            }

            if (taken.Add(member.Name))
                return true;
            diagnostics.Error(DiagnosticCodes.Signature, $"'{name}' declares the member '{member.Name}' of 'struct {structure}' twice.", location, about);
            return false;
        }

        foreach (var method in type.Methods)
        {
            if (method.CustomAttributes.FirstOrDefault(a => a.TypeName == MemberAttribute) is not { } marker)
                continue;

            var named = marker.FixedArguments.Length > 0 ? marker.FixedArguments[0].Value as string : null;
            if (!Find(named ?? method.Name, named is not null, At(method), null, out var member))
                continue;

            if (KernelPrototypes.Strip(member.Type) is not IBtfPtr pointer || KernelPrototypes.Strip(pointer.Pointee) is not IBtfFuncProto prototype)
            {
                diagnostics.Error(DiagnosticCodes.Signature, $"'{method.Name}' is a method, and '{member.Name}' of 'struct {structure}' is not a function: declare it as a constant.", At(method));
                continue;
            }

            if (!method.IsStatic || method.Signature.GenericParameterCount > 0)
            {
                diagnostics.Error(DiagnosticCodes.Signature, $"'{method.Name}' implements a function of 'struct {structure}': it is a static method with no type parameters.", At(method));
                continue;
            }

            var sleepable = marker.NamedArguments.FirstOrDefault(n => n.Name == "Sleepable").Value is true ? ".s" : "";
            var program = new ProgramInfo(method, ProgramKind.StructOps, $"struct_ops{sleepable}/{member.Name}")
            {
                Name = $"{name}_{method.Name}",
                Slot = new StructOpsSlot(structure, member.Name, prototype),
            };
            model.Programs.Add(program);
            info.Functions.Add((member.Name, (int)member.BitOffset / 8, program));
        }

        foreach (var field in type.Fields)
        {
            if (!field.IsLiteral)
            {
                diagnostics.Error(DiagnosticCodes.StaticState,
                    $"'{name}.{field.Name}' is a field: a [StructOps] class sets data members with constants. Maps and globals go in the [BpfObject] class.", null, $"{type.FullName}.{field.Name}");
                continue;
            }

            if (!Find(field.Name, false, null, $"{type.FullName}.{field.Name}", out var member))
                continue;

            var memberType = KernelPrototypes.Strip(member.Type)!;
            if (Encode(memberType, field.ConstantValue, out var problem) is not { } bytes)
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedType, $"'{name}.{field.Name}' cannot set the member '{member.Name}' of 'struct {structure}': {problem}.", null, $"{type.FullName}.{field.Name}");
                continue;
            }

            info.Data.Add(new StructOpsData(member.Name, (int)member.BitOffset / 8, memberType, bytes));
        }

        model.StructOps.Add(info);
    }

    /// <summary>A constant as the bytes of a member, or null with why it cannot be.</summary>
    private static byte[]? Encode(IBtfType type, object? value, out string problem)
    {
        problem = "";
        if (type is IBtfArray array && KernelPrototypes.SizeOf(array.ElementType) == 1)
        {
            if (value is not string text)
            {
                problem = "it is a string";
                return null;
            }

            var encoded = Encoding.UTF8.GetBytes(text);
            if (encoded.Length >= array.Length)
            {
                problem = $"it holds {array.Length - 1} characters and a terminating zero, and \"{text}\" has {encoded.Length} bytes";
                return null;
            }

            var bytes = new byte[array.Length];
            encoded.CopyTo(bytes, 0);
            return bytes;
        }

        if (type is not (IBtfInt or IBtfEnum or IBtfEnum64))
        {
            problem = "only integers, bools, enums and character arrays can be set";
            return null;
        }

        var size = KernelPrototypes.SizeOf(type);
        long? number = value switch
        {
            bool b => b ? 1 : 0,
            char c => c,
            sbyte v => v,
            byte v => v,
            short v => v,
            ushort v => v,
            int v => v,
            uint v => v,
            long v => v,
            ulong v => unchecked((long)v),
            _ => null,
        };
        if (number is not { } n)
        {
            problem = "it is an integer";
            return null;
        }

        // Either reading of the bits: a flags word is often written as unsigned, a priority as signed.
        if (size < 8 && (n < -(1L << (size * 8 - 1)) || n >= 1L << (size * 8)))
        {
            problem = $"{n} does not fit in its {size} bytes";
            return null;
        }

        var result = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(result, n);
        return result[..size];
    }

    private static string Normalize(string name) => name.Replace("_", "", StringComparison.Ordinal).ToUpperInvariant();

    private static SourceLocation? At(ClrMethod method) => method.Body is { } body ? SourceLocations.At(body, 0) : null;
}
