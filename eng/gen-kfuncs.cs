// Writes src/Nbpf.Kernel.Types/Kfuncs.g.cs: a typed stub for each kernel function the pinned BTF tags as a kfunc (bpf_kfunc), the kernel's own BTF and its
// modules', with the value types their objects on the stack need. Every tagged function is generated or written by hand (KfuncsByHand.cs); the generator fails
// on one it cannot write. Run with the .NET 10 SDK:
//
//   dotnet run eng/gen-kfuncs.cs              rewrites the checked-in file
//   dotnet run eng/gen-kfuncs.cs -- --check   fails if it is out of date
#:project ../src/Nbpf.Btf/Nbpf.Btf.csproj
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Nbpf.Btf;

var root = FindRoot(Directory.GetCurrentDirectory());
var output = Path.Combine(root, "src", "Nbpf.Kernel.Types", "Kfuncs.g.cs");
var pinned = Path.Combine(root, "eng", "vmlinux");
var graph = BtfReader.Read(Decompressed(Path.Combine(pinned, "vmlinux-ubuntu-7.0.0-48-generic-amd64.btf.gz")));
// module-<name>-ubuntu-<release>-amd64.btf.gz
var modules = Directory.GetFiles(pinned, "module-*.btf.gz").Order(StringComparer.Ordinal)
    .Select(path => (Name: Path.GetFileName(path).Split('-')[1], Btf: BtfReader.ReadSplit(Decompressed(path), graph))).ToList();

var markers = Regex.Matches(File.ReadAllText(Path.Combine(root, "src", "Nbpf.Kernel.Types", "Vmlinux.g.cs")), """\[KernelType\("(?<kernel>\w+)"\)\]\s*public (?:readonly )?struct (?<name>\w+)""")
    .ToDictionary(m => m.Groups["kernel"].Value, m => m.Groups["name"].Value);

static IEnumerable<IBtfFunc> Tagged(IEnumerable<IBtfType> types) =>
    types.OfType<IBtfDeclTag>().Where(t => t.Value == "bpf_kfunc" && t.ComponentIndex == -1).Select(t => t.Target).OfType<IBtfFunc>();

// The module of each kfunc a module has.
var moduleOf = new Dictionary<IBtfFunc, string>(ReferenceEqualityComparer.Instance);
foreach (var (name, btf) in modules)
{
    foreach (var function in Tagged(btf.OwnTypes))
        moduleOf[function] = name;
}

var kfuncs = Tagged(graph.Types).Concat(moduleOf.Keys).OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
if (kfuncs.GroupBy(f => f.Name).FirstOrDefault(g => g.Count() > 1) is { } twice)
    return Fail($"'{twice.Key}' is a kfunc of more than one of the kernel and its modules");

// Written by hand (KfuncsByHand.cs): their signatures say less than what they take.
var byHand = new HashSet<string>
{
    "bpf_obj_new_impl", "bpf_obj_drop_impl", "bpf_percpu_obj_new_impl", "bpf_percpu_obj_drop_impl", "bpf_refcount_acquire_impl", "bpf_list_push_front_impl",
    "bpf_list_push_back_impl", "bpf_list_pop_front", "bpf_list_pop_back", "bpf_list_front", "bpf_list_back", "bpf_rbtree_add_impl", "bpf_rbtree_first", "bpf_rbtree_root",
    "bpf_rbtree_left", "bpf_rbtree_right", "bpf_rbtree_remove", "bpf_wq_set_callback", "bpf_task_work_schedule_resume", "bpf_task_work_schedule_signal", "bpf_cast_to_kern_ctx", "bpf_rdonly_cast", "bpf_stream_vprintk",
    "bpf_session_is_return", "bpf_session_cookie", "scx_bpf_error_bstr", "scx_bpf_dump_bstr", "scx_bpf_exit_bstr",
};
foreach (var name in byHand.Where(n => kfuncs.All(f => f.Name != n)))
    return Fail($"'{name}' is listed as written by hand and is no kfunc of the pinned kernel");

var scalars = new Dictionary<(int Size, bool Signed), string>
{
    [(1, false)] = "byte", [(1, true)] = "sbyte", [(2, false)] = "ushort", [(2, true)] = "short",
    [(4, false)] = "uint", [(4, true)] = "int", [(8, false)] = "ulong", [(8, true)] = "long",
};
var keywords = new HashSet<string> { "lock", "event", "params", "ref", "out", "in", "object", "string", "base", "checked", "fixed", "operator" };

