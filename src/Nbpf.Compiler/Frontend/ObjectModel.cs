using System.Reflection.Emit;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

public enum ProgramKind
{
    Xdp,
    Tc,
    Tracepoint,
    Kprobe,
    Fentry,
    Fexit,
}

/// <summary>A method marked as a BPF program entry point.</summary>
public sealed class ProgramInfo(ClrMethod method, ProgramKind kind, string section)
{
    public ClrMethod Method { get; } = method;
    public ProgramKind Kind { get; } = kind;

    /// <summary>The ELF section name a loader finds the program by: <c>xdp</c>, <c>tracepoint/sched/sched_switch</c>.</summary>
    public string Section { get; } = section;

    public string Describe() => $"{Kind.ToString().ToLowerInvariant()}, section {Section}";
}

public enum MapKind
{
    Array,
    Hash,
    PerCpuArray,
    PerCpuHash,
    LruHash,
    LruPerCpuHash,

    /// <summary>A longest-prefix-match trie: a key that starts with a 32-bit prefix length, and the creation flag BPF_F_NO_PREALLOC.</summary>
    LpmTrie,

    /// <summary>A queue or a stack: values with no keys, pushed, popped and peeked.</summary>
    Queue,
    Stack,

    /// <summary>A program array: u32 keys and u32 values (program file descriptors, set by the host).</summary>
    ProgramArray,

    /// <summary>A ring buffer: no keys or values, its max entries the size in bytes.</summary>
    RingBuffer,
}

/// <summary>A static field that is a map: <c>ArrayMap</c>, <c>HashMap</c> and the other maps indexed by a key, a <c>ProgramArray</c> or a <c>RingBuffer</c>.</summary>
public sealed class MapInfo(ClrField field, MapKind kind, TypeSig key, TypeSig value, int maxEntries)
{
    public ClrField Field { get; } = field;
    public string Name => Field.Name;
    public MapKind Kind { get; } = kind;
    public TypeSig Key { get; } = key;
    public TypeSig Value { get; } = value;
    public int MaxEntries { get; } = maxEntries;

    /// <summary>True for a <c>RingBuffer&lt;TEvent&gt;</c>, whose <see cref="Value"/> is the event it carries (the untyped <c>RingBuffer</c> has a placeholder there).</summary>
    public bool CarriesOneEvent { get; internal set; }

    /// <summary>The flags the map is created with (<c>map_flags</c>): what <c>[MapFlags]</c> says, and what its type needs (a trie's <c>BPF_F_NO_PREALLOC</c>).</summary>
    public uint Flags { get; internal set; }

    /// <summary>True for a <c>[PinByName]</c> map (<c>__uint(pinning, LIBBPF_PIN_BY_NAME)</c>).</summary>
    public bool PinByName { get; internal set; }
}

/// <summary>
/// Global data: a static field (<c>.rodata</c> when <c>readonly</c>, else <c>.data</c> or <c>.bss</c>, M11), or a string literal a program gives a helper, which is
/// in <c>.rodata</c> with its NUL.
/// </summary>
public sealed class GlobalInfo
{
    public GlobalInfo(ClrField field, TypeSig type, long? initial)
    {
        (Name, Type, ReadOnly, Initial) = (field.Name, type, field.IsInitOnly, initial);
    }

    public GlobalInfo(string name, string literal)
    {
        (Name, ReadOnly, Literal) = (name, true, [.. System.Text.Encoding.UTF8.GetBytes(literal), 0]);
    }

    public string Name { get; }

    /// <summary>The field's type; null for a literal.</summary>
    public TypeSig? Type { get; }

    public bool ReadOnly { get; }

    /// <summary>The value the static constructor stores, or null when there is no initializer (the field starts at zero).</summary>
    public long? Initial { get; }

    /// <summary>The bytes of a string literal, NUL included; null for a field.</summary>
    public byte[]? Literal { get; }
}

/// <summary>A variable of the kernel a <c>[Ksym]</c> field declares: the field's name is the variable's, and <see cref="Type"/> the variable's type.</summary>
public sealed record KernelVariable(string Name, TypeSig Type);

/// <summary>One <c>[BpfObject]</c> class: what it declares, before any code is compiled.</summary>
public sealed class BpfObjectModel(ClrType type, string license)
{
    public ClrType Type { get; } = type;
    public string Name => Type.FullName;
    public string License { get; } = license;
    public List<MapInfo> Maps { get; } = [];
    public List<GlobalInfo> Globals { get; } = [];
    public List<ProgramInfo> Programs { get; } = [];
    public List<KernelVariable> KernelVariables { get; } = [];

