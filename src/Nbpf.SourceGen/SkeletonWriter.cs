using System.Globalization;
using System.Text;
using Nbpf.Btf;

namespace Nbpf.SourceGen;

/// <summary>
/// Writes the C# for one object's skeleton: a class that loads the object (read from the host's assembly, where the build embedded it) and has its programs, maps and
/// read-only globals as typed members. Pure text in, text out, so the output can be compared with what is expected and compiled by a test.
/// </summary>
internal static class SkeletonWriter
{
    /// <param name="description">The object.</param>
    /// <param name="namespaceName">The namespace the class goes in (the host's own, by default).</param>
    /// <param name="assemblyName">The assembly of the project the program is in, which names the resource the build embedded the object as (<c>Nbpf/&lt;assembly&gt;/&lt;Type&gt;.bpf.o</c>).</param>
    /// <param name="findHostType">Looks for a type of the host that is a struct the object has, so that a struct shared with the program is one type; null when it has none.</param>
    internal static string Write(ObjectDescription description, string namespaceName, string assemblyName, Func<StructShape, string?>? findHostType = null)
    {
        var className = Names.Pascal(description.Name) + "Skeleton";
        var resource = $"Nbpf/{assemblyName}/{description.Name}.bpf.o";
        var taken = new HashSet<string>(StringComparer.Ordinal) { className };
        var types = new TypeMap(findHostType ?? (_ => null), taken);
        types.Reserve(description.Maps.SelectMany(m => new[] { m.Key, m.Value, m.Event }));

        var members = new StringBuilder();   // properties
        var fields = new StringBuilder();    // what the properties of the writable globals are over
        var assignments = new StringBuilder(); // the constructor's body
        var skipped = new List<string>();
        var disposables = new List<string>(); // the members to dispose before the object

        foreach (var program in description.Programs)
        {
            var name = Names.Unique(Names.Pascal(program.Name), "Program", taken);
            if (ProgramKinds.WrapperFor(program.Section) is { } wrapper)
            {
                // Its kind is known, so it is the kind: only the ways of attaching that kind has, and the plain program under Program.
                members.AppendLine($"        /// <summary>The program <c>{program.Name}</c> (section <c>{program.Section}</c>), as the kind it is: <c>Attach</c> it, and reach the rest through <c>Program</c>.</summary>");
                members.AppendLine($"        public global::Nbpf.Core.{wrapper} {name} {{ get; }}");
                members.AppendLine();
                assignments.AppendLine($"            {name} = new global::Nbpf.Core.{wrapper}(loaded.Programs[\"{program.Name}\"]);");
                continue;
            }

            var structOps = program.Section.StartsWith("struct_ops", StringComparison.Ordinal);
            var use = program.Section switch
            {
                "xdp/devmap" => "which is not attached: it goes in a device map's entry, with <c>Set</c>",
                "xdp/cpumap" => "which is not attached: it goes in a CPU map's entry, with <c>Set</c>",
                _ when structOps => "which is registered as part of the implementation that names it, and is not loaded when none does",
                _ => "which has no typed kind here: attach it with the <c>Attach…</c> method of <c>BpfProgram</c> for its type",
            };
            members.AppendLine($"        /// <summary>The program <c>{program.Name}</c> (section <c>{program.Section}</c>), {use}.</summary>");
            // The loader leaves out a struct_ops program no variable of the object names, as libbpf does: its member says so rather than not being found.
            var found = structOps
                ? $"Loaded.Programs.TryGetValue(\"{program.Name}\", out var program) ? program : throw new global::System.InvalidOperationException(\"The struct_ops program '{program.Name}' is not loaded: no struct_ops variable of the object names it, so there is no member for it to implement.\")"
                : $"Loaded.Programs[\"{program.Name}\"]";
            members.AppendLine($"        public global::Nbpf.Core.BpfProgram {name} => {found};");
            members.AppendLine();
        }

        foreach (var implementation in description.StructOps)
        {
            var name = Names.Unique(Names.Pascal(implementation), "StructOps", taken);
            members.AppendLine($"        /// <summary>The implementation <c>{implementation}</c> of a kernel interface (struct_ops): <c>Attach</c> registers it.</summary>");
            members.AppendLine($"        public global::Nbpf.Core.BpfStructOps {name} => Loaded.StructOps[\"{implementation}\"];");
            members.AppendLine();
        }

        // Every member is named before the first struct is written, which must take none of their names.
        // The USDT argument specs are the loader's, which fills them as it attaches.
        var maps = description.Maps.Where(map => !map.Name.StartsWith("__bpf_usdt", StringComparison.Ordinal))
            .Select(map => (map, Name: Names.Unique(Names.Pascal(map.Name), "Map", taken))).ToList();
        var globals = description.Globals.Select(global =>
        {
            var type = global.Size is 1 or 2 or 4 or 8 ? Scalar(global.Type) : null;
            var property = type is not null && global.Kind != GlobalKind.ReadOnly ? Names.Unique(Names.Pascal(global.Name), "Global", taken) : null;
            if (property is not null)
                taken.Add("_global" + property);
            return (global, type, property);
        }).ToList();

        foreach (var (map, name) in maps)
        {
            var (type, create) = MapMember(map, types);
            members.AppendLine($"        /// <summary>The map <c>{map.Name}</c>{Describe(map)}.</summary>");
            members.AppendLine($"        public {type} {name} {{ get; }}");
            members.AppendLine();
            assignments.AppendLine($"            {name} = {create.Replace("MAP", $"loaded.Maps[\"{map.Name}\"]")};");
            if (type.StartsWith("global::Nbpf.Core.BpfRingBuf<", StringComparison.Ordinal) || map.Type == ObjectDescription.MapUserRingBuf)
                disposables.Add(name); // a consumer or producer holds the buffer's pages mapped: it goes before the object does
        }

        // Read-only globals: what the host can set before the program is verified, with the value the program was compiled with.
        var options = new StringBuilder();
        var constants = new StringBuilder();
        var defaults = new StringBuilder();
        var settable = new List<string>(); // the same, for IBpfSkeleton
        foreach (var (global, type, property) in globals)
        {
            if (type is null)
            {
                skipped.Add($"{global.Name} ({global.Section}, {global.Size} bytes, not an integer)");
                continue;
            }

            // A writable global is read and written while the program runs: a property over the loaded object's own view of it.
            if (property is not null)
            {
                var field = "_global" + property;
                fields.AppendLine($"        private readonly global::Nbpf.Core.Maps.BpfGlobal<{type}> {field};");
                members.AppendLine($"        /// <summary>The program's global <c>{global.Name}</c> ({global.Section}), as the program has it now: read it, or set it for the program's next run.</summary>");
                members.AppendLine($"        public {type} {property}");
                members.AppendLine("        {");
                members.AppendLine($"            get => {field}.Value;");
                members.AppendLine($"            set => {field}.Value = value;");
                members.AppendLine("        }");
                members.AppendLine();
                assignments.AppendLine($"            {field} = loaded.Global<{type}>(\"{global.Name}\");");
                continue;
            }

            var name = Names.Pascal(global.Name);
            var literal = Literal(type, global.Default);
            settable.Add($"new global::Nbpf.Core.ObjectFile.BpfConstant(\"{global.Name}\", \"{name}\", global::System.TypeCode.{TypeCodeOf(type)})");
            options.AppendLine($"            /// <summary>Sets <c>{global.Name}</c> before the program is verified, which then sees it as a constant. Unset, it stays what the program was compiled with, {literal}.</summary>");
            options.AppendLine($"            public {type}? {name} {{ get; init; }}");
            options.AppendLine();
            constants.AppendLine(type == "bool"
                ? $"            if (options.{name} is {{ }} {Local(name)}) constants[\"{global.Name}\"] = {Local(name)} ? 1 : 0;"
                : type == "ulong"
                    ? $"            if (options.{name} is {{ }} {Local(name)}) constants[\"{global.Name}\"] = unchecked((long){Local(name)});"
                    : $"            if (options.{name} is {{ }} {Local(name)}) constants[\"{global.Name}\"] = {Local(name)};");
            defaults.AppendLine($"            /// <summary>What <c>{global.Name}</c> was compiled as.</summary>");
            defaults.AppendLine($"            public const {type} {name} = {literal};");
        }

        var text = new StringBuilder();
        text.AppendLine("// <auto-generated>");
        text.AppendLine($"// Generated by Nbpf.SourceGen from {description.Name}.bpf.o. Do not edit: it is written again on every build.");
        text.AppendLine("// </auto-generated>");
        text.AppendLine("#nullable enable");
        text.AppendLine("#pragma warning disable");
        text.AppendLine();
        text.AppendLine($"namespace {Names.Namespace(namespaceName)}");
        text.AppendLine("{");
        text.AppendLine($"    /// <summary>The BPF object <c>{description.Name}</c>, loaded: its programs, its maps and its read-only globals as members. <see cref=\"Load\"/> loads it into the kernel, <see cref=\"Dispose\"/> unloads it.</summary>");
        var contract = $"global::Nbpf.Core.ObjectFile.IBpfSkeleton<{className}>";
        text.AppendLine($"    public sealed class {className} : global::System.IDisposable, {contract}");
        text.AppendLine("    {");
        text.AppendLine("        /// <summary>What can be set before the object is loaded.</summary>");
        text.AppendLine("        public sealed class Options");
        text.AppendLine("        {");
        text.Append(options);
        text.AppendLine("            /// <summary>The loader's own options (the BTF to relocate against, the kernel's features, what to pin); its <c>Constants</c> are added to by the properties above.</summary>");
        text.AppendLine("            public global::Nbpf.Core.ObjectFile.BpfLoadOptions? Advanced { get; init; }");
        text.AppendLine("        }");
        text.AppendLine();
        text.AppendLine("        /// <summary>The values the read-only globals were compiled with.</summary>");
        text.AppendLine("        public static class Defaults");
        text.AppendLine("        {");
        text.Append(defaults);
        text.AppendLine("        }");
        text.AppendLine();
        foreach (var generated in types.GeneratedStructs)
        {
            text.Append(generated);
            text.AppendLine();
        }
        text.Append(fields);
        text.AppendLine("        /// <summary>The loaded object, for what a member here does not cover.</summary>");
        text.AppendLine("        public global::Nbpf.Core.ObjectFile.BpfObject Loaded { get; }");
        text.AppendLine();
        text.Append(members);
        text.AppendLine($"        private {className}(global::Nbpf.Core.ObjectFile.BpfObject loaded)");
        text.AppendLine("        {");
        text.AppendLine("            Loaded = loaded;");
        text.Append(assignments);
        text.AppendLine("        }");
        text.AppendLine();
        text.AppendLine("        /// <summary>Loads the object into the kernel: every map is created and every program is verified. Needs <c>CAP_BPF</c> (and <c>CAP_PERFMON</c>, <c>CAP_NET_ADMIN</c> to attach).</summary>");
        text.AppendLine($"        public static {className} Load(Options? options = null)");
        text.AppendLine("        {");
        text.AppendLine("            options ??= new Options();");
        text.AppendLine("            var constants = new global::System.Collections.Generic.Dictionary<string, long>();");
        text.AppendLine("            if (options.Advanced?.Constants is { } given)");
        text.AppendLine("                foreach (var pair in given) constants[pair.Key] = pair.Value;");
        text.Append(constants);
        text.AppendLine("            var advanced = (options.Advanced ?? new global::Nbpf.Core.ObjectFile.BpfLoadOptions()).WithConstants(constants);");
        text.AppendLine($"            return new {className}(global::Nbpf.Core.ObjectFile.BpfObject.Load(ReadObject(), advanced));");
        text.AppendLine("        }");
        text.AppendLine();
        // What code that works with any generated class uses (Nbpf.Extensions.Hosting): implemented explicitly, so that it takes no name from the object's members.
        text.AppendLine($"        static string {contract}.ObjectName => \"{description.Name}\";");
        text.AppendLine();
        text.AppendLine($"        static global::System.Collections.Generic.IReadOnlyList<global::Nbpf.Core.ObjectFile.BpfConstant> {contract}.Constants {{ get; }} =");
        text.AppendLine($"            new global::Nbpf.Core.ObjectFile.BpfConstant[] {{ {string.Join(", ", settable)} }};");
        text.AppendLine();
        text.AppendLine($"        static {className} {contract}.Load(global::Nbpf.Core.ObjectFile.BpfLoadOptions options) => Load(new Options {{ Advanced = options }});");
        text.AppendLine();
        text.AppendLine("        /// <summary>Closes the programs and maps, which the kernel then frees once nothing else holds them (an attachment keeps its program).</summary>");
        if (disposables.Count == 0)
            text.AppendLine("        public void Dispose() => Loaded.Dispose();");
        else
        {
            text.AppendLine("        public void Dispose()");
            text.AppendLine("        {");
            foreach (var name in disposables)
                text.AppendLine($"            {name}.Dispose();");
            text.AppendLine("            Loaded.Dispose();");
            text.AppendLine("        }");
        }
        text.AppendLine();
        text.AppendLine("        private static byte[] ReadObject()");
        text.AppendLine("        {");
        text.AppendLine($"            using var stream = typeof({className}).Assembly.GetManifestResourceStream(\"{resource}\")");
        text.AppendLine($"                ?? throw new global::System.InvalidOperationException(\"The object {description.Name}.bpf.o is not embedded in this assembly (resource '{resource}'): the project must reference the project that declares the program, and have Nbpf.Core's build targets.\");");
        text.AppendLine("            var bytes = new byte[stream.Length];");
        text.AppendLine("            int read = 0;");
        text.AppendLine("            while (read < bytes.Length)");
        text.AppendLine("            {");
        text.AppendLine("                var n = stream.Read(bytes, read, bytes.Length - read);");
        text.AppendLine("                if (n <= 0) throw new global::System.IO.EndOfStreamException();");
        text.AppendLine("                read += n;");
        text.AppendLine("            }");
        text.AppendLine("            return bytes;");
        text.AppendLine("        }");
        if (skipped.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("        // Globals the object has that this class does not expose yet (only integers of 1, 2, 4 and 8 bytes are): " + string.Join(", ", skipped) + ".");
        }
        text.AppendLine("    }");
        text.AppendLine("}");
        return text.ToString();
    }

