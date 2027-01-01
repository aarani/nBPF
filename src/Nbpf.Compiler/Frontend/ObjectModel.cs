using System.Reflection.Emit;
using System.Reflection.Metadata;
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

    /// <summary>An freplace program: it takes the place of a function of another program, with that function's parameters.</summary>
    Freplace,
    CgroupSkb,
    CgroupSock,
    CgroupSockAddr,
    CgroupDevice,
    CgroupSysctl,
    CgroupSockopt,
    SockOps,
    SkMsg,
    SkSkb,
    SkReuseport,
    SkLookup,
    FlowDissector,
    SocketFilter,
    LwtIn,
    LwtOut,
    LwtXmit,
    LwtSeg6Local,
    LircMode2,
    Netfilter,
    RawTracepoint,
    RawTracepointWritable,
    BtfTracepoint,
    FmodRet,
    Lsm,
    LsmCgroup,
    Iterator,
    Syscall,
    PerfEvent,
    StructOps,

    /// <summary>A program on a netkit device, on the primary or the peer end (the section says which).</summary>
    Netkit,
}

/// <summary>A method marked as a BPF program entry point.</summary>
public sealed class ProgramInfo(ClrMethod method, ProgramKind kind, string section)
{
    public ClrMethod Method { get; } = method;
    public ProgramKind Kind { get; } = kind;

    /// <summary>The ELF section name a loader finds the program by: <c>xdp</c>, <c>tracepoint/sched/sched_switch</c>.</summary>
    public string Section { get; } = section;

    /// <summary>The program's name in the object, its ELF symbol: the method's, and for a member of an interface the class's and the method's.</summary>
    public string Name { get; init; } = method.Name;

    /// <summary>For a member of a <c>[StructOps]</c> class: the interface's structure and member it implements.</summary>
    internal StructOpsSlot? Slot { get; init; }

    /// <summary>An fentry or fexit program on a function of a BPF program, not of the kernel: the pinned kernel says nothing of it, and the loader is told the program.</summary>
    internal bool OnBpfProgram { get; init; }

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

    // The maps that are not tables of keys and values (MapSurface says what each one's definition has).
    PerfEventArray,
    StackTrace,
    CgroupArray,
    DevMap,
    DevMapHash,
    CpuMap,
    XskMap,
    SockMap,
    SockHash, ReusePortSockArray,
    SkStorage,
    InodeStorage,
    TaskStorage,
    CgrpStorage,
    CgroupStorage,
    PerCpuCgroupStorage,
    ArrayOfMaps,
    HashOfMaps,
    BloomFilter,
    UserRingBuffer,
    Arena,
}

/// <summary>A static field that is a map (<c>ArrayMap</c>, <c>RingBuffer</c> and the rest of the map types), or the template of the inner maps of a map of maps.</summary>
public sealed class MapInfo
{
    public MapInfo(ClrField field, MapKind kind, TypeSig key, TypeSig value, int maxEntries)
        : this(field.Name, kind, key, value, maxEntries) => Field = field;

    public MapInfo(string name, MapKind kind, TypeSig key, TypeSig value, int maxEntries)
    {
        (Name, Kind, Key, Value, MaxEntries) = (name, kind, key, value, maxEntries);
    }

    /// <summary>The field that declares the map; an inner map's template has none.</summary>
    public ClrField Field { get; private set; } = null!;

    internal MapInfo Of(ClrField field)
    {
        Field = field;
        return this;
    }

    public string Name { get; }
    public MapKind Kind { get; }
    public TypeSig Key { get; internal set; }
    public TypeSig Value { get; internal set; }

    /// <summary>0 for a map with no size of its own (the storage maps), or whose size the loader picks (a perf event array).</summary>
    public int MaxEntries { get; }

    /// <summary>The kernel's <c>BPF_MAP_TYPE_*</c>.</summary>
    public int BpfType { get; internal set; }

    /// <summary>False for a map with no key, or no value.</summary>
    internal bool HasKey { get; set; } = true;
    internal bool HasValue { get; set; } = true;

    /// <summary>The key's and value's size, for a map the kernel takes no BTF for: the definition says <c>key_size</c> and <c>value_size</c> in place of the types.</summary>
    internal int KeyBytes { get; set; }
    internal int ValueBytes { get; set; }

    /// <summary><c>map_extra</c>: a bloom filter's number of hash functions.</summary>
    internal ulong Extra { get; set; }

    /// <summary>A map of maps' inner maps (<c>values</c>).</summary>
    internal MapInfo? Inner { get; set; }