    public KernelVariable? FindKernelVariable(string fieldName) => KernelVariables.FirstOrDefault(v => v.Name == fieldName);

    /// <summary>The map a static field belongs to, if it is one.</summary>
    public MapInfo? FindMap(string fieldName) => Maps.FirstOrDefault(m => m.Name == fieldName);

    public GlobalInfo? FindGlobal(string fieldName) => Globals.FirstOrDefault(g => g.Name == fieldName);

    private readonly Dictionary<string, GlobalInfo> _literals = new(StringComparer.Ordinal);

    /// <summary>The global that holds a string literal: one for each different text.</summary>
    internal GlobalInfo Literal(string text)
    {
        if (!_literals.TryGetValue(text, out var literal))
        {
            _literals[text] = literal = new GlobalInfo($"__str{_literals.Count}", text);
            Globals.Add(literal);
        }

        return literal;
    }
}

/// <summary>Finds the BPF objects in an assembly and reads their declarations.</summary>
public static class ObjectModelReader
{
    private const string BpfObjectAttribute = "Nbpf.Kernel.BpfObjectAttribute";
    private const string PinByNameAttribute = "Nbpf.Kernel.PinByNameAttribute";

    /// <summary>Reads the BPF objects of an assembly, or only those whose type satisfies <paramref name="filter"/>.</summary>
    public static List<BpfObjectModel> Read(LoadedAssembly assembly, DiagnosticBag diagnostics, Func<ClrType, bool>? filter = null)
    {
        var result = new List<BpfObjectModel>();
        foreach (var type in assembly.Types)
        {
            if (filter is not null && !filter(type))
                continue;

            var marker = type.CustomAttributes.FirstOrDefault(a => a.TypeName == BpfObjectAttribute);
            if (marker is null)
                continue;

            // Only optimized IL is read. A Debug build keeps a temporary and a branch for every `||`, `&&` and `?:`, which
            // hides the shapes the null-check and loop-bound analyses rely on, so a program that is fine as Release IL is
            // refused with a spurious error. There is no switch for it: build with -c Release.
            if (!assembly.IsOptimized)
            {
                diagnostics.Error(DiagnosticCodes.UnoptimizedAssembly,
                    $"'{assembly.Name}' was built without optimizations (a Debug build), and BPF programs are compiled only from optimized IL: " +
                    "Debug IL keeps temporaries and extra branches that hide the patterns the compiler relies on, and would give errors that are not real. " +
                    "Build with -c Release, or set <Optimize>true</Optimize>.", null);
                return [];
            }

            var license = marker.NamedArguments.FirstOrDefault(n => n.Name == "License").Value as string ?? "GPL";
            result.Add(ReadObject(type, license, diagnostics));
        }

        return result;
    }

