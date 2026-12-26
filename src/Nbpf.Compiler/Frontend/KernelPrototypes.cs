using System.IO.Compression;
using Nbpf.Btf;

namespace Nbpf.Compiler.Frontend;

/// <summary>What a read through a kernel pointer of a known type gives the verifier.</summary>
internal enum Walked
{
    /// <summary>The verifier refuses the load: a hole, past the end of a member.</summary>
    Refused,

    /// <summary>A number (or a pointer it does not follow).</summary>
    Scalar,

    /// <summary>A pointer to a structure or union, which it knows the type of too.</summary>
    StructPointer,
}

/// <summary>
/// The prototypes of the kernel's functions, from the BTF the repository pins (eng/vmlinux), which the compiler carries as a resource: what a program on a kernel function
/// has its parameters checked against. It is the pinned kernel's, never the running one's, so a build gives the same result on every machine.
/// </summary>
internal static class KernelPrototypes
{
    private const string Resource = "Nbpf.Compiler.vmlinux.btf.gz";

    private static readonly Lazy<IBtfTypeGraph> Pinned = new(() =>
    {
        using var stream = typeof(KernelPrototypes).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"internal compiler error: the pinned kernel BTF ({Resource}) is not in the compiler");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        return BtfReader.Read(bytes.ToArray());
    });

    private static readonly Lazy<ILookup<string, IBtfFunc>> Functions = new(() => Pinned.Value.Types.OfType<IBtfFunc>().ToLookup(f => f.Name, StringComparer.Ordinal));

    internal static bool HasStructure(string name) => Pinned.Value.Find(name, BtfKind.Struct) is not null;

    /// <summary>A structure of the pinned kernel.</summary>
    internal static IBtfStruct Structure(string name) => (IBtfStruct)(Pinned.Value.Find(name, BtfKind.Struct)
        ?? throw new InvalidOperationException($"internal compiler error: the pinned kernel BTF has no struct {name}"));

    /// <summary>
    /// What the verifier finds when it walks a structure of the pinned kernel for a read of <paramref name="size"/> bytes at <paramref name="offset"/> through a pointer it
    /// knows the type of (the kernel's <c>btf_struct_walk</c>): in a union, the first member that covers the offset decides.
    /// </summary>
    internal static Walked Walk(string structure, int offset, int size)
    {
        var type = (IBtfType?)Pinned.Value.Find(structure, BtfKind.Struct) ?? Pinned.Value.Find(structure, BtfKind.Union);
        while (type is not null)
        {
            var members = type is IBtfStruct s ? s.Members : ((IBtfUnion)type).Members;
            type = null;
            foreach (var member in members)
            {
                var start = (int)member.BitOffset / 8;
                if (member.BitfieldSize > 0)
                {
                    if (offset >= start && offset < ((int)member.BitOffset + member.BitfieldSize + 7) / 8)
                        return Walked.Scalar;
                    continue;
                }

                var inner = Strip(member.Type);
                var length = inner is IBtfArray a ? (int)a.Length * SizeOf(a.ElementType) : SizeOf(inner);
                if (offset < start || offset >= start + length)
                    continue;

                if (inner is IBtfArray array)
                {
                    var element = SizeOf(array.ElementType);
                    start += (offset - start) / element * element;
                    (inner, length) = (Strip(array.ElementType), element);
                }

                switch (inner)
                {
                    case IBtfStruct or IBtfUnion:
                        offset -= start;
                        type = inner;
                        break;
                    case IBtfPtr pointer:
                        return offset != start || size != 8 ? Walked.Refused : Strip(pointer.Pointee) is IBtfStruct or IBtfUnion ? Walked.StructPointer : Walked.Scalar;
                    default:
                        return offset + size <= start + length ? Walked.Scalar : Walked.Refused;
                }

                break;
            }
        }

        return Walked.Refused;
    }

    /// <summary>The arguments of a tracepoint of the pinned kernel (the prototype of <c>btf_trace_&lt;name&gt;</c>), or null where there is none of that name.</summary>
    internal static IBtfFuncProto? Tracepoint(string name) =>
        Pinned.Value.Find("btf_trace_" + name, BtfKind.Typedef) is IBtfTypedef typedef && Strip(typedef) is IBtfPtr pointer ? Strip(pointer.Pointee) as IBtfFuncProto : null;

    /// <summary>The functions of this name: more than one where the kernel has several static functions that share it.</summary>
    internal static IReadOnlyList<IBtfFunc> Find(string function) => [.. Functions.Value[function]];

    /// <summary>A type with its typedefs, qualifiers and type tags taken off; null is void.</summary>
    internal static IBtfType? Strip(IBtfType? type)
    {
        while (true)
        {
            switch (type)
            {
                case IBtfTypedef typedef:
                    type = typedef.Target;
                    break;
                case IBtfQualifier qualifier:
                    type = qualifier.Target;
                    break;
                case IBtfTypeTag tag:
                    type = tag.Target;
                    break;
                default:
                    return type;
            }
        }
    }

    internal static int SizeOf(IBtfType? type) => Strip(type) switch
    {
        IBtfPtr => 8,
        IBtfInt i => i.SizeBytes,
        IBtfEnum e => e.SizeBytes,
        IBtfEnum64 e => e.SizeBytes,
        IBtfStruct s => s.SizeBytes,
        IBtfUnion u => u.SizeBytes,
        IBtfFloat f => f.SizeBytes,
        _ => 0,
    };

    /// <summary>A type as C writes it, well enough to say what a prototype is.</summary>
    internal static string Describe(IBtfType? type) => type switch
    {
        null => "void",
        IBtfTypedef or IBtfInt or IBtfFloat => type.Name,
        IBtfPtr p => Describe(p.Pointee) + " *",
        IBtfConst c => "const " + Describe(c.Target),
        IBtfQualifier q => Describe(q.Target),
        IBtfTypeTag t => Describe(t.Target),
        IBtfStruct => $"struct {Or(type.Name)}",
        IBtfUnion => $"union {Or(type.Name)}",
        IBtfFwd f => $"{(f.IsUnion ? "union" : "struct")} {type.Name}",
        IBtfEnum or IBtfEnum64 => $"enum {Or(type.Name)}",
        _ => "function",
    };

    private static string Or(string name) => name.Length == 0 ? "{...}" : name;

    internal static string Describe(IBtfFunc function) => Describe(function.Proto.ReturnType, function.Name, function.Proto.Params);

    internal static string Describe(IBtfType? returns, string function, IEnumerable<BtfParam> arguments)
    {
        var parameters = string.Join(", ", arguments.Select(p => p.Type is null ? "..." : $"{Describe(p.Type)} {p.Name}".Replace("* ", "*")));
        return $"{Describe(returns)} {function}({parameters})";
    }

    // ------------------------------------------------------------ parameters that newer kernels changed

    /// <summary>The pinned kernel's types by how <see cref="PrototypeChanges"/> spells them.</summary>
    private static readonly Lazy<ILookup<string, IBtfType>> Spellings = new(() => Pinned.Value.Types.ToLookup(Spelled, StringComparer.Ordinal));

    private static string Spelled(IBtfType? type) => type switch
    {
        IBtfPtr p => Spelled(p.Pointee) + " *",
        IBtfQualifier q => Spelled(q.Target),
        IBtfTypeTag t => Spelled(t.Target),
        _ => Describe(type),
    };

    /// <summary>
    /// The parameters of <paramref name="function"/> on the target kernel, or null where they are the pinned kernel's, and what a message says of the
    /// releases that have others (empty for a function that has had the same throughout).
    /// </summary>
    internal static (IReadOnlyList<BtfParam>? Parameters, string Releases) OnTarget(string function, Helpers.KernelVersion target)
    {
        var changes = PrototypeChanges.All.Where(c => c.Function == function).ToList();
        if (changes.Count == 0)
            return (null, "");

        var reached = changes.Where(c => c.Since <= target).ToList();
        IReadOnlyList<BtfParam>? parameters = reached.Count == 0 ? null : [.. reached[^1].Parameters.Select(p => new BtfParam(p.Name, Named(p.Type)))];
        var releases = reached.Count < changes.Count
            ? $" before Linux {changes[reached.Count].Since} (--target-kernel {changes[reached.Count].Since} takes the newer parameters)"
            : $" from Linux {reached[^1].Since} (the --target-kernel here)";
        return (parameters, releases);
    }

    private static IBtfType Named(string spelling) => Spellings.Value[spelling].FirstOrDefault()
        ?? throw new InvalidOperationException($"internal compiler error: the pinned kernel BTF has no type '{spelling}'");

    /// <summary>True for a function whose parameters are not the same on every release the compiler knows.</summary>
    internal static bool HasChanged(string function) => PrototypeChanges.All.Any(c => c.Function == function);
}
