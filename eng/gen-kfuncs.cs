// Writes src/Nbpf.Kernel.Types/Kfuncs.g.cs: a typed stub for each kernel function the pinned BTF tags as a kfunc (bpf_kfunc), with the value types their
// objects on the stack need. Every tagged function is generated, or listed here with what it needs that the compiler does not have; the generator fails on one
// that is neither. Run with the .NET 10 SDK:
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
var bytes = new MemoryStream();
using (var gzip = new GZipStream(File.OpenRead(Path.Combine(root, "eng", "vmlinux", "vmlinux-ubuntu-7.0.0-48-generic-amd64.btf.gz")), CompressionMode.Decompress))
    gzip.CopyTo(bytes);
var graph = BtfReader.Read(bytes.ToArray());

var markers = Regex.Matches(File.ReadAllText(Path.Combine(root, "src", "Nbpf.Kernel.Types", "Vmlinux.g.cs")), """\[KernelType\("(?<kernel>\w+)"\)\]\s*public (?:readonly )?struct (?<name>\w+)""")
    .ToDictionary(m => m.Groups["kernel"].Value, m => m.Groups["name"].Value);

var kfuncs = graph.Types.OfType<IBtfDeclTag>().Where(t => t.Value == "bpf_kfunc" && t.ComponentIndex == -1).Select(t => t.Target).OfType<IBtfFunc>()
    .OrderBy(f => f.Name, StringComparer.Ordinal).ToList();

// What the compiler cannot express yet, by name: the kfunc's family and what it needs.
var unsupported = new (string Pattern, string Needs)[]
{
    (@"^(scx_|hid_bpf_|bpf_qdisc_|bpf_skb_set_hash|bpf_kfunc_dst)", "a struct_ops program (#43)"),
    (@"^(tcp_|bbr_|cubictcp_|dctcp_)", "a struct_ops program: TCP congestion control (#43)"),

    (@"^bpf_session_", "kprobe session programs (#76)"),
};