var text = new StringBuilder();
var opaque = new SortedDictionary<string, IBtfStruct>(StringComparer.Ordinal); // structures kept on the stack or in map values
var count = 0;
var variants = 0; // the stubs beyond one per kfunc

foreach (var function in kfuncs)
{
    if (byHand.Contains(function.Name))
        continue;
    var proto = function.Proto;
    var declarations = new List<string>();
    var registers = new List<string>();
    var generics = new List<(string Name, string Constraint)>();
    // The structure pointers, by their place in the declarations: each has a form or two, and there is a stub for every combination.
    var pointers = new List<(int At, List<Form> Forms)>();
    string? failed = null;
    var parameters = proto.Params;
    var taken = parameters.Select(x => Strip(x.Type) is IBtfPtr to ? Strip(to.Pointee)?.Name : null).Where(n => !string.IsNullOrEmpty(n))
        .GroupBy(n => n!).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
    for (var i = 0; i < parameters.Count; i++)
    {
        var (name, type) = (parameters[i].Name, Strip(parameters[i].Type));
        var cName = Camel(name.Contains("__") ? name[..name.IndexOf("__", StringComparison.Ordinal)] : name);
        var index = declarations.Count;
        var next = i + 1 < parameters.Count ? parameters[i + 1].Name : "";
        var pointee = type is IBtfPtr p ? Strip(p.Pointee) : null;
        var isConst = type is IBtfPtr { Pointee: { } raw } && HasConst(raw);

        // The size of what the function returns, which is the type the caller asks for (hid_bpf_get_data).
        if (name is "rdwr_buf_size" or "rdonly_buf_size")
        {
            generics.Add(("T", "unmanaged"));
            registers.Add("sR");
            continue;
        }

        // A buffer and its size.
        if (type is IBtfPtr && (next.EndsWith("__sz", StringComparison.Ordinal) || next.EndsWith("__szk", StringComparison.Ordinal)))
        {
            var generic = generics.Any(g => g.Name == "T") ? "TBuffer" : "T";
            generics.Add((generic, "unmanaged"));
            declarations.Add($"{(isConst ? "in" : "ref")} {generic} {cName}");
            registers.Add(index.ToString());
            registers.Add("s" + index);
            i++;
            continue;
        }

        if (name.EndsWith("__str", StringComparison.Ordinal))
        {
            declarations.Add($"string {cName}");
            registers.Add("t" + index);
            continue;
        }

        if (name.EndsWith("__map", StringComparison.Ordinal))
        {
            // An arena's pages come from an arena: the verifier lets any map through, and the kernel then does nothing with it.
            if (function.Name.StartsWith("bpf_arena_", StringComparison.Ordinal))
                declarations.Add("Arena arena");
            else
            {
                generics.Add(("TMap", "class"));
                declarations.Add($"TMap {cName}");
            }
            registers.Add(index.ToString());
            continue;
        }

        switch (type)
        {
            case IBtfInt integer when integer.IsBool:
                declarations.Add($"bool {cName}");
                break;
            case IBtfInt integer when scalars.TryGetValue(((int)integer.SizeBytes, integer.IsSigned), out var cs):
                declarations.Add($"{cs} {cName}");
                break;
            case IBtfEnum e when scalars.TryGetValue(((int)e.SizeBytes, false), out var enumCs):
                declarations.Add($"{enumCs} {cName}");
                break;
            case IBtfEnum64:
                declarations.Add($"ulong {cName}");
                break;
            case IBtfPtr when name.EndsWith("__ign", StringComparison.Ordinal):
                declarations.Add($"ulong {cName}");
                break;
            case IBtfPtr when pointee is IBtfStruct { Name: "xdp_md" }:
                declarations.Add($"XdpContext {cName}");
                break;
            case IBtfPtr when pointee is IBtfStruct { Name: "__sk_buff" }:
                declarations.Add($"SkBuffContext {cName}");
                break;
            case IBtfPtr when pointee is IBtfStruct { Name: "bpf_dynptr" }:
                declarations.Add($"{(isConst ? "in" : "ref")} BpfDynptr {cName}");
                break;
            case IBtfPtr when pointee is IBtfStruct s && (s.Name.StartsWith("bpf_iter_", StringComparison.Ordinal) || s.Name is "bpf_wq" or "bpf_res_spin_lock" or "bpf_task_work"):
                opaque[s.Name] = s;
                declarations.Add($"ref {Pascal(s.Name)} {cName}");
                break;
            case IBtfPtr when pointee is IBtfInt { IsBool: true }:
                declarations.Add($"ref bool {cName}");
                break;
            case IBtfPtr when pointee is IBtfInt target && scalars.TryGetValue(((int)target.SizeBytes, target.IsSigned), out var pointed):
                declarations.Add($"ref {pointed} {cName}");
                break;
            // Any other structure or union, the way the verifier takes it (get_kfunc_ptr_arg_type, kernel/bpf/verifier.c): a register that holds a pointer
            // to a kernel object is taken as that object, whatever the structure is; any other is taken as memory, which it allows only where the structure
            // is made of scalars (__btf_type_is_scalar_struct). So such a structure has both forms, and a stub for each.
            case IBtfPtr when pointee is IBtfStruct or IBtfUnion or IBtfFwd:
                var forms = new List<Form>();
                if (markers.TryGetValue(pointee!.Name, out var marker))
                    forms.Add(new Form($"KPtr<Vmlinux.{marker}> {cName}", null, null));
                if (IsScalarStruct(pointee, 0))
                {
                    // Its type, a structure of the kernel types packages or the program's own of the same layout, is the caller's to say. Beside a form
                    // that takes a KPtr, never `in`: C# would then take a KPtr of another structure as the caller's memory, silently.
                    var generic = "T" + Pascal(taken.Contains(pointee.Name) ? cName.TrimStart('@') : pointee.Name);
                    var modifier = !isConst ? "ref" : forms.Count > 0 ? "ref readonly" : "in";
                    var note = forms.Count > 0
                        ? $"<c>{cName.TrimStart('@')}</c> is the program's own memory (a map value, its stack) laid out as <c>{pointee.Name}</c> (<c>Nbpf.Kernel.Structs.{Pascal(pointee.Name)}</c>), which the verifier allows for a structure of scalars only."
                        : $"<c>{cName.TrimStart('@')}</c> is a <c>{pointee.Name}</c> (<c>Nbpf.Kernel.Structs.{Pascal(pointee.Name)}</c>).";
                    forms.Add(new Form($"{modifier} {generic} {cName}", generic, note));
                }

                if (forms.Count == 0)
                {
                    failed = $"parameter '{name}', a structure no program can name or hand over as memory";
                    break;
                }

                pointers.Add((declarations.Count, forms));
                declarations.Add("");
                break;
            case IBtfPtr when pointee is IBtfEnum pointedEnum && scalars.TryGetValue(((int)pointedEnum.SizeBytes, false), out var enumPointed):
                declarations.Add($"ref {enumPointed} {cName}");
                break;
            case IBtfPtr when pointee is null:
                // A pointer of no type: an address the function takes as it is.
                declarations.Add($"ulong {cName}");
                break;
            default:
                failed = $"parameter '{name}' of a kind the generator does not know";
                break;
        }

        registers.Add(index.ToString());
    }

    var returned = Strip(proto.ReturnType);
    var result = returned switch
    {
        null => "void",
        IBtfPtr when registers.Contains("sR") => "MapValue<T>",
        IBtfInt { IsBool: true } => "bool",
        IBtfInt i when scalars.TryGetValue(((int)i.SizeBytes, i.IsSigned), out var cs) => cs,
        IBtfEnum e when scalars.TryGetValue(((int)e.SizeBytes, false), out var enumCs) => enumCs,
        // An address in an arena (void __arena *): the program reaches it with Arena.Ref.
        IBtfPtr { Pointee: IBtfTypeTag { Name: "address_space(1)" } } => "ulong",
        IBtfPtr { Pointee: var to } when Strip(to) is (IBtfStruct or IBtfUnion or IBtfFwd) and var s && markers.TryGetValue(s!.Name, out var marker) => $"KPtr<Vmlinux.{marker}>",
        // Memory of the size a buffer says (bpf_dynptr_slice): nullable, like a map value.
        IBtfPtr { Pointee: var to } when Strip(to) is null && generics.Any(g => g.Name == "T") => "MapValue<T>",
        IBtfPtr { Pointee: var to } when Strip(to) is IBtfInt target && scalars.TryGetValue(((int)target.SizeBytes, target.IsSigned), out var pointed) => $"KPtr<Vmlinux.Void>",
        _ => null,
    };
    if (result is null)
        failed ??= "a result of a kind the generator does not know";
    if (failed is not null)
        return Fail($"{function.Name}: {failed}; give it a rule, or write it by hand");

    // Every combination of the pointers' forms; the first takes each as the first of its forms, a kernel object where it can be one.
    IEnumerable<List<Form>> combinations = [[]];
    foreach (var (_, forms) in pointers)
        combinations = combinations.SelectMany(chosen => forms.Select(form => chosen.Append(form).ToList())).ToList();

    var first = true;
    foreach (var chosen in combinations)
    {
        var signature = declarations.ToList();
        for (var i = 0; i < chosen.Count; i++)
            signature[pointers[i].At] = chosen[i].Declaration;
        // A slice points into the dynptr's data or into the buffer, never at the dynptr itself: without scoped, C# assumes it may. The buffer is left.
        if (result == "MapValue<T>")
            signature = signature.Select(d => d.StartsWith("in ") ? "scoped " + d : d).ToList();

        var all = generics.Concat(chosen.Where(f => f.Generic is not null).Select(f => (Name: f.Generic!, Constraint: "unmanaged"))).ToList();
        var method = Pascal(function.Name);
        var generic_ = all.Count == 0 ? "" : $"<{string.Join(", ", all.Select(g => g.Name))}>";
        var constraints = string.Concat(all.Select(g => $" where {g.Name} : {g.Constraint}"));
        var memory = generics.Any(g => g.Name is "T" or "TBuffer") ? " A buffer's size is its type's." : "";
        if (proto.Params.Select(x => x.Type).Append(proto.ReturnType).Any(t => t is IBtfPtr { Pointee: IBtfTypeTag { Name: "address_space(1)" } }))
            memory += " An address in the arena is a <c>ulong</c>, which <c>Arena.Ref</c> reaches.";
        var whose = moduleOf.TryGetValue(function, out var module) ? $"a kfunc of the module <c>{module}</c>, which has to be loaded" : "a kfunc";
        foreach (var note in chosen.Select(f => f.Note).Where(n => n is not null))
            memory += " " + note;
        text.AppendLine($"    /// <summary>The kernel function <c>{function.Name}</c> ({whose}); which program types may call it, and from which release, is the kernel's to say.{memory}</summary>");
        text.AppendLine($"    [KfuncStub(\"{function.Name}\", \"{string.Join(",", registers)}\")]");
        text.AppendLine($"    public static {result} {method}{generic_}({string.Join(", ", signature)}){constraints} => throw KernelOnly.Exception();");
        text.AppendLine();
        if (!first)
            variants++;
        first = false;
    }

    count++;
}