    public static BpfObjectModel ReadObject(ClrType type, string license, DiagnosticBag diagnostics)
    {
        var model = new BpfObjectModel(type, license);

        // A static class is abstract and sealed in IL, and C# then allows only static members. In any other class a method can take 'this' as its first
        // argument, which would move a program's context from R1 to R2, and a field can be one that is neither a map nor a global.
        const System.Reflection.TypeAttributes Static = System.Reflection.TypeAttributes.Abstract | System.Reflection.TypeAttributes.Sealed;
        if ((type.Attributes & Static) != Static)
        {
            diagnostics.Error(DiagnosticCodes.NonStaticObject,
                $"[BpfObject] class '{type.FullName}' must be declared 'static class': a program or callback has to be a static method (the first argument of an instance method is 'this', not the context), and a map or global a static field.", null);
            return model;
        }

        var initializers = ReadInitializers(type, diagnostics);

        // A const is a static field in IL with no storage, and the C# compiler has already put its value wherever it is used.
        foreach (var field in type.Fields.Where(f => f.IsStatic && !f.IsLiteral).Concat(RuntimeMaps(type)))
        {
            if (field.CustomAttributes.Any(a => a.TypeName == "Nbpf.Kernel.KsymAttribute"))
            {
                if (field.FieldType is GenericInstSig { Generic.FullName: "Nbpf.Kernel.PercpuPtr`1" } perCpu)
                    model.KernelVariables.Add(new KernelVariable(field.Name, perCpu.Arguments[0]));
                else
                    diagnostics.Error(DiagnosticCodes.UnsupportedGlobal, $"'{type.FullName}.{field.Name}' is [Ksym] and has type '{field.FieldType}'; a kernel variable is declared as a PercpuPtr<T>.", null);
                continue;
            }

            if (field.FieldType is GenericInstSig sequence && KernelSurface.SequenceMaps.ContainsKey(sequence.Generic.FullName))
            {
                var capacity = field.CustomAttributes.FirstOrDefault(a => a.TypeName == "Nbpf.Kernel.MaxEntriesAttribute");
                if (capacity is null || capacity.FixedArguments.Length != 1 || capacity.FixedArguments[0].Value is not int count)
                    diagnostics.Error(DiagnosticCodes.MapNeedsMaxEntries, $"map '{type.FullName}.{field.Name}' needs [MaxEntries(n)]: a BPF map has a fixed size.", null);
                else
                    // No keys: the placeholder is never written out.
                    model.Maps.Add(new MapInfo(field, KernelSurface.SequenceMaps[sequence.Generic.FullName].Kind, new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt32), sequence.Arguments[0], count) { Flags = MapFlagsOf(field) });
                continue;
            }

            if (field.FieldType is GenericInstSig keyed && (KernelSurface.KeyedMaps.ContainsKey(keyed.Generic.FullName) || keyed.Generic.FullName == KernelSurface.TypedRingBuffer) || field.FieldType is NamedSig { FullName: "Nbpf.Kernel.ProgramArray" or "Nbpf.Kernel.RingBuffer" })
            {
                var max = field.CustomAttributes.FirstOrDefault(a => a.TypeName == "Nbpf.Kernel.MaxEntriesAttribute");
                if (max is null || max.FixedArguments.Length != 1 || max.FixedArguments[0].Value is not int entries)
                {
                    diagnostics.Error(DiagnosticCodes.MapNeedsMaxEntries,
                        $"map '{type.FullName}.{field.Name}' needs [MaxEntries(n)]: a BPF map has a fixed size.", null);
                    continue;
                }

                if (field.FieldType is GenericInstSig lpm && KernelSurface.KeyedMaps.TryGetValue(lpm.Generic.FullName, out var lpmKind) && lpmKind.Kind == MapKind.LpmTrie)
                    CheckLpmKey(type, field, lpm.Arguments[0], diagnostics);

                if (field.FieldType is GenericInstSig { Generic.FullName: KernelSurface.TypedRingBuffer } typedRing)
                    // No keys: the placeholder is never written out. The event type is the one thing a ring buffer has to say about its records.
                    model.Maps.Add(new MapInfo(field, MapKind.RingBuffer, new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt32), typedRing.Arguments[0], entries) { CarriesOneEvent = true });
                else if (field.FieldType is GenericInstSig map)
                    model.Maps.Add(new MapInfo(field, KernelSurface.KeyedMaps[map.Generic.FullName].Kind, map.Arguments[0], map.Arguments[1], entries));
                else
                {
                    // The kernel fixes a program array's key and value at 4 bytes each; a ring buffer has neither (the
                    // placeholder is never written out).
                    TypeSig u32 = new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt32);
                    model.Maps.Add(new MapInfo(field, field.FieldType is NamedSig { FullName: "Nbpf.Kernel.RingBuffer" } ? MapKind.RingBuffer : MapKind.ProgramArray, u32, u32, entries));
                }

                // The creation flags the program asked for; a trie is refused by the kernel without BPF_F_NO_PREALLOC, so it has it whether the program said so or not.
                var added = model.Maps[^1];
                added.Flags = added.Kind == MapKind.LpmTrie ? MapFlagsOf(field) | 1u : MapFlagsOf(field);