// Written by hand (KfuncsByHand.cs): their signatures say less than what they take.
var byHand = new HashSet<string>
{
    "bpf_obj_new_impl", "bpf_obj_drop_impl", "bpf_percpu_obj_new_impl", "bpf_percpu_obj_drop_impl", "bpf_refcount_acquire_impl", "bpf_list_push_front_impl",
    "bpf_list_push_back_impl", "bpf_list_pop_front", "bpf_list_pop_back", "bpf_list_front", "bpf_list_back", "bpf_rbtree_add_impl", "bpf_rbtree_first", "bpf_rbtree_root",
    "bpf_rbtree_left", "bpf_rbtree_right", "bpf_rbtree_remove", "bpf_wq_set_callback", "bpf_task_work_schedule_resume", "bpf_task_work_schedule_signal", "bpf_cast_to_kern_ctx", "bpf_rdonly_cast", "bpf_stream_vprintk",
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
var opaque = new SortedDictionary<string, int>(StringComparer.Ordinal); // structures kept on the stack or in map values, by size
var skipped = new List<(string Name, string Needs)>();
var count = 0;

foreach (var function in kfuncs)
{
    if (byHand.Contains(function.Name))
        continue;
    if (unsupported.FirstOrDefault(u => Regex.IsMatch(function.Name, u.Pattern)) is { Pattern: not null } no)
    {
        skipped.Add((function.Name, no.Needs));
        continue;
    }

    var proto = function.Proto;
    var declarations = new List<string>();
    var registers = new List<string>();
    var generics = new List<(string Name, string Constraint)>();
    string? failed = null;
    var parameters = proto.Params;
    for (var i = 0; i < parameters.Count; i++)
    {
        var (name, type) = (parameters[i].Name, Strip(parameters[i].Type));
        var cName = Camel(name.Contains("__") ? name[..name.IndexOf("__", StringComparison.Ordinal)] : name);
        var index = declarations.Count;
        var next = i + 1 < parameters.Count ? parameters[i + 1].Name : "";
        var pointee = type is IBtfPtr p ? Strip(p.Pointee) : null;
        var isConst = type is IBtfPtr { Pointee: { } raw } && HasConst(raw);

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
                opaque[s.Name] = (int)s.SizeBytes;
                declarations.Add($"ref {Pascal(s.Name)} {cName}");
                break;
            case IBtfPtr when pointee is IBtfInt target && scalars.TryGetValue(((int)target.SizeBytes, target.IsSigned), out var pointed):
                declarations.Add($"ref {pointed} {cName}");
                break;
            case IBtfPtr when pointee is IBtfStruct or IBtfUnion or IBtfFwd && markers.TryGetValue(pointee!.Name, out var marker):
                declarations.Add($"KPtr<Vmlinux.{marker}> {cName}");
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
        return Fail($"{function.Name}: {failed}; give it a rule, or list it with what it needs");

    var method = Pascal(function.Name);
    var generic_ = generics.Count == 0 ? "" : $"<{string.Join(", ", generics.Select(g => g.Name))}>";
    var constraints = string.Concat(generics.Select(g => $" where {g.Name} : {g.Constraint}"));
    var memory = generics.Any(g => g.Name is "T" or "TBuffer") ? " A buffer's size is its type's." : "";
    if (proto.Params.Select(x => x.Type).Append(proto.ReturnType).Any(t => t is IBtfPtr { Pointee: IBtfTypeTag { Name: "address_space(1)" } }))
        memory += " An address in the arena is a <c>ulong</c>, which <c>Arena.Ref</c> reaches.";
    text.AppendLine($"    /// <summary>The kernel function <c>{function.Name}</c> (a kfunc); which program types may call it, and from which release, is the kernel's to say.{memory}</summary>");
    text.AppendLine($"    [KfuncStub(\"{function.Name}\", \"{string.Join(",", registers)}\")]");
    text.AppendLine($"    public static {result} {method}{generic_}({string.Join(", ", declarations)}){constraints} => throw KernelOnly.Exception();");
    text.AppendLine();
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
file.AppendLine($"/// The kernel functions programs may call (kfuncs), {count} of the {kfuncs.Count} the pinned kernel tags ({byHand.Count} more are written by hand). The loader resolves each by name in the running kernel's BTF, and says");
file.AppendLine("/// which the kernel lacks. Not here, for want of what they need:");
foreach (var group in skipped.GroupBy(s => s.Needs).OrderBy(g => g.Key, StringComparer.Ordinal))
    file.AppendLine($"/// {System.Security.SecurityElement.Escape(group.Key)}: {group.Count()}.");
file.AppendLine("/// </summary>");
file.AppendLine("public static partial class Kfuncs");
file.AppendLine("{");
file.Append(text.ToString().TrimEnd('\n'));
file.AppendLine();
file.AppendLine("}");
opaque["bpf_task_work"] = (int)((IBtfStruct)graph.Find("bpf_task_work", BtfKind.Struct)!).SizeBytes;
opaque["bpf_wq"] = (int)((IBtfStruct)graph.Find("bpf_wq", BtfKind.Struct)!).SizeBytes;
foreach (var (name, size) in opaque)
{
    var words = (size + 7) / 8;
    file.AppendLine();
    file.AppendLine($"/// <summary><c>struct {name}</c>, which only kfuncs look inside ({size} bytes).</summary>");
    file.AppendLine($"[KernelType(\"{name}\")]");
    file.AppendLine("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]");
    file.AppendLine($"public struct {Pascal(name)}");
    file.AppendLine("{");
    file.AppendLine($"    private ulong {string.Join(", ", Enumerable.Range(0, words).Select(w => "_o" + w))};");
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
Console.WriteLine($"wrote {Path.GetRelativePath(root, output)}: {count} of {kfuncs.Count} kfuncs, {opaque.Count} value types; {skipped.Count} listed as needing more");
return 0;

string Camel(string name)
{
    var parts = name.Split('_', StringSplitOptions.RemoveEmptyEntries);
    var camel = parts.Length == 0 ? "arg" : parts[0] + string.Concat(parts.Skip(1).Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
    return keywords.Contains(camel) ? "@" + camel : camel;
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