    /// <summary>The member type of a map, and the expression that makes it from the map ("MAP" stands for it).</summary>
    private static (string Type, string Create) MapMember(MapDescription map, TypeMap types)
    {
        const string Untyped = "global::Nbpf.Core.ObjectFile.BpfObjectMap";
        const string Maps = "global::Nbpf.Core.Maps.";

        // Asked for only by the maps that have a member typed by them: describing a struct writes it into the class.
        string? Key() => types.Describe(map.Key);
        string? Value() => types.Describe(map.Value);

        switch (map.Type)
        {
            case ObjectDescription.MapHash or ObjectDescription.MapArray or ObjectDescription.MapLruHash or ObjectDescription.MapLpmTrie:
            {
                return Key() is { } key && Value() is { } value
                    ? ($"{Maps}BpfMap<{key}, {value}>", $"MAP.AsTyped<{key}, {value}>()")
                    : (Untyped, "MAP");
            }
            case ObjectDescription.MapPerCpuHash or ObjectDescription.MapPerCpuArray or ObjectDescription.MapLruPerCpuHash:
            {
                return Key() is { } key && Value() is { } value
                    ? ($"{Maps}BpfPerCpuMap<{key}, {value}>", $"MAP.AsPerCpu<{key}, {value}>()")
                    : (Untyped, "MAP");
            }
            case ObjectDescription.MapQueue or ObjectDescription.MapStack:
            {
                return Value() is { } value ? ($"{Maps}BpfSequenceMap<{value}>", $"MAP.AsSequence<{value}>()") : (Untyped, "MAP");
            }
            case ObjectDescription.MapRingBuf when types.Describe(map.Event) is { } carried:
                // A ring buffer of one kind of event, as its program declared it: the host's consumer of that type.
                return ($"global::Nbpf.Core.BpfRingBuf<{carried}>", $"MAP.AsRingBuf<{carried}>()");
            case ObjectDescription.MapUserRingBuf:
                return ("global::Nbpf.Core.BpfUserRingBuf", "MAP.AsUserRingBuf()");
            case ObjectDescription.MapStackTrace:
                return ($"{Maps}BpfStackTraceMap", "MAP.AsStackTrace()");
            case ObjectDescription.MapCgroupArray:
                return ($"{Maps}BpfCgroupArray", "MAP.AsCgroupArray()");
            case ObjectDescription.MapDevMap or ObjectDescription.MapDevMapHash:
                return ($"{Maps}BpfDevMap", "MAP.AsDevMap()");
            case ObjectDescription.MapCpuMap:
                return ($"{Maps}BpfCpuMap", "MAP.AsCpuMap()");
            case ObjectDescription.MapXskMap:
                return ($"{Maps}BpfXskMap", "MAP.AsXskMap()");
            case ObjectDescription.MapSockMap or ObjectDescription.MapReusePortSockArray:
                return ($"{Maps}BpfSockMap<uint>", "MAP.AsSockMap<uint>()");
            case ObjectDescription.MapSockHash:
            {
                return Key() is { } key ? ($"{Maps}BpfSockMap<{key}>", $"MAP.AsSockMap<{key}>()") : (Untyped, "MAP");
            }
            case ObjectDescription.MapSkStorage or ObjectDescription.MapInodeStorage or ObjectDescription.MapTaskStorage or ObjectDescription.MapCgrpStorage:
            {
                return Value() is { } value ? ($"{Maps}BpfStorageMap<{value}>", $"MAP.AsStorage<{value}>()") : (Untyped, "MAP");
            }
            case ObjectDescription.MapArrayOfMaps:
                return ($"{Maps}BpfMapOfMaps<uint>", "MAP.AsMapOfMaps<uint>()"); // an array's key is its index
            case ObjectDescription.MapHashOfMaps:
            {
                return Key() is { } key ? ($"{Maps}BpfMapOfMaps<{key}>", $"MAP.AsMapOfMaps<{key}>()") : (Untyped, "MAP");
            }
            case ObjectDescription.MapBloomFilter:
            {
                return Value() is { } value ? ($"{Maps}BpfBloomFilter<{value}>", $"MAP.AsBloomFilter<{value}>()") : (Untyped, "MAP");
            }
            case ObjectDescription.MapArena:
                return ($"{Maps}BpfArena", "MAP.AsArena()");
            default:
                // A ring buffer that does not say what it carries, a perf event array (which holds counters or carries events), a program array and the rest
                // have no one typed view: the map itself.
                return (Untyped, "MAP");
        }
    }

