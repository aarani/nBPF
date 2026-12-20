// Generates src/Nbpf.Kernel.Types/Vmlinux.g.cs: C# accessors for the fields of kernel structures (COMPILER.md, M10 / P3).
// Run with the .NET 10 SDK:
//
//   dotnet run eng/gen-vmlinux.cs                       rewrites the checked-in file for the structures in eng/vmlinux/roots.txt
//   dotnet run eng/gen-vmlinux.cs -- --check            fails if the checked-in file is out of date
//   dotnet run eng/gen-vmlinux.cs -- --all --out <f>    every structure, to measure what that costs (never checked in)
//
// The input is the kernel's own BTF, a pinned file in the repository (eng/vmlinux/*.btf.gz), never the running kernel's:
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
// Not generated, and counted in the report: bit-fields, arrays of anything but integers, 64-bit enums, floats, named members of
// an unnamed struct type, and pointers to anything else (pointers to pointers, to functions). Anonymous structures and unions are flattened into their parent, at the right offset.
#:project ../src/Nbpf.Btf/Nbpf.Btf.csproj
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.IO.Compression;
using System.Text;
using Nbpf.Btf;

var root = FindRoot(Directory.GetCurrentDirectory());
var pinned = Path.Combine(root, "eng", "vmlinux", "vmlinux-6.18.64-nbpf.btf.gz");
const string KernelRelease = "6.18.64";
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

// Every named structure or union, once: the kernel BTF has duplicates only for different definitions, so the first wins.
var structs = new Dictionary<string, IBtfType>(StringComparer.Ordinal);
foreach (var type in graph.Types)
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
foreach (var line in File.ReadAllLines(Path.Combine(root, "eng", "vmlinux", "names.txt")).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')))
{
    var fields = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
    if (fields.Length < 3 || fields[0] is not ("type" or "member"))
        return Fail($"names.txt: not 'type <kernel name> <C# name>' or 'member <struct>.<member> <C# name>': {line}");
    (fields[0] == "type" ? typeOverrides : memberOverrides)[fields[1]] = fields[2].Split(' ')[0];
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
// through the map in eng/vmlinux/groups.txt; a family the map does not know goes to alphabetical Misc packages. BTF says nothing of subsystems, so this
// is a guess from names, kept by hand. A package is generated at build time, so the repository holds no more than the core's source.
const int MiscTarget = 6000;
var groups = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
if (group is not null || where is not null || listGroups || args.Contains("--families"))
{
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

    // The rest, in alphabetical buckets of about MiscTarget accessors each, named for the letters they span (MiscAtoC).
    var bucket = new List<string>();
    var bucketCount = 0;
    var first = "";
    var last = "";
    void CloseBucket()
    {
        if (bucket.Count == 0)
            return;
        groups[$"Misc{char.ToUpperInvariant(first[0])}to{char.ToUpperInvariant(last[0])}"] = bucket;
        bucket = [];
        bucketCount = 0;
    }

    foreach (var family in misc)
    {
        var count = family.Sum(n => Accessors(n).Count);
        if (bucketCount > 0 && bucketCount + count > MiscTarget)
            CloseBucket();
        if (bucket.Count == 0)
            first = family.Key;
        bucket.AddRange(family);
        bucketCount += count;
        last = family.Key;
    }

    CloseBucket();
}

if (listGroups)
{
    foreach (var name in groups.Keys)
        Console.WriteLine(name);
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

    foreach (var problem in problems)
        Console.Error.WriteLine(problem);
    Console.Error.WriteLine(problems.Count == 0 ? $"names: {allNames.Count} structures, no problems" : $"names: {problems.Count} problems");
    return problems.Count == 0 ? 0 : 1;
}

// ---- write
var text = new StringBuilder();
text.AppendLine("// <auto-generated>");
text.AppendLine("//   Generated by eng/gen-vmlinux.cs from the BTF of Linux " + KernelRelease + " (eng/vmlinux/). Do not edit.");
text.AppendLine("//   The names and layouts are the Linux kernel's, which is GPL-2.0, as is this repository (LICENSE, REUSE.toml).");
text.AppendLine("// </auto-generated>");
text.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
text.AppendLine(group is not null
    ? $"// The kernel types of the {group} package (Nbpf.Kernel.Types.{group}): the accessors of some structures, whose marker types are in Nbpf.Kernel.Types."
    : "// This assembly (Nbpf.Kernel.Types) is separate from Nbpf.Kernel so that nothing derived from kernel internals is in it: see NOTICE.md.");
text.AppendLine("#nullable enable");
text.AppendLine("namespace Nbpf.Kernel;");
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
    // duplicate-member checks grow with the square of them. Measured: 21,594 accessors took 44 s in one class (see DESIGN.md 6.3).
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
if (problems.Count > 0)
{
    foreach (var problem in problems)
        Console.Error.WriteLine(problem);
    return Fail($"{problems.Count} names the generator will not guess; see eng/vmlinux/names.txt");
}

var generated = text.ToString().ReplaceLineEndings("\n");

Console.Error.WriteLine($"{rootNames.Count} structures with accessors, {markers.Count} marker types, {emitted} accessors, {generated.Length / 1024} KiB of source");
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