var file = new StringBuilder();
file.AppendLine("// <auto-generated>");
file.AppendLine("//   Generated by eng/gen-kfuncs.cs from the BTF in eng/vmlinux. Do not edit. The names and signatures are the Linux kernel's, which is GPL-2.0.");
file.AppendLine("// </auto-generated>");
file.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
file.AppendLine("#nullable enable");
file.AppendLine("namespace Nbpf.Kernel;");
file.AppendLine();
file.AppendLine("/// <summary>");
file.AppendLine($"/// The kernel functions programs may call (kfuncs), {count} of the {kfuncs.Count} the pinned kernel and its modules tag ({byHand.Count} more are written by hand). The loader resolves each by name");
file.AppendLine("/// in the running kernel's BTF and its modules', and says which neither has. A pointer to a structure of scalars takes a kernel object or the program's");
file.AppendLine("/// own memory, and has an overload for each. Flags of a kfunc that BTF does not record (that it releases a reference, say) are the verifier's to check.");
file.AppendLine("/// </summary>");
file.AppendLine("public static partial class Kfuncs");
file.AppendLine("{");
file.Append(text.ToString().TrimEnd('\n'));
file.AppendLine();
file.AppendLine("}");
opaque["bpf_task_work"] = (IBtfStruct)graph.Find("bpf_task_work", BtfKind.Struct)!;
opaque["bpf_wq"] = (IBtfStruct)graph.Find("bpf_wq", BtfKind.Struct)!;
foreach (var (name, structure) in opaque)
{
    // The kernel finds such a field of a map value by its name and its exact size, at an offset its alignment divides (btf_find_field_one and
    // btf_find_struct, kernel/bpf/btf.c), and takes one of another size for any other member: so the C# struct has the size the BTF gives, in integers
    // of the structure's alignment.
    var size = structure.SizeBytes;
    var alignment = Alignment(structure);
    if (size == 0 || size % alignment != 0)
        return Fail($"struct {name}: {size} bytes are no whole number of its alignment, {alignment}");
    var unit = scalars[(alignment, false)];
    file.AppendLine();
    file.AppendLine($"/// <summary><c>struct {name}</c>, which only kfuncs look inside ({size} bytes).</summary>");
    file.AppendLine($"[KernelType(\"{name}\")]");
    file.AppendLine("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]");
    file.AppendLine($"public struct {Pascal(name)}");
    file.AppendLine("{");
    file.AppendLine($"    private {unit} {string.Join(", ", Enumerable.Range(0, size / alignment).Select(w => "_o" + w))};");
    file.AppendLine("}");
}