    private static string Describe(MapDescription map) => map.Type switch
    {
        ObjectDescription.MapRingBuf when map.Event is not null => $" (a ring buffer of {map.MaxEntries} bytes, of the one kind of event it carries)",
        ObjectDescription.MapRingBuf => $" (a ring buffer of {map.MaxEntries} bytes: read it with <c>AsRingBuf&lt;TEvent&gt;()</c>)",
        ObjectDescription.MapUserRingBuf => $" (a user ring buffer of {map.MaxEntries} bytes, which the programs drain)",
        ObjectDescription.MapPerfEventArray => " (a perf event array: consume its events with <c>AsPerfBuffer&lt;TEvent&gt;()</c>, or give it counters with <c>AsPerfEventArray()</c>)",
        ObjectDescription.MapSkStorage => " (a value for each socket that has one)",
        ObjectDescription.MapInodeStorage => " (a value for each inode that has one)",
        ObjectDescription.MapTaskStorage => " (a value for each task that has one)",
        ObjectDescription.MapCgrpStorage or ObjectDescription.MapCgroupStorage or ObjectDescription.MapPerCpuCgroupStorage => " (a value for each cgroup that has one)",
        ObjectDescription.MapArena => $" (an arena of {map.MaxEntries} pages)",
        _ => $" ({map.MaxEntries} entries)",
    };

