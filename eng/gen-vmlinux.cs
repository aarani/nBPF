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

var rootNames = all
    ? structs.Keys.Where(n => Members(structs[n]).Count > 0).Order(StringComparer.Ordinal).ToList()
    : File.ReadAllLines(Path.Combine(root, "eng", "vmlinux", "roots.txt"))
        .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
if (limit > 0)
    rootNames = rootNames.Take(limit).ToList();
foreach (var name in rootNames)
{
    if (!structs.ContainsKey(name))
        return Fail($"roots: no struct or union '{name}' in the BTF");
}

// ---- what each root yields
var skipped = new SortedDictionary<string, int>(StringComparer.Ordinal);
var accessors = new Dictionary<string, List<Accessor>>();
var referenced = new SortedSet<string>(StringComparer.Ordinal);
foreach (var name in rootNames)
{
    var list = new List<Accessor>();
    Collect(structs[name], 0, list, name);
    accessors[name] = list;
    foreach (var accessor in list.Where(a => a.NamesStructure))
        referenced.Add(accessor.Other!);
}

var markers = new SortedSet<string>(rootNames, StringComparer.Ordinal);
markers.UnionWith(referenced);
var usesVoid = accessors.Values.SelectMany(l => l).Any(a => a.Other is "void" or "int" && (a.Kind == AccessorKind.Pointer || (a.Kind == AccessorKind.Array && a.ElementKind == AccessorKind.Pointer)));

// ---- names
var typeNames = new Dictionary<string, string>(StringComparer.Ordinal);
var used = new HashSet<string>(StringComparer.Ordinal) { "CurrentTask", "Void" };
foreach (var name in markers)
{
    var pascal = Pascal(name);
    if (!used.Add(pascal))
    {
        var n = 2;
        while (!used.Add($"{pascal}_{n}")) n++;
        pascal = $"{pascal}_{n}";
    }

    typeNames[name] = pascal;
}

// ---- write
var text = new StringBuilder();
text.AppendLine("// <auto-generated>");
text.AppendLine("//   Generated by eng/gen-vmlinux.cs from the BTF of Linux " + KernelRelease + " (eng/vmlinux/). Do not edit.");
text.AppendLine("//   The names and layouts are the Linux kernel's, which is GPL-2.0, as is this repository (LICENSE, REUSE.toml).");
text.AppendLine("// </auto-generated>");
text.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
text.AppendLine("// This assembly (Nbpf.Kernel.Types) is separate from Nbpf.Kernel so that nothing derived from kernel internals is in it: see NOTICE.md.");
text.AppendLine("#nullable enable");
text.AppendLine("namespace Nbpf.Kernel;");
text.AppendLine();
text.AppendLine("public static partial class Vmlinux");
text.AppendLine("{");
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
    var type = typeNames[name];
    var kind = structs[name].Kind == BtfKind.Union ? "union" : "struct";
    text.AppendLine($"    /// <summary><c>{kind} {name}</c>.</summary>");
    text.AppendLine($"    public struct {type};");
    text.AppendLine();
    if (!accessors.TryGetValue(name, out var list) || list.Count == 0)
        continue;

    // Each structure's accessors are a static class of their own, not members of Vmlinux: the implementation of an extension member is a static method of
    // the class that holds the block, so in one class there would be thousands of overloads of get_Pid, get_Next and the like, and the compiler's
    // duplicate-member checks grow with the square of them. Measured: 21,594 accessors took 44 s in one class (see DESIGN.md 6.3).
    classes.AppendLine($"public static class {type}Accessors");
    classes.AppendLine("{");
    classes.AppendLine($"    extension(KPtr<global::Nbpf.Kernel.Vmlinux.{type}> value)");
    classes.AppendLine("    {");
    var taken = new HashSet<string>(StringComparer.Ordinal) { "IsNull", "Equals", "GetHashCode", "ToString", "GetType", "Value" };
    foreach (var accessor in list)
    {
        var property = Pascal(accessor.Member);

        if (!taken.Add(property))
        {
            var n = 2;
            while (!taken.Add($"{property}_{n}")) n++;
            property = $"{property}_{n}";
        }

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

text.AppendLine("}");
text.AppendLine();
text.Append(classes);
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
static string Pascal(string name)
{
    var builder = new StringBuilder();
    foreach (var part in name.Split('_', StringSplitOptions.RemoveEmptyEntries))
    {
        builder.Append(char.ToUpperInvariant(part[0]));
        builder.Append(part.AsSpan(1));
    }

    if (builder.Length == 0)
        return "Anonymous";
    return char.IsDigit(builder[0]) ? "F" + builder : builder.ToString();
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
