// Generates src/Nbpf.Kernel.Types/Vmlinux.g.cs: C# accessors for the fields of kernel structures (docs/compiler/kernel-pointers.md / P3).
// Run with the .NET 10 SDK:
//
//   dotnet run eng/gen-vmlinux.cs                       rewrites the checked-in file for the structures in eng/vmlinux/roots.txt
//   dotnet run eng/gen-vmlinux.cs -- --check            fails if the checked-in file is out of date
//   dotnet run eng/gen-vmlinux.cs -- --all --out <f>    every structure, to measure what that costs (never checked in)
//
// The input is the kernel's own BTF and that of its modules, pinned files in the repository (eng/vmlinux/*.btf.gz), never the running kernel's:
// a build that read /sys/kernel/btf/vmlinux would produce different code on every machine.
//
// For each structure in the roots, a marker type (`Vmlinux.TaskStruct`) and one extension property per field a program
// can read (`task.Pid`), PascalCase, carrying the kernel's own names, the byte offset in the pinned kernel (only a default:
// the loader's CO-RE relocation replaces it) and, for a pointer or an embedded structure, the structure it names. What a
// program touches is all that reaches its object, whatever is generated here. Structures that roots point to or embed get a
// marker type and no accessors, unless they are roots too.
//
// A pointer to void or to an integer (`char *`) is a `KPtr<Vmlinux.Void>`: an address to compare with null or pass on, which
// cannot be followed. An enum is its integer type, and the attribute names the enum so the object can describe the member as one.
//
// An array of integers is a method that takes the index (`task.Comm(0)`).
//
// Not generated as accessors, and counted in the report: floats, arrays of arrays, bit-fields of enum type, zero-length arrays and named members of
// an unnamed struct type. Anonymous structures and unions are flattened into their parent, at the right offset.
//
// And for every structure (not only the roots) a value type in Nbpf.Kernel.Structs: the layout a packet header is read with, or bytes the host holds
// (the ValueEmitter below; docs/compiler/packet-access.md).
#:project ../src/Nbpf.Btf/Nbpf.Btf.csproj
#:project ../src/Nbpf.Kernel/Nbpf.Kernel.csproj
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.IO.Compression;
using System.Text;
using Nbpf.Btf;

var root = FindRoot(Directory.GetCurrentDirectory());
var pinned = Path.Combine(root, "eng", "vmlinux", "vmlinux-ubuntu-7.0.0-48-generic-amd64.btf.gz");
const string KernelRelease = "Ubuntu 26.04's Linux 7.0.0-48-generic (x86_64)"; // eng/fetch-ubuntu-btf.sh writes the file
var all = args.Contains("--all");
// Experiment options for measuring what a build costs (the result is never checked in): the first N structures only, and no XML doc comments.
var limit = args.SkipWhile(a => a != "--limit").Skip(1).Select(int.Parse).FirstOrDefault();
var noDocs = args.Contains("--no-docs");
var group = args.SkipWhile(a => a != "--group").Skip(1).FirstOrDefault(); // null: the core
var where = args.SkipWhile(a => a != "--where").Skip(1).FirstOrDefault();
var listGroups = args.Contains("--groups");
var check = args.Contains("--check");
var output = args.SkipWhile(a => a != "--out").Skip(1).FirstOrDefault() ?? Path.Combine(root, "src", "Nbpf.Kernel.Types", "Vmlinux.g.cs");

var btfPath = args.SkipWhile(a => a != "--btf").Skip(1).FirstOrDefault() ?? pinned;
byte[] bytes = btfPath.EndsWith(".gz", StringComparison.Ordinal)
    ? Decompress(File.ReadAllBytes(btfPath))
    : File.ReadAllBytes(btfPath);
var graph = BtfReader.Read(bytes);
// The pinned kernel's modules, split BTF on top of it: the structures they add are generated with the kernel's. Not for another kernel's BTF (--btf).
var modules = btfPath != pinned ? [] : Directory.GetFiles(Path.GetDirectoryName(pinned)!, "module-*.btf.gz").Order(StringComparer.Ordinal)
    .Select(path => BtfReader.ReadSplit(Decompress(File.ReadAllBytes(path)), graph)).ToList();
var allTypes = graph.Types.Concat(modules.SelectMany(m => m.OwnTypes)).ToList();

// Every named structure or union, once: the kernel BTF has duplicates only for different definitions, so the first wins.
var structs = new Dictionary<string, IBtfType>(StringComparer.Ordinal);
foreach (var type in allTypes)
{
    if (type.Kind is BtfKind.Struct or BtfKind.Union && !string.IsNullOrEmpty(type.Name) && type.Name != "")
        structs.TryAdd(type.Name!, type);
}

// The curated structures (eng/vmlinux/roots.txt): their accessors are in the core assembly, Nbpf.Kernel.Types.
var curated = File.ReadAllLines(Path.Combine(root, "eng", "vmlinux", "roots.txt"))
    .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
foreach (var name in curated)
{
    if (!structs.ContainsKey(name))
        return Fail($"roots: no struct or union '{name}' in the BTF");
}