    /// <summary>True for a <c>RingBuffer&lt;TEvent&gt;</c>, whose <see cref="Value"/> is the event it carries (the untyped <c>RingBuffer</c> has a placeholder there).</summary>
    public bool CarriesOneEvent { get; internal set; }

    /// <summary>The flags the map is created with (<c>map_flags</c>): what <c>[MapFlags]</c> says, and what its type needs (a trie's <c>BPF_F_NO_PREALLOC</c>).</summary>
    public uint Flags { get; internal set; }

    /// <summary>True for a <c>[PinByName]</c> map (<c>__uint(pinning, LIBBPF_PIN_BY_NAME)</c>).</summary>
    public bool PinByName { get; internal set; }

    /// <summary>True for a map of Nbpf.Kernel's own, which every object that reads it has: its symbol is weak, so that a static linker makes one map of them.</summary>
    internal bool Weak { get; set; }
}

/// <summary>
/// Global data: a static field (<c>.rodata</c> when <c>readonly</c>, else <c>.data</c> or <c>.bss</c>, M11), or a string literal a program gives a helper, which is
/// in <c>.rodata</c> with its NUL.
/// </summary>
public sealed class GlobalInfo
{
    public GlobalInfo(ClrField field, TypeSig type, long? initial)
    {
        (Field, Name, Type, ReadOnly, Initial) = (field, field.Name, type, field.IsInitOnly, initial);
    }

    /// <summary>The field that declares the global; a string literal has none.</summary>
    public ClrField? Field { get; }

    /// <summary>True for an <c>[ArenaGlobal]</c> field, which lives in the object's arena.</summary>
    public bool InArena { get; init; }