var content = file.ToString().ReplaceLineEndings("\n");
if (args.Contains("--check"))
{
    if (!File.Exists(output) || File.ReadAllText(output) != content)
        return Fail($"out of date: {Path.GetRelativePath(root, output)}; rerun dotnet run eng/gen-kfuncs.cs");
    Console.WriteLine("the kfunc stubs are up to date");
    return 0;
}

File.WriteAllText(output, content);
Console.WriteLine($"wrote {Path.GetRelativePath(root, output)}: {count} of {kfuncs.Count} kfuncs ({variants} further overloads), {opaque.Count} value types");
return 0;

string Camel(string name)
{
    var parts = name.Split('_', StringSplitOptions.RemoveEmptyEntries);
    var camel = parts.Length == 0 ? "arg" : parts[0] + string.Concat(parts.Skip(1).Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
    return keywords.Contains(camel) ? "@" + camel : camel;
}

static byte[] Decompressed(string path)
{
    var bytes = new MemoryStream();
    using (var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress))
        gzip.CopyTo(bytes);
    return bytes.ToArray();
}

static string Pascal(string name) => string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(p => char.ToUpperInvariant(p[0]) + p[1..]));

static IBtfType? Strip(IBtfType? type)
{
    while (true)
    {
        switch (type)
        {
            case IBtfTypedef t: type = t.Target; break;
            case IBtfQualifier q: type = q.Target; break;
            case IBtfTypeTag g: type = g.Target; break;
            default: return type;
        }
    }
}