    private static string? Scalar(IBtfType type) => TypeMap.Peel(type) switch
    {
        IBtfInt integer => TypeMap.Integer(integer.SizeBytes, integer.IsSigned, integer.IsBool),
        IBtfEnum enumeration => TypeMap.Integer(enumeration.SizeBytes, enumeration.IsSigned, false),
        _ => null,
    };

    /// <summary>The value's bytes, little-endian, as a C# literal of the type.</summary>
    private static string Literal(string type, byte[] bytes)
    {
        ulong raw = 0;
        for (var i = bytes.Length - 1; i >= 0; i--)
            raw = (raw << 8) | bytes[i];

        string Signed(long value) => value.ToString(CultureInfo.InvariantCulture);
        return type switch
        {
            "bool" => raw != 0 ? "true" : "false",
            "byte" or "ushort" or "uint" => raw.ToString(CultureInfo.InvariantCulture),
            "ulong" => raw.ToString(CultureInfo.InvariantCulture) + "UL",
            "sbyte" => $"(sbyte){Signed((sbyte)raw)}",
            "short" => $"(short){Signed((short)raw)}",
            "int" => Signed((int)raw),
            _ => Signed((long)raw) + "L",
        };
    }

    private static string TypeCodeOf(string type) => type switch
    {
        "bool" => "Boolean",
        "byte" => "Byte",
        "sbyte" => "SByte",
        "short" => "Int16",
        "ushort" => "UInt16",
        "int" => "Int32",
        "uint" => "UInt32",
        "long" => "Int64",
        _ => "UInt64",
    };

    private static string Local(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1) + "Value";
}