                continue;
            }

            if (field.CustomAttributes.Any(a => a.TypeName == PinByNameAttribute))
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedGlobal, $"'{type.FullName}.{field.Name}' is [PinByName], which pins a map, and has type '{field.FieldType}', which is not one.", null);
                continue;
            }

            var fieldClass = TypeClass.Classify(field.FieldType);
            if (fieldClass.Kind != ClassKind.Scalar || fieldClass.Shape == Ir.IrShape.Ptr)
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedGlobal,
                    $"global '{type.FullName}.{field.Name}' has type '{field.FieldType}'; BPF global data holds integers, bools and enums.", null);
                continue;
            }

            initializers.TryGetValue(field.Name, out var initial);
            model.Globals.Add(new GlobalInfo(field, field.FieldType, initial));
        }

        foreach (var map in model.Maps)
            map.PinByName = map.Field.CustomAttributes.Any(a => a.TypeName == PinByNameAttribute);

        foreach (var method in type.Methods)
        {
            if (ProgramOf(method) is { } program)
                model.Programs.Add(program);
        }

        return model;
    }

    /// <summary>
    /// A longest-prefix-match trie's key is the kernel's <c>struct bpf_lpm_trie_key</c>: a 32-bit prefix length, and the data from the fifth byte on. A key whose layout puts anything
    /// else there (padding that an 8-byte field asks for) would have the kernel match on the wrong bytes, with no error.
    /// </summary>
    private static void CheckLpmKey(ClrType type, ClrField field, TypeSig key, DiagnosticBag diagnostics)
    {
        var layout = TypeLayouts.Of(key, out var reason);
        if (layout is null)
        {
            diagnostics.Error(DiagnosticCodes.UnsupportedType, $"the key of LPM trie '{type.FullName}.{field.Name}' is '{key}': {reason}.", null);
            return;
        }

        var ordered = layout.Fields.OrderBy(f => f.Value.Offset).ToList();
        if (ordered.Count < 2 || ordered[0].Value.Offset != 0 || ordered[0].Value.Type is not PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.UInt32 })
        {
            diagnostics.Error(DiagnosticCodes.UnsupportedType,
                $"the key of LPM trie '{type.FullName}.{field.Name}' must start with a 32-bit prefix length (a uint), then the data: '{key}' does not (Ipv4LpmKey and Ipv6LpmKey do).", null);
            return;
        }

        if (ordered[1].Value.Offset != 4)
            diagnostics.Error(DiagnosticCodes.UnsupportedType,
                $"the data of the key of LPM trie '{type.FullName}.{field.Name}' is at byte {ordered[1].Value.Offset}, and the kernel looks for it at byte 4: pack the key, [StructLayout(LayoutKind.Sequential, Pack = 1)].", null);
    }

    /// <summary>What <c>[MapFlags]</c> on a map field says, 0 without one.</summary>
    private static uint MapFlagsOf(ClrField field) =>
        field.CustomAttributes.FirstOrDefault(a => a.TypeName == "Nbpf.Kernel.MapFlagsAttribute") is { FixedArguments.Length: 1 } attribute ? Convert.ToUInt32(attribute.FixedArguments[0].Value) : 0u;

    /// <summary>The maps of Nbpf.Kernel that the object's programs read: <c>__bpf_usdt_specs</c>, where one of them is on a USDT probe.</summary>
    private static IEnumerable<ClrField> RuntimeMaps(ClrType type)
    {
        if (!type.Methods.Any(m => ProgramOf(m) is { } program && ProgramParameters.StyleOf(program) == ProbeStyle.Usdt))
            return [];

        var kernel = type.Assembly.Set.Find(KernelSurface.Assembly)
            ?? throw new InvalidOperationException($"{KernelSurface.Assembly}, which '{type.FullName}' is written against, was not found.");
        // Its map only: its constants are not globals of the object.
        return kernel.GetType(kernel.FindType(KernelSurface.UsdtRuntime)!.Value).Fields.Where(f => f.FieldType is GenericInstSig);
    }

    internal static ProgramInfo? ProgramOf(ClrMethod method)
    {
        foreach (var attribute in method.CustomAttributes)
        {
            string Text(int i) => attribute.FixedArguments[i].Value as string ?? "";
            string Sleeps() => attribute.NamedArguments.FirstOrDefault(n => n.Name == "Sleepable").Value is true ? ".s" : "";
            // The probes that may leave where they attach to the loader: [KprobeMulti] is "kprobe.multi", [Uprobe("/bin/x", "f")] "uprobe//bin/x:f".
            string Probe(string section) => attribute.FixedArguments.Length switch
            {
                0 => section,
                1 => Text(0).Length == 0 ? section : $"{section}/{Text(0)}",
                _ => $"{section}/{string.Join(':', Enumerable.Range(0, attribute.FixedArguments.Length).Select(Text))}",
            };
            switch (attribute.TypeName)
            {
                case "Nbpf.Kernel.XdpAttribute":
                    return new ProgramInfo(method, ProgramKind.Xdp, attribute.NamedArguments.FirstOrDefault(n => n.Name == "Frags").Value is true ? "xdp.frags" : "xdp");
                case "Nbpf.Kernel.TcAttribute":
                    return new ProgramInfo(method, ProgramKind.Tc, "tc");
                case "Nbpf.Kernel.TracepointAttribute":
                    return new ProgramInfo(method, ProgramKind.Tracepoint, $"tracepoint/{Text(0)}/{Text(1)}");
                case "Nbpf.Kernel.KprobeAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, $"kprobe/{Text(0)}");
                case "Nbpf.Kernel.KretprobeAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, $"kretprobe/{Text(0)}");
                case "Nbpf.Kernel.KprobeMultiAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, Probe("kprobe.multi"));
                case "Nbpf.Kernel.KretprobeMultiAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, Probe("kretprobe.multi"));
                case "Nbpf.Kernel.UprobeAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, Probe("uprobe"));
                case "Nbpf.Kernel.UretprobeAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, Probe("uretprobe"));
                case "Nbpf.Kernel.UprobeMultiAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, Probe("uprobe.multi"));
                case "Nbpf.Kernel.UretprobeMultiAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, Probe("uretprobe.multi"));
                case "Nbpf.Kernel.UsdtAttribute":
                    return new ProgramInfo(method, ProgramKind.Kprobe, Probe("usdt"));
                case "Nbpf.Kernel.FentryAttribute":
                    return new ProgramInfo(method, ProgramKind.Fentry, $"fentry{Sleeps()}/{Text(0)}");
                case "Nbpf.Kernel.FexitAttribute":
                    return new ProgramInfo(method, ProgramKind.Fexit, $"fexit{Sleeps()}/{Text(0)}");
            }
        }

        return null;
    }

    /// <summary>
    /// Reads the one static-constructor shape the compiler accepts (COMPILER.md §4): a constant
    /// stored into a static field, <c>ldc; stsfld</c>, repeated. Anything else is reported.
    /// </summary>
    private static Dictionary<string, long> ReadInitializers(ClrType type, DiagnosticBag diagnostics)
    {
        var values = new Dictionary<string, long>();
        var cctor = type.Methods.FirstOrDefault(m => m.Name == ".cctor");
        if (cctor?.Body is not { } body)
            return values;

        object? pending = null; // the constant on the stack: an int or a long, as in IL
        foreach (var instruction in body.Instructions)
        {
            var op = instruction.OpCode;
            if (op == OpCodes.Ret)
                break;
            if (instruction.Operand is int i && op.Name!.StartsWith("ldc.i4", StringComparison.Ordinal))
                pending = i;
            else if (op.Name!.StartsWith("ldc.i4.", StringComparison.Ordinal) && instruction.Operand is null)
                pending = ImplicitConstant(op);
            else if (instruction.Operand is long l && op == OpCodes.Ldc_I8)
                pending = l;
            else if (pending is not null && Converted(op, pending) is { } converted)
                pending = converted;
            else if (op == OpCodes.Stsfld && instruction.Operand is FieldRef field && pending is { } value)
            {
                values[field.Name] = value is int narrow ? narrow : (long)value;
                pending = null;
            }
            else
            {
                diagnostics.Error(DiagnosticCodes.BadStaticConstructor,
                    $"the static constructor of '{type.FullName}' may only assign constants to fields (it becomes the initial value of .rodata/.data); found '{op.Name}'.",
                    body.SourceAt(instruction.Offset) is { } point ? new SourceLocation(point.Document, point.StartLine, point.StartColumn) : null);
                break;
            }
        }

        return values;
    }

    /// <summary>What a conversion makes of an int or long constant, or null when the instruction is not one that is read.</summary>
    private static object? Converted(OpCode op, object value)
    {
        if (op == OpCodes.Conv_I8)
            return value is int i ? (long)i : value;
        if (op == OpCodes.Conv_U8)
            return value is int u ? (long)(uint)u : value; // zero-extends
        if (op == OpCodes.Conv_I4 || op == OpCodes.Conv_U4)
            return value is long l ? unchecked((int)l) : value;
        return null;
    }

    private static int ImplicitConstant(OpCode op) => op.Name switch
    {
        "ldc.i4.m1" => -1,
        var name => int.Parse(name![7..], System.Globalization.CultureInfo.InvariantCulture),
    };
}