// How a kernel name that cannot be told from another by the PascalCase rule is spelled (eng/vmlinux/names.txt, written by hand): never a number.
// Where the rule gives two names the same spelling, or none, the generator stops and says which, and the fix is a line there.
var typeOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
var memberOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
var valueOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (var line in File.ReadAllLines(Path.Combine(root, "eng", "vmlinux", "names.txt")).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')))
{
    var fields = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
    if (fields.Length < 3 || fields[0] is not ("type" or "member" or "value"))
        return Fail($"names.txt: not 'type <kernel name> <C# name>', 'value <kernel name> <C# name>' or 'member <struct>.<member> <C# name>': {line}");
    (fields[0] switch { "type" => typeOverrides, "value" => valueOverrides, _ => memberOverrides })[fields[1]] = fields[2].Split(' ')[0];
}

var problems = new List<string>();
var allNames = structs.Keys.OrderBy(n => n, StringComparer.Ordinal).ToList();
var skipped = new SortedDictionary<string, int>(StringComparer.Ordinal);
var accessors = new Dictionary<string, List<Accessor>>();
List<Accessor> Accessors(string name)
{
    if (!accessors.TryGetValue(name, out var list))
    {
        list = [];
        Collect(structs[name], 0, list, name);
        accessors[name] = list;
    }

    return list;
}

// Everything that is not curated goes in packages named for what is in them (Nbpf.Kernel.Types.Net, .Fs, .Mm, ...), by the first word of the structure's name
// through the map in eng/vmlinux/groups.txt; a family the map does not know goes to Misc. BTF says nothing of subsystems, so this
// is a guess from names, kept by hand. A package is generated at build time, so the repository holds no more than the core's source.
var groups = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
var wordToGroup = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (var line in File.ReadAllLines(Path.Combine(root, "eng", "vmlinux", "groups.txt")).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')))
{
    var colon = line.IndexOf(':');
    foreach (var word in line[(colon + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries))
        wordToGroup[word] = line[..colon].Trim();
}

var misc = new List<IGrouping<string, string>>();
foreach (var family in allNames.Where(n => Members(structs[n]).Count > 0 && !curated.Contains(n)).GroupBy(n => Family(n)).OrderBy(g => g.Key, StringComparer.Ordinal))
{
    if (wordToGroup.TryGetValue(family.Key, out var named))
    {
        if (!groups.TryGetValue(named, out var members))
            groups[named] = members = [];
        members.AddRange(family);
    }
    else
    {
        misc.Add(family);
    }
}

// The rest, which the map does not know: one package, Misc. Not split by alphabet, or by anything else that would mean nothing to the person
// choosing a reference; a word that deserves a package of its own gets a line in groups.txt.
if (misc.Count > 0)
    groups["Misc"] = misc.SelectMany(family => family).ToList();

if (listGroups)
{
    foreach (var name in groups.Keys)
        Console.WriteLine(name);
    // The one package that is not of structures: the context types of the tracepoints, which eng/gen-tracepoints.cs generates (Group.csproj chooses the generator).
    Console.WriteLine("Tracepoints");
    return 0;
}

if (args.Contains("--families"))
{
    foreach (var family in allNames.Where(n => Members(structs[n]).Count > 0 && !curated.Contains(n)).GroupBy(n => Family(n)).Select(g => (g.Key, Count: g.Sum(n => Accessors(n).Count), Structs: g.Count())).OrderByDescending(f => f.Count))
        Console.WriteLine($"{family.Count,6} {family.Structs,5}  {family.Key}");
    foreach (var (name, members) in groups)
        Console.Error.WriteLine($"{name,-12} {members.Count,5} structures {members.Sum(n => Accessors(n).Count),6} accessors");
    return 0;
}

if (where is not null)
{
    var found = groups.FirstOrDefault(g => g.Value.Contains(where)).Key;
    Console.WriteLine(curated.Contains(where) ? $"{where}: Nbpf.Kernel.Types (the core)" : found is not null ? $"{where}: Nbpf.Kernel.Types.{found}" : $"{where}: no accessors (no such structure, or it has no members)");
    return 0;
}

if (group is not null && !groups.ContainsKey(group))
    return Fail($"no group '{group}': the groups are {string.Join(", ", groups.Keys)}");

// What this run writes: the markers of every structure (core and the single-file experiment), and the accessor classes of its structures.
var emitMarkers = group is null;
var rootNames = all ? allNames.Where(n => Members(structs[n]).Count > 0).ToList() : group is not null ? groups[group] : curated;
if (limit > 0)
    rootNames = rootNames.Take(limit).ToList();
foreach (var name in rootNames)
    Accessors(name);
var markers = new SortedSet<string>(emitMarkers ? allNames : [], StringComparer.Ordinal);
var usesVoid = emitMarkers;

// ---- names: for every structure, the same in every run, so a package agrees with the core about what Vmlinux.TaskStruct is
var typeNames = new Dictionary<string, string>(StringComparer.Ordinal);
var typeOwner = new Dictionary<string, string>(StringComparer.Ordinal) { ["CurrentTask"] = "(a member of Vmlinux)", ["Void"] = "(a member of Vmlinux)" };
foreach (var name in allNames)
{
    var spelled = typeOverrides.TryGetValue(name, out var chosen) ? chosen : Pascal(name);
    if (spelled is null)
    {
        problems.Add($"type '{name}': the PascalCase rule gives no name (it is empty or starts with a digit); add 'type {name} <name>' to eng/vmlinux/names.txt");
        continue;
    }

    if (typeOwner.TryGetValue(spelled, out var other))
        problems.Add($"types '{name}' and '{other}' are both {spelled}; add 'type {name} <name>' (or the other) to eng/vmlinux/names.txt, naming what tells them apart");
    else
        typeOwner[spelled] = name;
    typeNames[name] = spelled;
}

// Structures with no name of their own but the typedef that names them (atomic_t, ...): the value types need them.
var typedefStructs = new Dictionary<string, IBtfType>(StringComparer.Ordinal);
foreach (var typedef in allTypes.OfType<IBtfTypedef>())
{
    if (typedef.Target is { Kind: BtfKind.Struct or BtfKind.Union } target && string.IsNullOrEmpty(target.Name) && !structs.ContainsKey(typedef.Name!))
        typedefStructs.TryAdd(typedef.Name!, target);
}

// The value types are in the namespace Nbpf.Kernel.Structs, which a program opens next to Nbpf.Kernel, so none of them may be spelled as a type of Nbpf.Kernel is.
// A warning on the compiler's output would be read as a package name by the scripts that take --groups from it, so this one is off: nothing here is trimmed.
#pragma warning disable IL2026
var surface = typeof(Nbpf.Kernel.Packet).Assembly.GetExportedTypes().Where(t => !t.IsNested && t.Namespace == "Nbpf.Kernel")
    .Select(t => t.Name.Split('`')[0]).ToHashSet(StringComparer.Ordinal);
#pragma warning restore IL2026
var valueNames = new Dictionary<string, string>(StringComparer.Ordinal);
var valueOwner = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (var name in allNames.Concat(typedefStructs.Keys.Order(StringComparer.Ordinal)))
{
    var spelled = valueOverrides.TryGetValue(name, out var chosen) ? chosen : typeNames.TryGetValue(name, out var marker) ? marker : typeOverrides.GetValueOrDefault(name) ?? Pascal(name);
    if (spelled is null)
        problems.Add($"value type '{name}': the PascalCase rule gives no name; add 'value {name} <name>' to eng/vmlinux/names.txt");
    else if (surface.Contains(spelled))
        problems.Add($"value type '{name}' would be {spelled}, which Nbpf.Kernel already has; add 'value {name} <name>' to eng/vmlinux/names.txt");
    else if (!valueOwner.TryAdd(spelled, name))
        problems.Add($"value types '{name}' and '{valueOwner[spelled]}' are both {spelled}; add 'value {name} <name>' to eng/vmlinux/names.txt");
    else
        valueNames[name] = spelled;
}

// The members of every structure, when asked (the build of a package only checks its own).
string? MemberName(string structName, Accessor accessor, Dictionary<string, string> taken)
{
    var key = $"{structName}.{accessor.Member}";
    var spelled = memberOverrides.TryGetValue(key, out var chosen) ? chosen : Pascal(accessor.Member);
    if (spelled is null)
    {
        problems.Add($"member '{key}': the PascalCase rule gives no name (it is empty or starts with a digit); add 'member {key} <name>' to eng/vmlinux/names.txt");
        return null;
    }

    if (taken.TryGetValue(spelled, out var other))
    {
        problems.Add($"members '{key}' and '{structName}.{other}' are both {spelled}; add 'member {key} <name>' (or the other) to eng/vmlinux/names.txt, naming what tells them apart");
        return spelled;
    }

    taken[spelled] = accessor.Member;
    return spelled;
}

Dictionary<string, string> Reserved() => new(StringComparer.Ordinal)
{
    // Members of KPtr<T> that an extension member would be hidden by.
    ["IsNull"] = "(KPtr.IsNull)", ["Equals"] = "(object.Equals)", ["GetHashCode"] = "(object.GetHashCode)", ["ToString"] = "(object.ToString)", ["GetType"] = "(object.GetType)",
};

if (args.Contains("--names"))
{
    foreach (var name in allNames.Where(n => Members(structs[n]).Count > 0))
    {
        var taken = Reserved();
        foreach (var accessor in Accessors(name))
            MemberName(name, accessor, taken);
    }

    // And the members of every value type, whose names have the same rule.
    var every = new ValueEmitter(structs, typedefStructs, typeNames, valueNames, memberOverrides, valueOverrides, problems, noDocs: true);
    every.Emit(every.Place(curated, groups).Keys.Order(StringComparer.Ordinal).ToList(), arrays: null);

    foreach (var problem in problems)
        Console.Error.WriteLine(problem);
    Console.Error.WriteLine(problems.Count == 0 ? $"names: {allNames.Count} structures, no problems" : $"names: {problems.Count} problems");
    return problems.Count == 0 ? 0 : 1;
}

// ---- write
var text = new StringBuilder();
text.AppendLine("// <auto-generated>");
text.AppendLine("//   Generated by eng/gen-vmlinux.cs from the BTF of " + KernelRelease + " (eng/vmlinux/). Do not edit.");
text.AppendLine("//   The names and layouts are the Linux kernel's, which is GPL-2.0, as is this repository (LICENSE, REUSE.toml).");
text.AppendLine("// </auto-generated>");
text.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
text.AppendLine(group is not null
    ? $"// The kernel types of the {group} package (Nbpf.Kernel.Types.{group}): the accessors of some structures, whose marker types are in Nbpf.Kernel.Types."
    : "// This assembly (Nbpf.Kernel.Types) is separate from Nbpf.Kernel so that nothing derived from kernel internals is in it: see NOTICE.md.");
text.AppendLine("#nullable enable");
// Block-scoped, because the value types that follow are in a namespace of their own.
text.AppendLine("namespace Nbpf.Kernel");
text.AppendLine("{");
text.AppendLine();
if (emitMarkers)
{
    text.AppendLine("public static partial class Vmlinux");
    text.AppendLine("{");
}

var emitted = 0;
if (usesVoid)
{
    text.AppendLine("    /// <summary>What a pointer to <c>void</c> or to a plain integer points to: an address that can be compared with null and passed on, and not followed.</summary>");
    text.AppendLine("    public struct Void;");
    text.AppendLine();
}

var classes = new StringBuilder();
foreach (var name in markers)
{
    var kind = structs[name].Kind == BtfKind.Union ? "union" : "struct";
    text.AppendLine($"    /// <summary><c>{kind} {name}</c>.</summary>");
    text.AppendLine($"    [KernelType(\"{name}\")]");
    text.AppendLine($"    public struct {typeNames[name]};");
    text.AppendLine();
}

foreach (var name in rootNames)
{
    var type = typeNames[name];
    if (!accessors.TryGetValue(name, out var list) || list.Count == 0)
        continue;

    // Each structure's accessors are a static class of their own, not members of Vmlinux: the implementation of an extension member is a static method of
    // the class that holds the block, so in one class there would be thousands of overloads of get_Pid, get_Next and the like, and the compiler's
    // duplicate-member checks grow with the square of them. Measured: 21,594 accessors took 44 s in one class (see docs/design-time/kernel-type-generation.md).
    classes.AppendLine($"public static class {type}Accessors");
    classes.AppendLine("{");
    classes.AppendLine($"    extension(KPtr<global::Nbpf.Kernel.Vmlinux.{type}> value)");
    classes.AppendLine("    {");
    var taken = Reserved();
    foreach (var accessor in list)
    {
        var property = MemberName(name, accessor, taken);
        if (property is null)
            continue;

        // What the accessor returns, how it is marked and how it reads in the docs.
        var element = accessor.Kind == AccessorKind.Array ? accessor.ElementKind : accessor.Kind;
        var target = !accessor.NamesStructure && accessor.Other is not ("void" or "int") ? "" : accessor.Other is "void" or "int" ? "Void" : typeNames[accessor.Other!];
        var returns = element is AccessorKind.Scalar or AccessorKind.Bits ? accessor.CsType : $"KPtr<global::Nbpf.Kernel.Vmlinux.{target}>";
        var enumName = accessor.Kind == AccessorKind.Scalar || (accessor.Kind == AccessorKind.Array && accessor.ElementIsEnum) ? accessor.Other : null;
        var attribute = accessor.Kind switch
        {
            AccessorKind.Scalar when enumName is { } e => $"[KernelField(\"{name}\", \"{accessor.Member}\", {accessor.Offset}, Enum = \"{e}\")]",
            AccessorKind.Scalar => $"[KernelField(\"{name}\", \"{accessor.Member}\", {accessor.Offset})]",
            AccessorKind.Pointer => $"[KernelField(\"{name}\", \"{accessor.Member}\", {accessor.Offset}, Pointee = \"{accessor.Other}\")]",
            AccessorKind.Bits => $"[KernelFieldBits(\"{name}\", \"{accessor.Member}\", {accessor.Offset}, {accessor.Length})]",
            AccessorKind.Array => $"[KernelFieldArray(\"{name}\", \"{accessor.Member}\", {accessor.Offset}, {accessor.Length}" + accessor.ElementKind switch
            {
                AccessorKind.Address => $", ElementStruct = \"{accessor.Other}\", ElementSize = {accessor.ElementSize})]",
                AccessorKind.Pointer => $", ElementPointee = \"{accessor.Other}\")]",
                _ when accessor.ElementIsEnum => $", ElementEnum = \"{accessor.Other}\")]",
                _ => ")]",
            },
            _ => $"[KernelFieldAddress(\"{name}\", \"{accessor.Member}\", {accessor.Offset}, \"{accessor.Other}\")]",
        };
        var what = accessor.Kind switch
        {
            AccessorKind.Scalar when enumName is { } e => $"an <c>enum {e}</c> ({accessor.Size} bytes)",
            AccessorKind.Scalar => $"a {accessor.Size}-byte {(accessor.Signed ? "signed " : "")}integer",
            AccessorKind.Bits => $"a {accessor.Length}-bit bit-field of a {accessor.Size}-byte {(accessor.Signed ? "signed " : "")}integer",
            AccessorKind.Array => $"an array of {accessor.Length} " + accessor.ElementKind switch
            {
                AccessorKind.Address => $"<c>{accessor.Other}</c> structures: an element is read as its address",
                AccessorKind.Pointer when accessor.Other is "void" or "int" => "pointers to void or to an integer",
                AccessorKind.Pointer => $"pointers to <c>{accessor.Other}</c>",
                _ when accessor.ElementIsEnum => $"<c>enum {accessor.Other}</c> values",
                _ => $"{accessor.Size}-byte {(accessor.Signed ? "signed " : "")}integers",
            } + ", indexed",
            AccessorKind.Pointer when accessor.Other is "void" or "int" => "a pointer to void or to an integer",
            AccessorKind.Pointer => $"a pointer to <c>{accessor.Other}</c>",
            _ => $"an embedded <c>{accessor.Other}</c>: the address of the member",
        };
        if (!noDocs)
            classes.AppendLine($"        /// <summary><c>{name}.{accessor.Member}</c>, {what}, {(accessor.Kind == AccessorKind.Bits ? $"at bit {accessor.Offset}" : $"at byte {accessor.Offset}")} of the pinned kernel.</summary>");
        classes.AppendLine($"        {attribute}");
        classes.AppendLine(accessor.Kind == AccessorKind.Array
            ? $"        public {returns} {property}(int index) => throw KernelOnly.Exception();"
            : $"        public {returns} {property} => throw KernelOnly.Exception();");
        emitted++;
    }

    classes.AppendLine("    }");
    classes.AppendLine("}");
    classes.AppendLine();
}

if (emitMarkers)
    text.AppendLine("}");
text.AppendLine();
text.Append(classes);

// ---- the value types: the layout of every structure, as a C# struct a program copies from a packet or reads in place
var values = new ValueEmitter(structs, typedefStructs, typeNames, valueNames, memberOverrides, valueOverrides, problems, noDocs);
// The structures a program hands a helper are laid out by eng/gen-helpers.cs from the UAPI header, with its comments, in the core (HelperStructs.g.cs): they
// are placed there, so that what embeds one names it, and are not written here a second time.
var fromHeader = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(root, "src", "Nbpf.Kernel.Types", "HelperStructs.g.cs")), @"^/// <summary><c>struct (\w+)</c>", System.Text.RegularExpressions.RegexOptions.Multiline)
    .Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
var placement = values.Place(curated.Concat(fromHeader).ToList(), groups);
var here = group ?? ""; // "" is the core
var valueTypes = placement.Where(p => p.Value == here && !fromHeader.Contains(p.Key)).Select(p => p.Key).Order(StringComparer.Ordinal).ToList();
if (limit > 0)
    valueTypes = valueTypes.Take(limit).ToList();
var structsText = values.Emit(valueTypes, arrays: group is null ? placement.Keys : null);
text.AppendLine("}");
text.AppendLine();
text.Append(structsText);
if (problems.Count > 0)
{
    foreach (var problem in problems)
        Console.Error.WriteLine(problem);
    return Fail($"{problems.Count} names the generator will not guess; see eng/vmlinux/names.txt");
}

var generated = text.ToString().ReplaceLineEndings("\n");

Console.Error.WriteLine($"{rootNames.Count} structures with accessors, {markers.Count} marker types, {emitted} accessors, {valueTypes.Count} value types, {generated.Length / 1024} KiB of source");
foreach (var (reason, count) in skipped)
    Console.Error.WriteLine($"  not generated: {count,6}  {reason}");

if (check)
{
    var current = File.Exists(output) ? File.ReadAllText(output).ReplaceLineEndings("\n") : "";
    return current == generated ? 0 : Fail($"{output} is out of date: run dotnet run eng/gen-vmlinux.cs");
}

Directory.CreateDirectory(Path.GetDirectoryName(output)!);
File.WriteAllText(output, generated);
return 0;

// ------------------------------------------------------------------------------------------------------------------

void Collect(IBtfType owner, long baseBits, List<Accessor> into, string ownerName)
{
    foreach (var member in Members(owner))
    {
        var bits = baseBits + member.BitOffset;
        var type = Strip(member.Type);
        var name = member.Name;

        if (member.BitfieldSize != 0)
        {
            if (string.IsNullOrEmpty(name)) { Skip("unnamed members"); continue; }
            if (type is IBtfInt { SizeBytes: 1 or 2 or 4 or 8 } baseType)
                into.Add(new Accessor(name, (int)bits, AccessorKind.Bits, baseType.SizeBytes, baseType.IsSigned, CsType(baseType), null, member.BitfieldSize));
            else
                Skip("bit-fields of enum type");
            continue;
        }

        // An anonymous structure or union with no member name (C11): its members belong to the parent, at their offset in the parent.
        if (type is { Kind: BtfKind.Struct or BtfKind.Union } && string.IsNullOrEmpty(type.Name) && string.IsNullOrEmpty(name))
        {
            Collect(type, bits, into, ownerName);
            continue;
        }

        // A named member whose type has no name (`struct { ... } nanosleep;`): the member is real, its type cannot be named, and a CO-RE
        // relocation could not find a flattened field in the kernel's struct, so there is nothing sound to generate.
        if (type is { Kind: BtfKind.Struct or BtfKind.Union } && string.IsNullOrEmpty(type.Name)) { Skip("named members of an unnamed struct or union type"); continue; }

        if (string.IsNullOrEmpty(name)) { Skip("unnamed members"); continue; }
        if (bits % 8 != 0) { Skip("members not on a byte boundary"); continue; }
        var offset = (int)(bits / 8);

        switch (type)
        {
            case IBtfInt integer when integer.SizeBytes is 1 or 2 or 4 or 8:
                into.Add(new Accessor(name, offset, AccessorKind.Scalar, integer.SizeBytes, integer.IsSigned, CsType(integer), null));
                break;
            case IBtfPtr pointer:
                var target = Strip(pointer.Pointee);
                if (target is null || target is IBtfInt)
                {
                    into.Add(new Accessor(name, offset, AccessorKind.Pointer, 8, false, "", target is null ? "void" : "int"));
                }
                else if (target is { Kind: BtfKind.Struct or BtfKind.Union or BtfKind.Fwd } && !string.IsNullOrEmpty(target.Name))
                {
                    if (structs.ContainsKey(target.Name!))
                        into.Add(new Accessor(name, offset, AccessorKind.Pointer, 8, false, "", target.Name));
                    else
                        Skip("pointers to a structure that has no definition (opaque)");
                }
                else
                {
                    // To a pointer, a function, an array, a float: an address that cannot be followed, which is what void * is here. A CO-RE
                    // matcher takes any pointer for any pointer.
                    into.Add(new Accessor(name, offset, AccessorKind.Pointer, 8, false, "", "void"));
                }

                break;
            case { Kind: BtfKind.Struct or BtfKind.Union } embedded when !string.IsNullOrEmpty(embedded.Name):
                into.Add(new Accessor(name, offset, AccessorKind.Address, 0, false, "", embedded.Name));
                break;
            case IBtfEnum { SizeBytes: 1 or 2 or 4 } enumeration:
                into.Add(new Accessor(name, offset, AccessorKind.Scalar, enumeration.SizeBytes, enumeration.IsSigned, EnumCs(enumeration.SizeBytes, enumeration.IsSigned), enumeration.Name ?? ""));
                break;
            case IBtfEnum64 enumeration64:
                into.Add(new Accessor(name, offset, AccessorKind.Scalar, 8, enumeration64.IsSigned, enumeration64.IsSigned ? "long" : "ulong", enumeration64.Name ?? ""));
                break;
            case IBtfArray array when array.Length > 0:
                var elementType = Strip(array.ElementType);
                switch (elementType)
                {
                    case IBtfInt { SizeBytes: 1 or 2 or 4 or 8 } element:
                        into.Add(new Accessor(name, offset, AccessorKind.Array, element.SizeBytes, element.IsSigned, CsType(element), null, (int)array.Length));
                        break;
                    case IBtfEnum { SizeBytes: 1 or 2 or 4 } enumElement:
                        into.Add(new Accessor(name, offset, AccessorKind.Array, enumElement.SizeBytes, enumElement.IsSigned, EnumCs(enumElement.SizeBytes, enumElement.IsSigned), enumElement.Name ?? "", (int)array.Length, ElementIsEnum: true));
                        break;
                    case IBtfEnum64 enumElement64:
                        into.Add(new Accessor(name, offset, AccessorKind.Array, 8, enumElement64.IsSigned, enumElement64.IsSigned ? "long" : "ulong", enumElement64.Name ?? "", (int)array.Length, ElementIsEnum: true));
                        break;
                    case IBtfPtr elementPointer:
                        var pointed = Strip(elementPointer.Pointee);
                        var pointee = pointed is { Kind: BtfKind.Struct or BtfKind.Union or BtfKind.Fwd } && !string.IsNullOrEmpty(pointed.Name) && structs.ContainsKey(pointed.Name!) ? pointed.Name! : pointed is IBtfInt ? "int" : "void";
                        into.Add(new Accessor(name, offset, AccessorKind.Array, 8, false, "", pointee, (int)array.Length, AccessorKind.Pointer));
                        break;
                    case { Kind: BtfKind.Struct or BtfKind.Union } elementStruct when !string.IsNullOrEmpty(elementStruct.Name):
                        into.Add(new Accessor(name, offset, AccessorKind.Array, 0, false, "", elementStruct.Name, (int)array.Length, AccessorKind.Address, ElementSizeOf(elementStruct)));
                        break;
                    default:
                        Skip("arrays of arrays, floats and unnamed structures");
                        break;
                }

                break;
            case { Kind: BtfKind.Array }:
                Skip("zero-length arrays");
                break;
            default:
                Skip("other types (floats, odd integer sizes, function types)");
                break;
        }
    }

    void Skip(string reason) => skipped[reason] = skipped.GetValueOrDefault(reason) + 1;
}

static IBtfType? Strip(IBtfType? type)
{
    while (type is not null)
    {
        type = type switch
        {
            IBtfTypedef typedef => typedef.Target,
            IBtfQualifier qualifier => qualifier.Target,
            IBtfTypeTag tag => tag.Target,
            _ => type,
        };
        if (type is not (IBtfTypedef or IBtfQualifier or IBtfTypeTag))
            break;
    }

    return type;
}

static IReadOnlyList<BtfMember> Members(IBtfType type) => type switch
{
    IBtfStruct s => s.Members,
    IBtfUnion u => u.Members,
    _ => [],
};

// The word a structure's name begins with (its "family"): leading underscores do not count, and a name of nothing else is its own family.
static string Family(string name)
{
    var trimmed = name.TrimStart('_');
    return trimmed.Length == 0 ? "_" : trimmed.Split('_')[0];
}

static string EnumCs(int size, bool signed) => (size, signed) switch { (1, true) => "sbyte", (1, false) => "byte", (2, true) => "short", (2, false) => "ushort", (4, true) => "int", _ => "uint" };

static int ElementSizeOf(IBtfType type) => type switch { IBtfStruct s => s.SizeBytes, IBtfUnion u => u.SizeBytes, _ => 0 };

static string CsType(IBtfInt integer) => integer.IsBool ? "bool" : (integer.SizeBytes, integer.IsSigned) switch
{
    (1, true) => "sbyte",
    (1, false) => "byte",
    (2, true) => "short",
    (2, false) => "ushort",
    (4, true) => "int",
    (4, false) => "uint",
    (_, true) => "long",
    _ => "ulong",
};

// PascalCase from the kernel's snake_case: split on underscores, capitalise each part, leave the rest of it alone.
static string? Pascal(string name)
{
    var builder = new StringBuilder();
    foreach (var part in name.Split('_', StringSplitOptions.RemoveEmptyEntries))
    {
        builder.Append(char.ToUpperInvariant(part[0]));
        builder.Append(part.AsSpan(1));
    }

    // Nothing left, or a digit first: not a C# name, and no letter to put in front is the kernel's.
    return builder.Length == 0 || char.IsDigit(builder[0]) ? null : builder.ToString();
}

static byte[] Decompress(byte[] gz)
{
    using var input = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress);
    using var output = new MemoryStream();
    input.CopyTo(output);
    return output.ToArray();
}

