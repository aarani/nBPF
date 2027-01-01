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
/// has its parameters checked against. It is the pinned kernel's, never the running one's, so a build gives the same result on every machine. The pinned kernel's
/// modules are carried too: what the kernel's own BTF has not is looked for in theirs, as the loader does, and <c>module:function</c> names the module.
/// </summary>
internal static class KernelPrototypes
{
    private const string Resource = "Nbpf.Compiler.vmlinux.btf.gz";

    /// <summary>The modules' BTF, named <c>Nbpf.Compiler.module-&lt;name&gt;-&lt;release&gt;.btf.gz</c>.</summary>
    private const string ModulePrefix = "Nbpf.Compiler.module-";

    private static readonly Lazy<IBtfTypeGraph> Pinned = new(() => BtfReader.Read(ReadResource(Resource)));

    private static readonly Lazy<IReadOnlyList<(string Name, IBtfTypeGraph Btf)>> Modules = new(() =>
        [.. typeof(KernelPrototypes).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ModulePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => (n[ModulePrefix.Length..n.IndexOf('-', ModulePrefix.Length)], BtfReader.ReadSplit(ReadResource(n), Pinned.Value)))]);

    private static readonly Lazy<ILookup<string, IBtfFunc>> Functions = new(() => Pinned.Value.Types.OfType<IBtfFunc>().ToLookup(f => f.Name, StringComparer.Ordinal));

    private static readonly Lazy<ILookup<string, (string Module, IBtfFunc Function)>> ModuleFunctions = new(() => Modules.Value
        .SelectMany(m => m.Btf.OwnTypes.OfType<IBtfFunc>().Select(f => (Module: m.Name, Function: f)))
        .ToLookup(f => f.Function.Name, StringComparer.Ordinal));

    private static byte[] ReadResource(string name)
    {
        using var stream = typeof(KernelPrototypes).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"internal compiler error: the pinned kernel BTF ({name}) is not in the compiler");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        return bytes.ToArray();
    }

    /// <summary>The first type of the name and kind: the kernel's, or else a module's.</summary>
    private static IBtfType? FindType(string name, BtfKind kind) =>
        Pinned.Value.Find(name, kind) ?? Modules.Value.Select(m => m.Btf.FindOwn(name, kind)).FirstOrDefault(t => t is not null);

    /// <summary>A section's <c>module:name</c>, or the name alone.</summary>
    private static (string? Module, string Name) Split(string target) =>
        target.IndexOf(':', StringComparison.Ordinal) is var colon and > 0 ? (target[..colon], target[(colon + 1)..]) : (null, target);

    private const string Vmlinux = "vmlinux";

    /// <summary>The structure or union that a parameter of a kernel function (the kernel's own, or else a module's) points at, or null where it points at none.</summary>
    internal static string? PointedStructure(string function, int parameter)
    {
        var found = Functions.Value[function].FirstOrDefault() ?? ModuleFunctions.Value[function].Select(f => f.Function).FirstOrDefault();
        return found is not null && parameter < found.Proto.Params.Count && Strip(found.Proto.Params[parameter].Type) is IBtfPtr pointer
            && Strip(pointer.Pointee) is IBtfStruct or IBtfUnion or IBtfFwd
            ? Strip(pointer.Pointee)!.Name
            : null;
    }

    internal static bool HasStructure(string name) => FindType(name, BtfKind.Struct) is not null;

    /// <summary>The structure or else the union of this name in the pinned kernel or a module of it, or null.</summary>
    internal static IBtfType? Aggregate(string name) => FindType(name, BtfKind.Struct) ?? FindType(name, BtfKind.Union);

    /// <summary>A structure of the pinned kernel.</summary>
    internal static IBtfStruct Structure(string name) => (IBtfStruct)(FindType(name, BtfKind.Struct)
        ?? throw new InvalidOperationException($"internal compiler error: the pinned kernel BTF has no struct {name}"));

    /// <summary>
    /// What the verifier finds when it walks a structure of the pinned kernel for a read of <paramref name="size"/> bytes at <paramref name="offset"/> through a pointer it
    /// knows the type of (the kernel's <c>btf_struct_walk</c>): in a union, the first member that covers the offset decides.
    /// </summary>
    internal static Walked Walk(string structure, int offset, int size)
    {
        var type = FindType(structure, BtfKind.Struct) ?? FindType(structure, BtfKind.Union);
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

    /// <summary>
    /// The arguments of a tracepoint of the pinned kernel (the prototype of <c>btf_trace_&lt;name&gt;</c>), or null where there is none of that name. The name
    /// may be <c>module:tracepoint</c>.
    /// </summary>
    internal static IBtfFuncProto? Tracepoint(string tracepoint)
    {
        var (module, name) = Split(tracepoint);
        var symbol = "btf_trace_" + name;
        var found = module is null ? FindType(symbol, BtfKind.Typedef)
            : module == Vmlinux ? Pinned.Value.Find(symbol, BtfKind.Typedef)
            : Modules.Value.Where(m => m.Name == module).Select(m => m.Btf.FindOwn(symbol, BtfKind.Typedef)).FirstOrDefault();
        return found is IBtfTypedef typedef && Strip(typedef) is IBtfPtr pointer ? Strip(pointer.Pointee) as IBtfFuncProto : null;
    }

    /// <summary>
    /// The functions of a section's target, <c>function</c> or <c>module:function</c>, its name after <paramref name="prefix"/> (<c>bpf_lsm_</c>): more than one
    /// where the kernel has several static functions that share it. None for a function neither the pinned kernel nor its modules have.
    /// </summary>
    internal static IReadOnlyList<IBtfFunc> Find(string prefix, string target)
    {
        var (module, name) = Split(target);
        var symbol = prefix + name;
        if (module is null or Vmlinux)
        {
            var own = Functions.Value[symbol].ToList();
            if (own.Count > 0 || module == Vmlinux)
                return own;
        }

        return [.. ModuleFunctions.Value[symbol].Where(f => module is null || f.Module == module).Select(f => f.Function)];
    }

    /// <summary>The functions of this name, or of <c>module:function</c>.</summary>
    internal static IReadOnlyList<IBtfFunc> Find(string function) => Find("", function);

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