// The alignment C gives a type: an integer's or enum's size, a pointer's eight bytes, an array's element, the largest of a structure's or union's members.
// (BTF does not record an __aligned attribute; none of these structures asks for more than its members do.)
static int Alignment(IBtfType? type) => Strip(type) switch
{
    IBtfInt i => i.SizeBytes,
    IBtfEnum e => e.SizeBytes,
    IBtfEnum64 e => e.SizeBytes,
    IBtfPtr => 8,
    IBtfArray a => Alignment(a.ElementType),
    IBtfStruct s => s.Members.Select(m => Alignment(m.Type)).DefaultIfEmpty(1).Max(),
    IBtfUnion u => u.Members.Select(m => Alignment(m.Type)).DefaultIfEmpty(1).Max(),
    var other => throw new InvalidOperationException($"no alignment for {other?.Kind}"),
};

// __btf_type_is_scalar_struct, kernel/bpf/verifier.c (7.0): a structure or union whose members are all integers or 32-bit enums (not enum64, which its
// btf_type_is_scalar does not count), arrays of those with at least one element, or structures and unions of the same, three deep below the outermost.
static bool IsScalarStruct(IBtfType? type, int depth)
{
    var members = type switch { IBtfStruct s => s.Members, IBtfUnion u => u.Members, _ => null };
    if (members is null)
        return false;

    foreach (var member in members)
    {
        switch (Strip(member.Type))
        {
            case IBtfStruct or IBtfUnion when depth < 3 && IsScalarStruct(Strip(member.Type), depth + 1):
            case IBtfArray { Length: > 0 } array when Strip(array.ElementType) is IBtfInt or IBtfEnum:
            case IBtfInt or IBtfEnum:
                break;
            default:
                return false;
        }
    }

    return true;
}

static bool HasConst(IBtfType? type) => type switch
{
    IBtfConst => true,
    IBtfQualifier q => HasConst(q.Target),
    IBtfTypedef t => HasConst(t.Target),
    _ => false,
};

static int Fail(string message)
{
    Console.Error.WriteLine("gen-kfuncs: " + message);
    return 1;
}

static string FindRoot(string from)
{
    for (var directory = new DirectoryInfo(from); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            return directory.FullName;
    return from;
}

// One way a structure pointer is declared: as a kernel object, or as memory of a type the caller says (and then what the documentation says of it).
sealed record Form(string Declaration, string? Generic, string? Note);