static string FindRoot(string start)
{
    var directory = new DirectoryInfo(start);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
        directory = directory.Parent;
    return directory?.FullName ?? throw new InvalidOperationException("run from inside the repository");
}

static int Fail(string message)
{
    Console.Error.WriteLine("error: " + message);
    return 1;
}

enum AccessorKind { Scalar, Pointer, Address, Array, Bits }

record Accessor(
    string Member, int Offset, AccessorKind Kind, int Size, bool Signed, string CsType, string? Other, int Length = 0,
    AccessorKind ElementKind = AccessorKind.Scalar, int ElementSize = 0, bool ElementIsEnum = false)
{
    /// <summary>True when <see cref="Other"/> names a structure, not an enum, <c>void</c> or <c>int</c>.</summary>
    public bool NamesStructure => Other is not (null or "void" or "int") && ((Kind is AccessorKind.Pointer or AccessorKind.Address) || (Kind == AccessorKind.Array && ElementKind is AccessorKind.Pointer or AccessorKind.Address));
}

/// <summary>
/// The value types (<c>Nbpf.Kernel.Structs.Iphdr</c>): every structure's layout as an explicit C# struct with the BTF's offsets and sizes, that a program
/// copies out of a packet (<c>TryRead</c>) or reads and writes in place (<c>RefAt</c>, a pointer into the packet), and that the host can use on bytes of its own.
/// Anonymous structures and unions are flattened into their parent (a union's members overlap, as in C), one with a member name and no type name is a nested
/// type, an array is an <c>Array{n}</c> of its elements, a bit-field a property over the bytes that hold it, and a <c>__be16</c>, <c>__be32</c> or
/// <c>__be64</c> (which BTF keeps as typedefs) is stored as it is on the wire and read and written in host order.
/// </summary>
sealed class ValueEmitter(
    Dictionary<string, IBtfType> structs, Dictionary<string, IBtfType> typedefStructs, Dictionary<string, string> typeNames, Dictionary<string, string> valueNames,
    Dictionary<string, string> memberOverrides, Dictionary<string, string> valueOverrides, List<string> problems, bool noDocs)
{
    private const string Namespace = "global::Nbpf.Kernel.Structs.";

    private readonly StringBuilder _text = new();

    private IBtfType Definition(string name) => structs.TryGetValue(name, out var type) ? type : typedefStructs[name];

    /// <summary>
    /// Which assembly each value type is in: "" is the core (Nbpf.Kernel.Types), else a group. A structure is in its group, as its accessors are, unless
    /// something in another assembly embeds it by value: then it is in the core, which every group references, so no group needs another.
    /// </summary>
    internal Dictionary<string, string> Place(IReadOnlyList<string> curated, SortedDictionary<string, List<string>> groups)
    {
        var placement = structs.Keys.Concat(typedefStructs.Keys).ToDictionary(n => n, _ => "", StringComparer.Ordinal);
        foreach (var (group, members) in groups)
            foreach (var name in members)
                placement[name] = group;
        foreach (var name in curated)
            placement[name] = "";

        var embeds = placement.Keys.ToDictionary(n => n, n => Embedded(Definition(n)).Distinct().ToList(), StringComparer.Ordinal);
        bool changed;
        do
        {
            changed = false;
            foreach (var (name, inner) in embeds)
                foreach (var target in inner)
                    if (placement[target] != "" && placement[target] != placement[name])
                    {
                        placement[target] = "";
                        changed = true;
                    }
        }
        while (changed);

        return placement;
    }

    /// <summary>The structures a structure holds by value, at any depth of unnamed members and arrays.</summary>
    private IEnumerable<string> Embedded(IBtfType type)
    {
        foreach (var member in Members(type))
        {
            var (inner, typedef) = Strip(member.Type);
            while (inner is IBtfArray array)
                (inner, typedef) = Strip(array.ElementType);
            if (inner is not { Kind: BtfKind.Struct or BtfKind.Union })
                continue;
            if (Named(inner, typedef) is { } name)
                yield return name;
            else
                foreach (var found in Embedded(inner))
                    yield return found;
        }
    }

    /// <summary>
    /// The name of the value type a structure is: its own, or the typedef's that names it. Null when it has neither, and when the name belongs to another
    /// definition (the kernel has a few structures of one name): that one is then a type of the member's own, as an unnamed one is.
    /// </summary>
    private string? Named(IBtfType type, string? typedef) =>
        !string.IsNullOrEmpty(type.Name)
            ? (structs.TryGetValue(type.Name!, out var named) && Same(named, type) ? type.Name : null)
            : typedef is not null && typedefStructs.TryGetValue(typedef, out var aliased) && Same(aliased, type) ? typedef : null;

    private static bool Same(IBtfType a, IBtfType b) =>
        ReferenceEquals(a, b)
        || (SizeOf(a) == SizeOf(b) && Members(a).Count == Members(b).Count
            && Members(a).Zip(Members(b)).All(p => p.First.Name == p.Second.Name && p.First.BitOffset == p.Second.BitOffset && p.First.BitfieldSize == p.Second.BitfieldSize
                && Strip(p.First.Type).Type?.Kind == Strip(p.Second.Type).Type?.Kind && Strip(p.First.Type).Type?.Name == Strip(p.Second.Type).Type?.Name));

    internal string Emit(IReadOnlyList<string> names, IEnumerable<string>? arrays)
    {
        _text.AppendLine("namespace Nbpf.Kernel.Structs");
        _text.AppendLine("{");

        // The array types are the core's, one for every length an array of the kernel has: `Array6<byte>` is `char[6]`.
        if (arrays is not null)
        {
            var lengths = new SortedSet<uint>();
            foreach (var name in arrays)
                Lengths(Definition(name), lengths);
            foreach (var length in lengths)
            {
                if (!noDocs)
                    _text.AppendLine($"    /// <summary>An array of {length} elements in a kernel structure, indexed like any array (<c>x[0]</c>).</summary>");
                _text.AppendLine($"    [global::System.Runtime.CompilerServices.InlineArray({length})]");
                _text.AppendLine($"    public struct Array{length}<T> where T : unmanaged");
                _text.AppendLine("    {");
                _text.AppendLine("        private T _element0;");
                _text.AppendLine("    }");
                _text.AppendLine();
            }
        }

        foreach (var name in names)
        {
            var type = Definition(name);
            if (!valueNames.TryGetValue(name, out var spelled))
                continue;
            var kind = type.Kind == BtfKind.Union ? "union" : "struct";
            var what = typedefStructs.ContainsKey(name) ? $"<c>typedef {kind} {{ ... }} {name}</c>" : $"<c>{kind} {name}</c>";
            Type(type, spelled, name, name, $"{what}, {SizeOf(type)} bytes, as the pinned kernel lays it out.", "    ");
        }

        _text.AppendLine("}");
        return _text.ToString();
    }

    private void Lengths(IBtfType type, SortedSet<uint> into)
    {
        foreach (var member in Members(type))
        {
            var (inner, typedef) = Strip(member.Type);
            while (inner is IBtfArray array)
            {
                if (array.Length > 0)
                    into.Add(array.Length);
                (inner, typedef) = Strip(array.ElementType);
            }

            if (inner is IBtfInt { SizeBytes: 16 })
                into.Add(2);
            else if (inner is { Kind: BtfKind.Struct or BtfKind.Union } && Named(inner, typedef) is null)
                Lengths(inner, into);
        }
    }

    /// <summary>One struct: <paramref name="path"/> is what a line of names.txt calls its members (<c>member &lt;path&gt;.&lt;member&gt; &lt;name&gt;</c>).</summary>
    private void Type(IBtfType type, string spelled, string kernelName, string path, string summary, string indent)
    {
        var size = SizeOf(type);
        if (!noDocs)
            _text.AppendLine($"{indent}/// <summary>{summary}</summary>");
        if (size > 0)
        {
            _text.AppendLine($"{indent}[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = {size}, Pack = 1)]");
            _text.AppendLine($"{indent}[global::Nbpf.Kernel.KernelLayout({size})]");
        }
        _text.AppendLine($"{indent}public struct {spelled}");
        _text.AppendLine($"{indent}{{");

        var taken = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Equals"] = "(object.Equals)", ["GetHashCode"] = "(object.GetHashCode)", ["ToString"] = "(object.ToString)", ["GetType"] = "(object.GetType)",
            [spelled] = "(the structure itself)",
        };
        var units = new HashSet<string>(StringComparer.Ordinal);
        if (size > 0)
            Members(type, 0, size, kernelName, path, indent + "    ", taken, units);
        _text.AppendLine($"{indent}}}");
        _text.AppendLine();
    }

    private void Members(IBtfType owner, long baseBits, int size, string kernelName, string path, string indent, Dictionary<string, string> taken, HashSet<string> units)
    {
        foreach (var member in Members(owner))
        {
            var bits = baseBits + member.BitOffset;
            var (type, typedef) = Strip(member.Type);
            var name = member.Name;

            if (string.IsNullOrEmpty(name))
            {
                // An anonymous structure or union: its members are the parent's. (An unnamed bit-field is padding.)
                if (member.BitfieldSize == 0 && type is { Kind: BtfKind.Struct or BtfKind.Union })
                    Members(type, bits, size, kernelName, path, indent, taken, units);
                continue;
            }

            // A member that holds nothing (an empty structure, a flexible array) has no field: the size does not count it.
            if (member.BitfieldSize == 0 && IsEmpty(type, typedef))
                continue;

            var key = $"{path}.{name}";
            var spelled = valueOverrides.TryGetValue(key, out var chosen) || memberOverrides.TryGetValue(key, out chosen) ? chosen : Pascal(name);
            if (spelled is null)
            {
                problems.Add($"member '{key}': the PascalCase rule gives no name; add 'member {key} <name>' to eng/vmlinux/names.txt");
                continue;
            }

            if (!taken.TryAdd(spelled, name))
                problems.Add($"members '{key}' and '{path}.{taken[spelled]}' are both {spelled}; add 'member {key} <name>' (or the other) to eng/vmlinux/names.txt");

            var doc = $"<c>{kernelName}.{name}</c>";
            if (member.BitfieldSize != 0)
            {
                Bits(size, kernelName, spelled, type, bits, (int)member.BitfieldSize, doc, indent, units);
                continue;
            }

            var offset = bits / 8;
            var at = $"at byte {offset}";

            if (BigEndian(member.Type) is { } wire && type is IBtfInt { SizeBytes: 2 or 4 or 8 } swapped)
            {
                var cs = Int(swapped.SizeBytes, signed: false);
                _text.AppendLine($"{indent}[global::System.Runtime.InteropServices.FieldOffset({offset})] private {cs} _{spelled};");
                if (!noDocs)
                    _text.AppendLine($"{indent}/// <summary>{doc}, a <c>{wire}</c> {at}: big-endian in memory, read and written in host order.</summary>");
                _text.AppendLine($"{indent}public {cs} {spelled} {{ readonly get => global::Nbpf.Kernel.NetworkOrder.ToHost(_{spelled}); set => _{spelled} = global::Nbpf.Kernel.NetworkOrder.ToNetwork(value); }}");
                continue;
            }

            // A structure or union with a member name and no type name: a type of this member's own.
            var (elementType, elementTypedef) = (type, typedef);
            var elementWire = BigEndian(member.Type);
            var dimensions = new List<uint>();
            while (elementType is IBtfArray array)
            {
                dimensions.Add(array.Length);
                elementWire = BigEndian(array.ElementType);
                (elementType, elementTypedef) = Strip(array.ElementType);
            }

            string? element;
            if (elementType is { Kind: BtfKind.Struct or BtfKind.Union } unnamed && Named(unnamed, elementTypedef) is null)
            {
                element = spelled + (unnamed.Kind == BtfKind.Union ? "Union" : "Struct");
                if (!taken.TryAdd(element, name))
                    problems.Add($"the type of '{key}' would be {element}, which is taken; add 'member {key} <name>' to eng/vmlinux/names.txt");
                Type(unnamed, element, $"{kernelName}.{name}", key, $"The unnamed {(unnamed.Kind == BtfKind.Union ? "union" : "struct")} of <c>{kernelName}.{name}</c>, {SizeOf(unnamed)} bytes.", indent);
            }
            else
            {
                element = Element(elementType, elementTypedef, dimensions.Count > 0 ? elementWire : null);
            }

            if (element is null)
                continue; // nothing C# has for it (a float)

            for (var i = dimensions.Count - 1; i >= 0; i--)
                element = $"{Namespace}Array{dimensions[i]}<{element}>";

            if (!noDocs)
            {
                var note = elementWire is null || dimensions.Count == 0 ? type is IBtfEnum or IBtfEnum64 ? $", an <c>enum {type.Name}</c>," : "" : $", <c>{elementWire}</c> elements,";
                _text.AppendLine($"{indent}/// <summary>{doc}{note} {at}.</summary>");
            }

            _text.AppendLine($"{indent}[global::System.Runtime.InteropServices.FieldOffset({offset})] public {element} {spelled};");
        }
    }

    private bool IsEmpty(IBtfType? type, string? typedef)
    {
        while (type is IBtfArray array)
        {
            if (array.Length == 0)
                return true;
            (type, typedef) = Strip(array.ElementType);
        }

        return type is { Kind: BtfKind.Struct or BtfKind.Union } && SizeOf(type) == 0;
    }

    private string? Element(IBtfType? type, string? typedef, string? wire) => type switch
    {
        IBtfInt { SizeBytes: 2 or 4 or 8 } integer when wire is not null => $"global::Nbpf.Kernel.Be{integer.SizeBytes * 8}",
        IBtfInt { IsBool: true, SizeBytes: 1 } => "bool",
        IBtfInt { SizeBytes: 1 or 2 or 4 or 8 } integer => Int(integer.SizeBytes, integer.IsSigned),
        IBtfInt { SizeBytes: 16 } => $"{Namespace}Array2<ulong>",
        IBtfEnum { SizeBytes: 1 or 2 or 4 } enumeration => Int(enumeration.SizeBytes, enumeration.IsSigned),
        IBtfEnum64 enumeration => Int(8, enumeration.IsSigned),
        IBtfPtr pointer => $"global::Nbpf.Kernel.KPtr<global::Nbpf.Kernel.Vmlinux.{Pointee(pointer)}>",
        { Kind: BtfKind.Struct or BtfKind.Union } when Named(type, typedef) is { } name => valueNames.TryGetValue(name, out var spelled) ? Namespace + spelled : null,
        _ => null,
    };

    private string Pointee(IBtfPtr pointer) =>
        Strip(pointer.Pointee).Type is { Kind: BtfKind.Struct or BtfKind.Union or BtfKind.Fwd } target && !string.IsNullOrEmpty(target.Name) && structs.ContainsKey(target.Name!)
            ? typeNames.GetValueOrDefault(target.Name!, "Void")
            : "Void";

    /// <summary>
    /// A bit-field, as a property over an unsigned field that holds its bits: the smallest naturally aligned unit of the structure that covers it, else the
    /// smallest at its first byte. Fields that share a unit share the backing field.
    /// </summary>
    private void Bits(int size, string owner, string spelled, IBtfType? type, long bitOffset, int width, string doc, string indent, HashSet<string> units)
    {
        var (cs, signed, boolean) = type switch
        {
            IBtfInt { IsBool: true } => ("bool", false, true),
            IBtfInt { SizeBytes: 1 or 2 or 4 or 8 } integer => (Int(integer.SizeBytes, integer.IsSigned), integer.IsSigned, false),
            IBtfEnum { SizeBytes: 1 or 2 or 4 } enumeration => (Int(enumeration.SizeBytes, enumeration.IsSigned), enumeration.IsSigned, false),
            IBtfEnum64 enumeration => (Int(8, enumeration.IsSigned), enumeration.IsSigned, false),
            _ => (null, false, false),
        };
        if (cs is null)
            return;

        var (first, last) = (bitOffset / 8, (bitOffset + width - 1) / 8);

        long offset = -1;
        var unit = 0;
        // Aligned units first, then any that starts at the field's first byte.
        foreach (var (candidate, aligned) in new[] { (1, true), (2, true), (4, true), (8, true), (2, false), (4, false), (8, false) })
        {
            var at = aligned ? first / candidate * candidate : first;
            if (last < at + candidate && at + candidate <= size)
            {
                (offset, unit) = (at, candidate);
                break;
            }
        }

        if (unit == 0)
        {
            problems.Add($"bit-field {owner}.{spelled} is in no 1, 2, 4 or 8 byte unit of its structure");
            return;
        }

        var shift = (int)(bitOffset - offset * 8);
        var storage = Int(unit, signed: false);
        var field = $"_bits{offset}_{unit}";
        if (units.Add(field))
            _text.AppendLine($"{indent}[global::System.Runtime.InteropServices.FieldOffset({offset})] private {storage} {field};");

        var mask = width == 64 ? ulong.MaxValue : (1UL << width) - 1;
        var whole = width == unit * 8;
        // What the arithmetic is done in: a byte or a short promotes to int.
        var (suffix, wide) = unit switch { 8 => ("UL", "ulong"), 4 => ("u", "uint"), _ => ("", "int") };
        string Literal(ulong value) => $"0x{value:X}{suffix}";
        var down = shift == 0 ? field : $"({field} >> {shift})";
        var raw = whole ? down : $"({down} & {Literal(mask)})";
        string get;
        if (boolean)
        {
            get = $"{raw} != 0";
        }
        else if (signed)
        {
            var (signedWide, total) = unit == 8 ? ("long", 64) : ("int", 32);
            var up = total - shift - width;
            get = $"({cs})((({signedWide}){field} << {up}) >> {total - width})";
        }
        else
        {
            get = $"({cs}){raw}";
        }

        var given = boolean ? "(value ? 1 : 0)" : $"({wide})value";
        if (boolean && wide != "int")
            given = $"({wide})(value ? 1 : 0)";
        var placed = whole ? given : $"({given} & {Literal(mask)})";
        if (shift != 0)
            placed = $"({placed} << {shift})";
        var cleared = unit == 8 ? Literal(~(mask << shift)) : unit == 4 ? Literal((uint)~(mask << shift)) : $"0x{(uint)(~(mask << shift)) & (unit == 1 ? 0xFFu : 0xFFFFu):X}";
        var set = whole ? placed : $"({field} & {cleared}) | {placed}";

        if (!noDocs)
            _text.AppendLine($"{indent}/// <summary>{doc}, {width} {(width == 1 ? "bit" : "bits")} at bit {bitOffset}.</summary>");
        _text.AppendLine($"{indent}public {cs} {spelled} {{ readonly get => {get}; set => {field} = ({storage})({set}); }}");
    }

    private static string Int(int size, bool signed) => (size, signed) switch
    {
        (1, true) => "sbyte", (1, false) => "byte", (2, true) => "short", (2, false) => "ushort", (4, true) => "int", (4, false) => "uint", (_, true) => "long", _ => "ulong",
    };

    private static int SizeOf(IBtfType? type) => type switch { IBtfStruct s => s.SizeBytes, IBtfUnion u => u.SizeBytes, _ => 0 };

    private static IReadOnlyList<BtfMember> Members(IBtfType type) => type switch { IBtfStruct s => s.Members, IBtfUnion u => u.Members, _ => [] };

    /// <summary>The type behind the typedefs and qualifiers, and the outermost typedef's name.</summary>
    private static (IBtfType? Type, string? Typedef) Strip(IBtfType? type)
    {
        string? name = null;
        while (type is IBtfTypedef or IBtfQualifier or IBtfTypeTag)
        {
            if (type is IBtfTypedef typedef)
                name ??= typedef.Name;
            type = type switch { IBtfTypedef t => t.Target, IBtfQualifier q => q.Target, IBtfTypeTag g => g.Target, _ => null };
        }

        return (type, name);
    }

    /// <summary><c>__be16</c>, <c>__be32</c> or <c>__be64</c> when one of the typedefs the type goes through is one of them.</summary>
    private static string? BigEndian(IBtfType? type)
    {
        while (type is IBtfTypedef or IBtfQualifier or IBtfTypeTag)
        {
            if (type is IBtfTypedef { Name: "__be16" or "__be32" or "__be64" } typedef)
                return typedef.Name;
            type = type switch { IBtfTypedef t => t.Target, IBtfQualifier q => q.Target, IBtfTypeTag g => g.Target, _ => null };
        }

        return null;
    }

    private static string? Pascal(string name)
    {
        var builder = new StringBuilder();
        foreach (var part in name.Split('_', StringSplitOptions.RemoveEmptyEntries))
        {
            builder.Append(char.ToUpperInvariant(part[0]));
            builder.Append(part.AsSpan(1));
        }

        return builder.Length == 0 || char.IsDigit(builder[0]) ? null : builder.ToString();
    }
}