    public GlobalInfo(string name, string literal, bool readOnly = true)
    {
        (Name, ReadOnly, Literal) = (name, readOnly, [.. System.Text.Encoding.UTF8.GetBytes(literal), 0]);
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
public sealed record KernelVariable(string Name, TypeSig Type)
{
    /// <summary>The <c>[Ksym]</c> field that declares it.</summary>
    public ClrField? Field { get; init; }
}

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
    public List<StructOpsInfo> StructOps { get; } = [];

    // What a program names is a field, found by which field it is and not by what it is called: another class may have one of the same name.
    public KernelVariable? FindKernelVariable(FieldRef field) => KernelVariables.FirstOrDefault(v => Is(v.Field, field));

    /// <summary>The map a static field belongs to, if it is one.</summary>
    public MapInfo? FindMap(FieldRef field) => Maps.FirstOrDefault(m => Is(m.Field, field));

    public GlobalInfo? FindGlobal(FieldRef field) => Globals.FirstOrDefault(g => Is(g.Field, field));

    /// <summary>True for a field the object's class declares.</summary>
    internal bool Declares(FieldRef field) =>
        field.Definition is { } definition && definition.Assembly == Type.Assembly && Type.Fields.Any(f => definition.Handle == f.Handle);

    private static bool Is(ClrField? declared, FieldRef field) =>
        declared is not null && field.Definition is { } definition && definition.Assembly == declared.DeclaringType.Assembly && definition.Handle == declared.Handle;

    private readonly Dictionary<(string, bool), GlobalInfo> _literals = [];

    /// <summary>
    /// The global that holds a string literal: one for each different text. A <paramref name="writable"/> one is in <c>.data</c>, for a kernel function that
    /// takes a plain <c>char *</c>, which the verifier will not point at read-only data (C's <c>scx_bpf_error</c> keeps its format so).
    /// </summary>
    internal GlobalInfo Literal(string text, bool writable = false)
    {
        if (!_literals.TryGetValue((text, writable), out var literal))
        {
            // The name is generated, so it gives way to a field or method of the class: they would be two symbols of one name.
            var name = $"__str{_literals.Count}";
            while (Type.Fields.Any(f => f.Name == name) || Type.Methods.Any(m => m.Name == name))
                name += "_";
            _literals[(text, writable)] = literal = new GlobalInfo(name, text, readOnly: !writable);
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

            if (type.CustomAttributes.Any(a => a.TypeName == StructOpsReader.ClassAttribute) && !IsNestedInObject(assembly, type))
                diagnostics.Error(DiagnosticCodes.Signature, $"'{type.FullName}' is marked [StructOps] and is not nested in a [BpfObject] class, so nothing compiles it.", null, type.FullName);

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

    private static bool IsNestedInObject(LoadedAssembly assembly, ClrType type) =>
        type.Definition.GetDeclaringType() is { IsNil: false } outer && assembly.GetType(outer).CustomAttributes.Any(a => a.TypeName == BpfObjectAttribute);

    public static BpfObjectModel ReadObject(ClrType type, string license, DiagnosticBag diagnostics)
    {
        var model = new BpfObjectModel(type, license);

        // A static class is abstract and sealed in IL, and C# then allows only static members. In any other class a method can take 'this' as its first
        // argument, which would move a program's context from R1 to R2, and a field can be one that is neither a map nor a global.
        const System.Reflection.TypeAttributes Static = System.Reflection.TypeAttributes.Abstract | System.Reflection.TypeAttributes.Sealed;
        if ((type.Attributes & Static) != Static)
        {
            diagnostics.Error(DiagnosticCodes.NonStaticObject,
                $"[BpfObject] class '{type.FullName}' must be declared 'static class': a program or callback has to be a static method (the first argument of an instance method is 'this', not the context), and a map or global a static field.", null, type.FullName);
            return model;
        }

        var initializers = ReadInitializers(type, diagnostics);

        // A const is a static field in IL with no storage, and the C# compiler has already put its value wherever it is used.
        foreach (var field in type.Fields.Where(f => f.IsLiteral))
            RefuseAttributes(type, field, [.. MapAttributes, ArenaGlobalAttribute], "a const, which is neither a map nor a global", diagnostics);

        foreach (var field in type.Fields.Where(f => f.IsStatic && !f.IsLiteral).Concat(RuntimeMaps(type)))
        {
            // A static auto-property's storage is a field the C# compiler names '<Count>k__BackingField': no name for a map or a global, or for BTF.
            if (field.Name.StartsWith('<'))
            {
                diagnostics.Error(DiagnosticCodes.StaticProperty,
                    $"'{type.FullName}.{field.Name[1..field.Name.IndexOf('>')]}' is a property; a map or a global is a static field: declare it without '{{ get; set; }}'.", null, $"{type.FullName}.{field.Name[1..field.Name.IndexOf('>')]}");
                continue;
            }

            // The CLR would give each thread a copy; a map or a global is one, and every CPU writes the same one.
            if (field.CustomAttributes.Any(a => a.TypeName == "System.ThreadStaticAttribute"))
                diagnostics.Error(DiagnosticCodes.UnsupportedGlobal,
                    $"'{type.FullName}.{field.Name}' is [ThreadStatic], and BPF has no thread-local storage (a map or a global is one, shared by all CPUs): for a value per CPU declare " +
                    "a PerCpuArrayMap<uint, T> with [MaxEntries(1)] and look up key 0, and for a value per task a TaskStorage<T>.", null, $"{type.FullName}.{field.Name}");

            if (!MapSurface.IsMapType(field.FieldType))
                RefuseAttributes(type, field, MapAttributes, $"of type '{field.FieldType}', which is not a map", diagnostics);

            if (field.CustomAttributes.Any(a => a.TypeName == "Nbpf.Kernel.KsymAttribute"))
            {
                RefuseAttributes(type, field, [ArenaGlobalAttribute], "[Ksym], a variable of the kernel, which lives in the kernel's memory", diagnostics);
                if (field.FieldType is GenericInstSig { Generic.FullName: "Nbpf.Kernel.PercpuPtr`1" } perCpu)
                    model.KernelVariables.Add(new KernelVariable(field.Name, perCpu.Arguments[0]) { Field = field });
                else
                    diagnostics.Error(DiagnosticCodes.UnsupportedGlobal, $"'{type.FullName}.{field.Name}' is [Ksym] and has type '{field.FieldType}'; a kernel variable is declared as a PercpuPtr<T>.", null, $"{type.FullName}.{field.Name}");
                continue;
            }

            if (MapSurface.IsMapType(field.FieldType))
            {
                if (ReadMap(type, field, diagnostics) is { } map)
                {
                    map.Weak = !type.Fields.Contains(field); // one of RuntimeMaps
                    model.Maps.Add(map);
                }
                continue;
            }

            var fieldClass = TypeClass.Classify(field.FieldType);
            if (fieldClass.Kind != ClassKind.Scalar || fieldClass.Shape == Ir.IrShape.Ptr)
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedGlobal,
                    $"global '{type.FullName}.{field.Name}' has type '{field.FieldType}'; BPF global data holds integers, bools and enums.", null, $"{type.FullName}.{field.Name}");
                continue;
            }

            initializers.TryGetValue(field.Handle, out var initial);
            var inArena = field.CustomAttributes.Any(a => a.TypeName == "Nbpf.Kernel.ArenaGlobalAttribute");
            model.Globals.Add(new GlobalInfo(field, field.FieldType, initial) { InArena = inArena });
        }

        // The maps of Nbpf.Kernel an object takes in have names in the object, which a field of the class's cannot have too: each is a symbol, found by its name.
        foreach (var same in model.Maps.Select(m => m.Name).Concat(model.Globals.Select(g => g.Name)).Concat(model.KernelVariables.Select(v => v.Name))
                     .GroupBy(name => name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            diagnostics.Error(DiagnosticCodes.AmbiguousName,
                $"'{type.FullName}.{same.Key}' has the name of a map that Nbpf.Kernel adds to an object with USDT programs: rename the field.", null, $"{type.FullName}.{same.Key}");

        foreach (var map in model.Maps)
            map.PinByName = map.Field.CustomAttributes.Any(a => a.TypeName == PinByNameAttribute);

        if (model.Globals.Any(g => g.InArena) && model.Maps.Count(m => m.Kind == MapKind.Arena) != 1)
            diagnostics.Error(DiagnosticCodes.UnsupportedGlobal, $"'{type.FullName}' has [ArenaGlobal] fields, which live in the object's arena: declare exactly one 'static Arena' with [MaxEntries].", null, type.FullName);

        StructOpsReader.Read(model, type, diagnostics);

        foreach (var method in type.Methods)
        {
            var programs = ProgramsOf(method).ToList();
            if (programs.Count == 0)
                continue;

            if (programs.Count > 1)
                diagnostics.Error(DiagnosticCodes.AmbiguousName,
                    $"'{type.FullName}.{method.Name}' is marked as {programs.Count} programs ({string.Join(", ", programs.Select(p => p.Describe()))}), and one method is one program: keep one attribute, and give each of the others its own method.", null, $"{type.FullName}.{method.Name}");
            model.Programs.Add(programs[0]);
        }

        foreach (var same in model.Programs.GroupBy(p => p.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            var methods = same.Select(p => $"[{p.Kind}] {same.Key}({string.Join(", ", p.Method.Signature.Parameters.Select(t => t.ToString()!.Split('.', '+')[^1]))})");
            diagnostics.Error(DiagnosticCodes.AmbiguousName,
                $"[BpfObject] class '{type.FullName}' has programs of one name, {string.Join(" and ", methods)}: a program is found by its method's name, so rename all but one.", null, type.FullName);
        }

        return model;
    }

    /// <summary>The map a field declares, from its type and attributes.</summary>
    private static MapInfo? ReadMap(ClrType type, ClrField field, DiagnosticBag diagnostics)
    {
        ClrAttribute? Attribute(string name) => field.CustomAttributes.FirstOrDefault(a => a.TypeName == $"Nbpf.Kernel.{name}Attribute");
        int? Number(string name) => Attribute(name) is { FixedArguments.Length: 1 } a && a.FixedArguments[0].Value is int value ? value : null;
        uint Flags(string name) => Attribute(name) is { FixedArguments.Length: 1 } a ? Convert.ToUInt32(a.FixedArguments[0].Value) : 0u;

        if (field.FieldType is GenericInstSig { Generic.FullName: "Nbpf.Kernel.LpmTrieMap`2" } trie)
            CheckLpmKey(type, field, trie.Arguments[0], diagnostics);

        var options = new MapSurface.Options(Number("MaxEntries"), Flags("MapFlags"), Number("StackDepth"), Number("BloomHashes"), Number("InnerMaxEntries"), Flags("InnerMapFlags"),
            Attribute("ArenaAddress") is { FixedArguments.Length: 1 } at && at.FixedArguments[0].Value is ulong address ? address : null);
        var member = $"{type.FullName}.{field.Name}";
        var declared = MapSurface.Declare(field.Name, field.FieldType, options, diagnostics, member, member);
        if (declared is null)
            return null;

        // An attribute that says something of one kind of map says nothing of another: refused, not ignored. A map of maps has its inner maps' attributes.
        bool Is(MapKind kind) => declared.Kind == kind || declared.Inner?.Kind == kind;
        var ofMaps = declared.Kind is MapKind.ArrayOfMaps or MapKind.HashOfMaps;
        foreach (var (attribute, applies, whose) in new[]
                 {
                     ("StackDepth", Is(MapKind.StackTrace), "a StackTraceMap"),
                     ("BloomHashes", Is(MapKind.BloomFilter), "a BloomFilter"),
                     ("InnerMaxEntries", ofMaps, "a map of maps (ArrayOfMaps, HashOfMaps)"),
                     ("InnerMapFlags", ofMaps, "a map of maps (ArrayOfMaps, HashOfMaps)"),
                     ("ArenaAddress", declared.Kind == MapKind.Arena, "an Arena"),
                     ("ArenaGlobal", false, "a global, not of a map"),
                 })
        {
            if (!applies && Attribute(attribute) is not null)
                diagnostics.Error(DiagnosticCodes.UnsupportedType, $"map '{member}' is [{attribute}], which is for {whose}: remove it.", null, member);
        }

        return declared.Of(field);
    }

    /// <summary>The attributes that say what a map is made with: on any other field they would say nothing, so they are refused there.</summary>
    private static readonly string[] MapAttributes =
    [
        "MaxEntries", "MapFlags", "PinByName", "StackDepth", "BloomHashes", "InnerMaxEntries", "InnerMapFlags", "ArenaAddress",
    ];

    private const string ArenaGlobalAttribute = "ArenaGlobal";

    private static void RefuseAttributes(ClrType type, ClrField field, string[] attributes, string what, DiagnosticBag diagnostics)
    {
        foreach (var attribute in attributes.Where(name => field.CustomAttributes.Any(a => a.TypeName == $"Nbpf.Kernel.{name}Attribute")))
        {
            var purpose = attribute == ArenaGlobalAttribute ? "puts a global in the arena" : attribute == "PinByName" ? "pins a map" : "says how a map is made";
            diagnostics.Error(DiagnosticCodes.UnsupportedGlobal,
                $"'{type.FullName}.{field.Name}' is [{attribute}], which {purpose}, but it is {what}: remove the attribute, or declare the field as the map it is meant to be.", null, $"{type.FullName}.{field.Name}");
        }
    }

    /// <summary>
    /// A longest-prefix-match trie's key is the kernel's <c>struct bpf_lpm_trie_key</c>: a 32-bit prefix length, and the data from the fifth byte on. A key whose layout puts anything
    /// else there (padding that an 8-byte field asks for) would have the kernel match on the wrong bytes, with no error.
    /// </summary>
    private static void CheckLpmKey(ClrType type, ClrField field, TypeSig key, DiagnosticBag diagnostics)
    {
        var layout = TypeLayouts.Of(key, out _);
        if (layout is null)
            return; // a key with no layout, which the map's declaration reports

        var ordered = layout.Fields.OrderBy(f => f.Value.Offset).ToList();
        if (ordered.Count < 2 || ordered[0].Value.Offset != 0 || ordered[0].Value.Type is not PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.UInt32 })
        {
            diagnostics.Error(DiagnosticCodes.UnsupportedType,
                $"the key of LPM trie '{type.FullName}.{field.Name}' must start with a 32-bit prefix length (a uint), then the data: '{key}' does not (Ipv4LpmKey and Ipv6LpmKey do).", null, $"{type.FullName}.{field.Name}");
            return;
        }

        if (ordered[1].Value.Offset != 4)
            diagnostics.Error(DiagnosticCodes.UnsupportedType,
                $"the data of the key of LPM trie '{type.FullName}.{field.Name}' is at byte {ordered[1].Value.Offset}, and the kernel looks for it at byte 4: pack the key, [StructLayout(LayoutKind.Sequential, Pack = 1)].", null, $"{type.FullName}.{field.Name}");
    }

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

    internal static ProgramInfo? ProgramOf(ClrMethod method) => ProgramsOf(method).FirstOrDefault();

    /// <summary>What each program attribute of a method makes of it. A method is one program, so more than one is refused where the object is read.</summary>
    private static IEnumerable<ProgramInfo> ProgramsOf(ClrMethod method) =>
        method.CustomAttributes.Select(attribute => ProgramOf(method, attribute)).OfType<ProgramInfo>();

    private static ProgramInfo? ProgramOf(ClrMethod method, ClrAttribute attribute)
    {
        string Text(int i) => attribute.FixedArguments[i].Value as string ?? "";
        string Sleeps() => attribute.NamedArguments.FirstOrDefault(n => n.Name == "Sleepable").Value is true ? ".s" : "";
        bool OnBpfProgram() => attribute.NamedArguments.FirstOrDefault(n => n.Name == "BpfProgram").Value is true;
        // The probes that may leave where they attach to the loader: [KprobeMulti] is "kprobe.multi", [Uprobe("/bin/x", "f")] "uprobe//bin/x:f".
        string Probe(string section) => attribute.FixedArguments.Length switch
        {
            0 => section,
            1 => Text(0).Length == 0 ? section : $"{section}/{Text(0)}",
            _ => $"{section}/{string.Join(':', Enumerable.Range(0, attribute.FixedArguments.Length).Select(Text))}",
        };
        if ((ProgramTypes.Of(attribute) ?? TracingProgramTypes.Of(attribute)) is var (kind, section))
            return new ProgramInfo(method, kind, section);
        switch (attribute.TypeName)
        {
            case "Nbpf.Kernel.XdpAttribute":
                return new ProgramInfo(method, ProgramKind.Xdp, attribute.NamedArguments.FirstOrDefault(n => n.Name == "Frags").Value is true ? "xdp.frags" : "xdp");
            case "Nbpf.Kernel.XdpDevMapAttribute":
                return new ProgramInfo(method, ProgramKind.Xdp, attribute.NamedArguments.FirstOrDefault(n => n.Name == "Frags").Value is true ? "xdp.frags/devmap" : "xdp/devmap");
            case "Nbpf.Kernel.XdpCpuMapAttribute":
                return new ProgramInfo(method, ProgramKind.Xdp, attribute.NamedArguments.FirstOrDefault(n => n.Name == "Frags").Value is true ? "xdp.frags/cpumap" : "xdp/cpumap");
            case "Nbpf.Kernel.TcAttribute":
                return new ProgramInfo(method, ProgramKind.Tc, "tc");
            case "Nbpf.Kernel.NetkitAttribute":
                return new ProgramInfo(method, ProgramKind.Netkit, attribute.NamedArguments.FirstOrDefault(n => n.Name == "Peer").Value is true ? "netkit/peer" : "netkit/primary");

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
            case "Nbpf.Kernel.KprobeSessionAttribute":
                return new ProgramInfo(method, ProgramKind.Kprobe, Probe("kprobe.session"));
            case "Nbpf.Kernel.UprobeSessionAttribute":
                return new ProgramInfo(method, ProgramKind.Kprobe, Probe("uprobe.session"));
            case "Nbpf.Kernel.UsdtAttribute":
                return new ProgramInfo(method, ProgramKind.Kprobe, Probe("usdt"));
            case "Nbpf.Kernel.FentryAttribute":
                return new ProgramInfo(method, ProgramKind.Fentry, $"fentry{Sleeps()}/{Text(0)}") { OnBpfProgram = OnBpfProgram() };
            case "Nbpf.Kernel.FexitAttribute":
                return new ProgramInfo(method, ProgramKind.Fexit, $"fexit{Sleeps()}/{Text(0)}") { OnBpfProgram = OnBpfProgram() };
            case "Nbpf.Kernel.FreplaceAttribute":
                return new ProgramInfo(method, ProgramKind.Freplace, $"freplace/{Text(0)}");
        }

        return null;
    }

    /// <summary>
    /// Reads the one static-constructor shape the compiler accepts (docs/compiler/authoring-surface.md): a constant
    /// stored into a static field, <c>ldc; stsfld</c>, repeated. Anything else is reported.
    /// </summary>
    private static Dictionary<FieldDefinitionHandle, long> ReadInitializers(ClrType type, DiagnosticBag diagnostics)
    {
        var values = new Dictionary<FieldDefinitionHandle, long>();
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
                if (type.Fields.FirstOrDefault(f => field.Definition is { } definition && definition.Assembly == type.Assembly && definition.Handle == f.Handle) is not { } own)
                {
                    diagnostics.Error(DiagnosticCodes.BadStaticConstructor,
                        $"the static constructor of '{type.FullName}' stores to '{field.DeclaringType}.{field.Name}', which is not one of its own fields: the object has no such global to give the value to. " +
                        "Set it where it is declared.",
                        body.SourceAt(instruction.Offset) is { } stored ? SourceLocations.Of(stored) : null);
                    break;
                }

                values[own.Handle] = value is int narrow ? narrow : (long)value;
                pending = null;
            }
            else
            {
                diagnostics.Error(DiagnosticCodes.BadStaticConstructor,
                    $"the static constructor of '{type.FullName}' may only assign constants to fields (it becomes the initial value of .rodata/.data); found '{op.Name}'.",
                    body.SourceAt(instruction.Offset) is { } point ? SourceLocations.Of(point) : null);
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
