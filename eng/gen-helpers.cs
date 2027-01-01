// Generates what comes from the kernel's UAPI headers (docs/compiler/helpers.md). Run with the .NET 10 SDK:
//
//   src/Nbpf.Core/Verifier/KernelHelpers.g.cs      every BPF helper's id, name and first kernel release: the loader and the compiler explain a refusal with it
//   src/Nbpf.Core/Verifier/MeasuredKernels.g.cs    which program types may call which helper, on the kernels probed, for the same two
//   src/Nbpf.Compiler/Helpers/HelperTable.g.cs     every helper's prototype, and which helpers change the packet
//   src/Nbpf.Compiler/Helpers/HelperStructureSizes.g.cs  the helpers that take a structure which has had more than one size, and each size's first release
//   src/Nbpf.Kernel/Bpf.g.cs                       a Bpf.* stub for each helper whose signature is only integers and the program's context
//   src/Nbpf.Kernel/KernelConstants.g.cs           the enums that are no helper's: XdpAction and TcAction (what a program returns) and MapCreateFlags (what a map is created with);
//                                                  and the numbers a packet's headers carry, EtherType and IpProto, as constants
//   src/Nbpf.Kernel/HelperFlags.g.cs               typed enums for the flags, modes and levels the helpers take (BPF_F_INGRESS, ...), with the release each value was added in
//   src/Nbpf.Kernel/Contexts.g.cs                  the program contexts that are structures of the UAPI header: every field, with offsets and releases
//   src/Nbpf.Kernel/Sockets.g.cs                   the sockets the lookup helpers and the contexts give, from the same writer
//   src/Nbpf.Kernel.Types/HelperStructs.g.cs       the layouts of the structures a program hands a helper on its stack (bpf_fib_lookup, bpf_tunnel_key, ...)
//   src/Nbpf.Compiler/Object/ContextLayouts.g.cs   the layout of each context, for the object's BTF
//
//
//   eng/fetch-uapi.sh                          once: the kernel's bpf.h at every release
//   dotnet run eng/gen-helpers.cs              rewrites the checked-in table
//   dotnet run eng/gen-helpers.cs -- --check   fails if the checked-in table is out of date
//
// Ids and names come from `enum bpf_func_id` in each release's header (three shapes: a plain enum,
// `FN(name)` in a macro, and `FN(name, id, ctx)`); the first release whose enum lists a helper is its
// minimum version. Prototypes are the doc comments of the newest header. The headers do not say which
// program types may call a helper (that is kernel code, not data); eng/gen-helper-probes.sh measures
// that on real kernels into eng/helper-probes/, which this folds in.
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.Text;
using System.Text.RegularExpressions;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
// `dotnet run file.cs` puts the build elsewhere, so find the repository from the script's own path.
root = FindRoot(Directory.GetCurrentDirectory());
var uapi = Path.Combine(root, "artifacts", "kernel-uapi");
var output = Path.Combine(root, "src", "Nbpf.Compiler", "Helpers", "HelperTable.g.cs");
var helperNames = Path.Combine(root, "src", "Nbpf.Core", "Verifier", "KernelHelpers.g.cs");
var check = args.Contains("--check");

if (!Directory.Exists(uapi))
    return Fail("no artifacts/kernel-uapi: run eng/fetch-uapi.sh first");

var releases = Directory.GetFiles(uapi, "bpf-v*.h")
    .Select(f => (Tag: Path.GetFileNameWithoutExtension(f)[4..], Path: f))
    .Select(r => (r.Tag, r.Path, Version: Version(r.Tag)))
    .OrderBy(r => r.Version)
    .ToList();
if (releases.Count < 50)
    return Fail($"only {releases.Count} headers in artifacts/kernel-uapi; run eng/fetch-uapi.sh");

// id -> (name, first release)
var helpers = new SortedDictionary<int, (string Name, (int Major, int Minor) Since)>();
foreach (var release in releases)
{
    var seen = ReadEnum(File.ReadAllText(release.Path));
    if (seen.Count == 0)
        return Fail($"no helpers found in {release.Tag}");
    foreach (var (id, name) in seen)
    {
        if (helpers.TryGetValue(id, out var known))
        {
            if (known.Name != name)
                return Fail($"helper {id} is '{known.Name}' before {release.Tag} and '{name}' in it");
        }
        else
            helpers[id] = (name, release.Version);
    }

    // Helpers are only ever appended: a release must not lose one.
    foreach (var (id, info) in helpers)
        if (info.Since.CompareTo(release.Version) <= 0 && !seen.ContainsKey(id))
            return Fail($"{release.Tag} has no helper {id} ('{info.Name}') although an earlier release did");
}

var gaps = Enumerable.Range(0, helpers.Keys.Max() + 1).Where(i => !helpers.ContainsKey(i)).ToList();
if (gaps.Count > 0)
    return Fail($"ids {string.Join(", ", gaps)} are missing");

// Prototypes: from the newest header's doc comments.
var newest = releases[^1];
// A helper overloaded by program type is documented once for each (bpf_sk_assign, bpf_get_socket_cookie): a stub is written for every one. What says one thing
// of a helper (the table, which enum its flags are) reads the first.
var forms = ReadPrototypes(File.ReadAllText(newest.Path), helpers.Values.Select(h => h.Name).ToHashSet());
var prototypes = forms.ToDictionary(f => f.Key, f => (f.Value[0].ReturnType, f.Value[0].Parameters));
var missing = helpers.Where(h => h.Key != 0 && !prototypes.ContainsKey(h.Value.Name)).Select(h => h.Value.Name).ToList();
if (missing.Count > 0)
    return Fail($"no prototype in {newest.Tag} for: {string.Join(", ", missing)}");

var text = new StringBuilder();
text.AppendLine("// <auto-generated>");
text.AppendLine($"// By eng/gen-helpers.cs from the kernel's include/uapi/linux/bpf.h at {releases[0].Tag} to {newest.Tag} ({releases.Count} releases).");
text.AppendLine("// Do not edit; rerun the generator. Ids and first releases are read from `enum bpf_func_id`; prototypes are");
text.AppendLine($"// the doc comments of {newest.Tag}. The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
text.AppendLine("// </auto-generated>");
text.AppendLine("namespace Nbpf.Compiler.Helpers;");
text.AppendLine();
text.AppendLine("internal static partial class HelperTable");
text.AppendLine("{");
text.AppendLine("    /// <summary>Every helper, indexed by id minus one. Its name and first release are <c>Nbpf.Core</c>'s (<c>KernelHelpers.g.cs</c>).</summary>");
text.AppendLine("    internal static readonly HelperInfo[] All =");
text.AppendLine("    [");
foreach (var (id, info) in helpers.Where(h => h.Key != 0))
{
    var (returnType, parameters) = prototypes[info.Name];
    var others = forms[info.Name].Skip(1).Select(form => $"[{string.Join(", ", form.Parameters.Select(Quote))}]").ToList();
    var also = others.Count == 0 ? "" : $" with {{ OtherForms = [{string.Join(", ", others)}] }}";
    text.Append($"        Of({id}, {Quote(returnType)}, [{string.Join(", ", parameters.Select(Quote))}]){also}, // {info.Name}\n");
}
text.AppendLine("    ];");
text.AppendLine();
// Which helpers move or change the packet, so that the compiler forgets what it had proved about the packet at a call. The headers say so in most of those helpers'
// own comments. The kernel's own list is bpf_helper_changes_pkt_data() in net/core/filter.c: compare the two when the newest header moves on.
var movers = ReadPacketMovers(File.ReadAllText(newest.Path), helpers.Values.Select(h => h.Name).ToHashSet());
if (movers.Count < 15 || !movers.Contains("xdp_adjust_head") || !movers.Contains("skb_pull_data"))
    return Fail($"found {movers.Count} helpers that change the packet: the reading of the header is wrong");
// What the kernel's list has and no comment says: these helpers' descriptions lack the warning, and a tail-called program could call any of the others.
foreach (var unsaid in new[] { "msg_pop_data", "msg_push_data", "store_hdr_opt", "tail_call" })
{
    if (!helpers.Values.Any(h => h.Name == unsaid))
        return Fail($"'{unsaid}' is listed as changing the packet and is no helper");
    if (!movers.Add(unsaid))
        return Fail($"the header now says that {unsaid} changes the packet: take it off the generator's list");
}
text.AppendLine("    /// <summary>The helpers that change the packet (the kernel's <c>bpf_helper_changes_pkt_data</c>), so that every packet pointer taken before a call to one is invalid after it.</summary>");
text.AppendLine($"    internal static readonly IReadOnlySet<string> ChangesPacket = new HashSet<string> {{ {string.Join(", ", movers.Order(StringComparer.Ordinal).Select(m => Quote("bpf_" + m)))} }};");
text.AppendLine("}");

// What the loader needs of a helper too, to explain a refusal: its name and first release.
var table = new StringBuilder();
table.AppendLine("// <auto-generated>");
table.AppendLine($"// By eng/gen-helpers.cs from the kernel's include/uapi/linux/bpf.h at {releases[0].Tag} to {newest.Tag} ({releases.Count} releases).");
table.AppendLine("// Do not edit; rerun the generator. Ids and first releases are read from `enum bpf_func_id`. The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
table.AppendLine("// </auto-generated>");
table.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
table.AppendLine("namespace Nbpf.Core.Verifier;");
table.AppendLine();
table.AppendLine("internal static partial class KernelHelpers");
table.AppendLine("{");
table.AppendLine("    /// <summary>The newest release the table was built from.</summary>");
table.AppendLine($"    internal static readonly Version NewestRelease = new({newest.Version.Major}, {newest.Version.Minor});");
table.AppendLine();
table.AppendLine("    /// <summary>Every helper, indexed by id minus one.</summary>");
table.AppendLine("    internal static readonly KernelHelper[] All =");
table.AppendLine("    [");
foreach (var (id, info) in helpers.Where(h => h.Key != 0))
    table.Append($"        new({id}, \"{info.Name}\", new({info.Since.Major}, {info.Since.Minor})),\n");
table.AppendLine("    ];");
table.AppendLine("}");

// The probe files: one per kernel, `Type: 1-3,5,7-9` per program type.
var probeDirectory = Path.Combine(root, "eng", "helper-probes");
var probeFiles = Directory.Exists(probeDirectory) ? Directory.GetFiles(probeDirectory, "*.txt").Order().ToList() : [];
var programs = new StringBuilder();
programs.AppendLine("// <auto-generated>");
programs.AppendLine("// By eng/gen-helpers.cs from eng/helper-probes/*.txt: for each kernel probed, the helper ids that loaded as each program type.");
programs.AppendLine("// Do not edit; rerun eng/gen-helper-probes.sh on a kernel and then the generator.");
programs.AppendLine("// </auto-generated>");
programs.AppendLine("namespace Nbpf.Core.Verifier;");
programs.AppendLine();
programs.AppendLine("internal static partial class KernelHelpers");
programs.AppendLine("{");
programs.AppendLine("    /// <summary>The kernels whose helper availability was measured, oldest first.</summary>");
programs.AppendLine("    internal static readonly IReadOnlyList<MeasuredKernel> Measured =");
programs.AppendLine("    [");
foreach (var file in probeFiles.OrderBy(f => Version("v" + Path.GetFileNameWithoutExtension(f))))
{
    var release = Path.GetFileNameWithoutExtension(file);
    var version = Version("v" + release);
    var body = File.ReadAllText(file);
    programs.AppendLine($"        MeasuredKernel.Parse(\"{release}\", new({version.Major}, {version.Minor}), \"\"\"");
    foreach (var line in body.TrimEnd('\n').Split('\n'))
        programs.AppendLine("            " + line);
    programs.AppendLine("            \"\"\"u8),");
}
programs.AppendLine("    ];");
programs.AppendLine("}");

// The flags, modes and levels of the helpers: the headers put each in an enum under a comment that names the helpers it is for ("BPF_FUNC_skb_store_bytes flags.",
// "Mode for BPF_FUNC_skb_adjust_room helper."), so the enum belongs to the `flags` (or `mode`, or `level`) parameter of those helpers.
var flagGroups = new List<FlagEnum>();           // one per distinct enum, in header order
var flagFirstSeen = new Dictionary<string, (int Major, int Minor)>();
// A flag was a `#define` before it was an enum member (BPF_ANY is from Linux 3.18, an enum member from 5.7), so the release is the first that defines the name either way.
var newestText = File.ReadAllText(releases[^1].Path);
// The enums that belong to no helper: found by their C name or by the comment above them. Each is (C# name, what it is, the enum, [Flags] or not, the integer it is).
var standalone = new List<(string Name, string Summary, FlagEnum Enum, bool Flags, string Underlying)>();
var xdpAction = ReadNamedEnum(newestText, "xdp_action");
if (xdpAction is null)
    return Fail("no `enum xdp_action` in " + releases[^1].Tag);
standalone.Add(("XdpAction", "What an XDP program returns (<c>enum xdp_action</c>): what the kernel does with the packet.", xdpAction, false, "int"));
var skAction = ReadNamedEnum(newestText, "sk_action");
if (skAction is null)
    return Fail("no `enum sk_action` in " + releases[^1].Tag);
standalone.Add(("SkAction", "What an <c>sk_lookup</c>, <c>sk_reuseport</c>, <c>sk_msg</c> or <c>sk_skb</c> verdict program returns (<c>enum sk_action</c>).", skAction, false, "int"));
var mapCreate = ReadCommentedEnum(newestText, "flags for BPF_MAP_CREATE command");
if (mapCreate is null)
    return Fail("no enum under the comment `flags for BPF_MAP_CREATE command` in " + releases[^1].Tag);
// What a traffic control program returns: macros of pkt_cls.h (TC_ACT_UNSPEC is (-1), the rest small numbers).
var pktCls = Path.Combine(uapi, $"pkt_cls-{releases[^1].Tag}.h");
if (!File.Exists(pktCls))
    return Fail($"no {Path.GetFileName(pktCls)} in artifacts/kernel-uapi: run eng/fetch-uapi.sh");
var tcAction = ReadMacroEnum(File.ReadAllText(pktCls), "TC_ACT_");
if (tcAction.Members.Count < 9)
    return Fail("TC_ACT_* macros not found in " + Path.GetFileName(pktCls));
standalone.Add(("TcAction", "What a traffic control program returns (the <c>TC_ACT_*</c> values of <c>linux/pkt_cls.h</c>): what the kernel does with the packet next.", tcAction, false, "int"));
// What a netkit program returns: an enum of if_link.h (NETKIT_NEXT is -1).
var ifLink = Path.Combine(uapi, $"if_link-{releases[^1].Tag}.h");
if (!File.Exists(ifLink))
    return Fail($"no {Path.GetFileName(ifLink)} in artifacts/kernel-uapi: run eng/fetch-uapi.sh");
var netkitAction = ReadNamedEnum(File.ReadAllText(ifLink), "netkit_action");
if (netkitAction is null || netkitAction.Members.Count < 4)
    return Fail("no `enum netkit_action` in " + Path.GetFileName(ifLink));
standalone.Add(("NetkitAction", "What a netkit program returns (<c>enum netkit_action</c> of <c>linux/if_link.h</c>): what the kernel does with the packet next.", netkitAction, false, "int"));
standalone.Add(("MapCreateFlags", "What a map is created with (the kernel's <c>BPF_F_NO_PREALLOC</c> and the rest of the flags of <c>BPF_MAP_CREATE</c>); a program asks for them with <c>[MapFlags]</c> on the map.", mapCreate, true, "uint"));

// What the other program types return and are told: enums of bpf.h, found by name, by the comment above them or by their first member.
foreach (var (name, summary, found, flags, underlying) in new (string, string, FlagEnum?, bool, string)[]
{
    ("BpfRetCode", "What a lightweight tunnel or flow dissector program returns (<c>enum bpf_ret_code</c>).", ReadNamedEnum(newestText, "bpf_ret_code"), false, "int"),
    ("SockOpsOp", "The event a <c>sockops</c> program is run for, <c>SockOpsContext.Op</c> (the <c>BPF_SOCK_OPS_*</c> operators).", ReadCommentedEnum(newestText, "List of known BPF sock_ops operators"), false, "uint"),
    ("SockOpsCbFlags", "The callbacks a <c>sockops</c> program asks for on a connection, the flags of <c>Bpf.SockOpsCbFlagsSet</c>.", ReadCommentedEnum(newestText, "Definitions for bpf_sock_ops_cb_flags"), true, "int"),
    ("TcpState", "The states of a TCP connection, as <c>SockOpsContext.Args</c> gives them to a <c>StateCb</c> event.", ReadCommentedEnum(newestText, "List of TCP states"), false, "uint"),
    ("DeviceAccess", "What is asked of a device node: the high 16 bits of <c>CgroupDevContext.AccessType</c>.", ReadEnumWith(newestText, "BPF_DEVCG_ACC_MKNOD"), true, "uint"),
    ("DeviceType", "The kind of a device node: the low 16 bits of <c>CgroupDevContext.AccessType</c>.", ReadEnumWith(newestText, "BPF_DEVCG_DEV_BLOCK"), false, "uint"),
    ("FibLookupFlags", "The flags of <c>Bpf.FibLookup</c> (the <c>BPF_FIB_LOOKUP_*</c> values).", ReadEnumWith(newestText, "BPF_FIB_LOOKUP_DIRECT"), true, "uint"),
    ("FibLookupResult", "What <c>Bpf.FibLookup</c> answers when it does not fail with a negative errno (the <c>BPF_FIB_LKUP_RET_*</c> values).", ReadEnumWith(newestText, "BPF_FIB_LKUP_RET_SUCCESS"), false, "int"),
})
{
    if (found is null)
        return Fail($"the enum of {name} is not found in {releases[^1].Tag}");
    standalone.Add((name, summary, found, flags, underlying));
}
// What a netfilter program returns, and what an infrared decoder reads: macros of netfilter.h and lirc.h.
var netfilter = Path.Combine(uapi, $"netfilter-{releases[^1].Tag}.h");
var lirc = Path.Combine(uapi, $"lirc-{releases[^1].Tag}.h");
if (!File.Exists(netfilter) || !File.Exists(lirc))
    return Fail("no netfilter.h or lirc.h in artifacts/kernel-uapi: run eng/fetch-uapi.sh");
var verdicts = ReadMacroEnum(File.ReadAllText(netfilter), "NF_(?!VERDICT_)");
var lircModes = new FlagEnum("", "value", [], ReadNumbers(File.ReadAllText(lirc), "LIRC_MODE2_").Select(n => (n.Name, n.Value)).ToList(), 0);
if (verdicts.Members.Count < 6 || lircModes.Members.Count < 5)
    return Fail("NF_* or LIRC_MODE2_* macros not found");
standalone.Add(("NfVerdict", "What a netfilter program returns (the <c>NF_*</c> verdicts of <c>linux/netfilter.h</c>); the kernel lets a BPF program drop or accept.", verdicts, false, "int"));
standalone.Add(("LircMode2", "The kind of an infrared sample, its high byte (the <c>LIRC_MODE2_*</c> values of <c>linux/lirc.h</c>); <c>Mask</c> takes it from a sample and the rest is its length in microseconds.", lircModes, false, "uint"));
// What helper parameters take that the headers tie to no helper in words, or define in a header of their own: the parameters are given these types below.
var seg6Local = Path.Combine(uapi, $"seg6_local-{releases[^1].Tag}.h");
if (!File.Exists(seg6Local))
    return Fail($"no {Path.GetFileName(seg6Local)} in artifacts/kernel-uapi: run eng/fetch-uapi.sh");
var rcProtocol = ReadNamedEnum(File.ReadAllText(lirc), "rc_proto");
rcProtocol?.Members.RemoveAll(m => m.Name.EndsWith("_MAX", StringComparison.Ordinal));
foreach (var (name, summary, found, flags, underlying) in new (string, string, FlagEnum?, bool, string)[]
{
    ("LwtEncapMode", "The header <c>Bpf.LwtPushEncap</c> pushes (<c>enum bpf_lwt_encap_mode</c>).", ReadNamedEnum(newestText, "bpf_lwt_encap_mode"), false, "uint"),
    ("LoadHdrOptFlags", "The flags of <c>Bpf.LoadHdrOpt</c>.", ReadEnumWith(newestText, "BPF_LOAD_HDR_OPT_TCP_SYN"), true, "ulong"),
    ("Seg6LocalAction", "The SRv6 behaviour <c>Bpf.LwtSeg6Action</c> applies (the <c>SEG6_LOCAL_ACTION_*</c> values of <c>linux/seg6_local.h</c>); the kernel's helper takes <c>EndX</c>, <c>EndT</c>, <c>EndDt6</c>, <c>EndB6</c> and <c>EndB6Encap</c>.", ReadEnumWith(File.ReadAllText(seg6Local), "SEG6_LOCAL_ACTION_END_BPF"), false, "uint"),
    ("RcProtocol", "The protocol of a remote control's key, as <c>Bpf.RcKeydown</c> reports it (<c>enum rc_proto</c> of <c>linux/lirc.h</c>).", rcProtocol, false, "uint"),
})
{
    if (found is null || found.Members.Count == 0)
        return Fail($"the enum of {name} is not found in {releases[^1].Tag}");
    standalone.Add((name, summary, found, flags, underlying));
}

// The numbers in a packet's headers: the EtherTypes of linux/if_ether.h and the IP protocols of linux/in.h and in6.h. Constants and not enums, so that one
// compares with the field of a header (`eth.HProto == EtherType.Ip`, `ip.Protocol == IpProto.Tcp`) with no cast.
var numberHeaders = new (string Header, string Class)[] { ("if_ether", "EtherType"), ("in", "IpProto"), ("in6", "IpProto") };
var numbers = new (string Name, string Prefix, string Type, string Summary)[]
{
    ("EtherType", "ETH_P_", "ushort", "The protocol an Ethernet frame carries (the <c>ETH_P_*</c> values of <c>linux/if_ether.h</c>), in host order, as <c>Ethhdr.HProto</c> reads it."),
    ("IpProto", "IPPROTO_", "int", "IP protocol numbers (the <c>IPPROTO_*</c> values of <c>linux/in.h</c> and <c>linux/in6.h</c>), as <c>Iphdr.Protocol</c> and <c>Ipv6hdr.Nexthdr</c> hold them."),
    ("SockOptLevel", "SOL_", "int", "The level of <c>Bpf.Setsockopt</c> and <c>Bpf.Getsockopt</c> that is no protocol (<c>SOL_SOCKET</c> of <c>asm-generic/socket.h</c>); a protocol's level is its number, <see cref=\"IpProto.Tcp\"/> and the others."),
    ("SocketOption", "SO_", "int", "The options of <see cref=\"SockOptLevel.Socket\"/> (the <c>SO_*</c> values of <c>asm-generic/socket.h</c>). A helper takes only some of them: see its documentation."),
    ("TcpSocketOption", "TCP_", "int", "The options of <see cref=\"IpProto.Tcp\"/> (the <c>TCP_*</c> options of <c>linux/tcp.h</c>, and the <c>TCP_BPF_*</c> ones of <c>linux/bpf.h</c> that only the helpers know)."),
    ("IpSocketOption", "IP_", "int", "The options of <see cref=\"IpProto.Ip\"/> (the <c>IP_*</c> options of <c>linux/in.h</c>)."),
    ("Ipv6SocketOption", "IPV6_", "int", "The options of <see cref=\"IpProto.Ipv6\"/> (the <c>IPV6_*</c> options of <c>linux/in6.h</c>)."),
};
var numberMembers = numbers.ToDictionary(n => n.Name, _ => new List<(string Name, ulong Value, string Comment)>());
foreach (var (header, className) in numberHeaders)
{
    var newestHeader = Path.Combine(uapi, $"{header}-{releases[^1].Tag}.h");
    if (!File.Exists(newestHeader))
        return Fail($"no {Path.GetFileName(newestHeader)} in artifacts/kernel-uapi: run eng/fetch-uapi.sh");
    var prefix = numbers.Single(n => n.Name == className).Prefix;
    foreach (var found in ReadNumbers(File.ReadAllText(newestHeader), prefix))
        if (!numberMembers[className].Any(m => m.Name == found.Name))
            numberMembers[className].Add(found);
    foreach (var release in releases)
    {
        var at = Path.Combine(uapi, $"{header}-{release.Tag}.h");
        if (File.Exists(at))
            foreach (Match d in Regex.Matches(File.ReadAllText(at), $@"^(?:#define\s+|[ \t]*)(?<n>{prefix}[A-Z0-9_]+)\b", RegexOptions.Multiline))
                flagFirstSeen.TryAdd(d.Groups["n"].Value, release.Version);
    }
}
if (numberMembers["EtherType"].Count < 50 || numberMembers["IpProto"].Count < 25)
    return Fail($"found {numberMembers["EtherType"].Count} EtherTypes and {numberMembers["IpProto"].Count} IP protocols: the reading of the headers is wrong");

// The levels and options of the socket option helpers, constants too: one passes where the helper takes a number, and compares with SockoptContext.Level and Optname.
// A header defines options' values under the same prefix, so what is read starts and ends where its block of options does, without the named groups of values.
var socketNumbers = new (string Class, string Header, string Prefix, string? From, string? Until, string[] Values)[]
{
    ("SockOptLevel", "socket", "SOL_", null, null, []),
    ("SocketOption", "socket", "SO_", null, null, []),
    ("SocketOption", "bpf", "SK_BPF_CB_", null, null, ["SK_BPF_CB_TX_", "SK_BPF_CB_MASK"]),
    ("TcpSocketOption", "tcp", "TCP_", "/* TCP socket options */", "#define TCP_REPAIR_ON", []),
    ("TcpSocketOption", "bpf", "TCP_BPF_", null, null, []),
    ("IpSocketOption", "in", "IP_", "#define IP_TOS", null, ["IP_PMTUDISC_", "IP_DEFAULT_"]),
    ("Ipv6SocketOption", "in6", "IPV6_", "#define IPV6_ADDRFORM", null, ["IPV6_PMTUDISC_", "IPV6_PREFER_SRC_"]),
};
foreach (var (className, header, prefix, from, until, values) in socketNumbers)
{
    string At(string tag) => Path.Combine(uapi, $"{header}-{tag}.h");
    if (!File.Exists(At(releases[^1].Tag)))
        return Fail($"no {Path.GetFileName(At(releases[^1].Tag))} in artifacts/kernel-uapi: run eng/fetch-uapi.sh");
    var body = File.ReadAllText(At(releases[^1].Tag));
    if (from is not null)
    {
        var start = body.IndexOf(from, StringComparison.Ordinal);
        if (start < 0)
            return Fail($"{header}.h has no '{from}' to read the options of {className} from");
        body = body[start..];
    }
    if (until is not null)
    {
        var end = body.IndexOf(until, StringComparison.Ordinal);
        if (end < 0)
            return Fail($"{header}.h has no '{until}' to end the options of {className} at");
        body = body[..end];
    }

    foreach (var found in ReadNumbers(body, prefix, maxIsAName: true))
        if (!values.Any(v => found.Name.StartsWith(v, StringComparison.Ordinal)) && !numberMembers[className].Any(m => m.Name == found.Name))
            numberMembers[className].Add(found);
    foreach (var release in releases)
        if (File.Exists(At(release.Tag)))
            foreach (Match d in Regex.Matches(File.ReadAllText(At(release.Tag)), $@"^(?:#define\s+|[ \t]*)(?<n>{prefix}[A-Z0-9_]+)\b", RegexOptions.Multiline))
                flagFirstSeen.TryAdd(d.Groups["n"].Value, release.Version);
}
foreach (var (className, member) in new[] { ("SockOptLevel", "SOL_SOCKET"), ("SocketOption", "SO_PRIORITY"), ("TcpSocketOption", "TCP_NODELAY"), ("TcpSocketOption", "TCP_BPF_IW"), ("IpSocketOption", "IP_TOS"), ("Ipv6SocketOption", "IPV6_TCLASS") })
    if (!numberMembers[className].Any(m => m.Name == member))
        return Fail($"{className} has no {member}: the reading of the headers is wrong");

var flagNames = ReadHelperEnums(newestText, helpers.Values.Select(h => h.Name).ToHashSet()).SelectMany(e => e.Members.Select(m => m.Name))
    .Concat(standalone.SelectMany(s => s.Enum.Members.Select(m => m.Name))).ToHashSet();
foreach (var release in releases)
{
    var pktClsPath = Path.Combine(uapi, $"pkt_cls-{release.Tag}.h");
    if (File.Exists(pktClsPath))
        foreach (Match d in Regex.Matches(File.ReadAllText(pktClsPath), @"^#define\s+(?<n>TC_ACT_[A-Z0-9_]+)\b", RegexOptions.Multiline))
            if (flagNames.Contains(d.Groups["n"].Value))
                flagFirstSeen.TryAdd(d.Groups["n"].Value, release.Version);
}
foreach (var release in releases)
{
    var ifLinkPath = Path.Combine(uapi, $"if_link-{release.Tag}.h");
    if (File.Exists(ifLinkPath))
        foreach (Match d in Regex.Matches(File.ReadAllText(ifLinkPath), @"^[ \t]*(?<n>NETKIT_[A-Z0-9_]+)\b", RegexOptions.Multiline))
            if (flagNames.Contains(d.Groups["n"].Value))
                flagFirstSeen.TryAdd(d.Groups["n"].Value, release.Version);
}
foreach (var release in releases)
    foreach (var (header, prefix) in new[] { ("netfilter", "NF_"), ("lirc", "LIRC_") })
    {
        var at = Path.Combine(uapi, $"{header}-{release.Tag}.h");
        if (File.Exists(at))
            foreach (Match d in Regex.Matches(File.ReadAllText(at), $@"^#define\s+(?<n>{prefix}[A-Z0-9_]+)\b", RegexOptions.Multiline))
                if (flagNames.Contains(d.Groups["n"].Value))
                    flagFirstSeen.TryAdd(d.Groups["n"].Value, release.Version);
    }
foreach (var release in releases)
    foreach (var (header, prefix) in new[] { ("lirc", "RC_PROTO_"), ("seg6_local", "SEG6_LOCAL_ACTION_") })
    {
        var at = Path.Combine(uapi, $"{header}-{release.Tag}.h");
        if (File.Exists(at))
            foreach (Match d in Regex.Matches(File.ReadAllText(at), $@"^[ \t]*(?<n>{prefix}[A-Z0-9_]+)\b", RegexOptions.Multiline))
                if (flagNames.Contains(d.Groups["n"].Value))
                    flagFirstSeen.TryAdd(d.Groups["n"].Value, release.Version);
    }
foreach (var release in releases)
    foreach (Match d in Regex.Matches(File.ReadAllText(release.Path), @"^(?:#define\s+|\s*)(?<n>(?:BPF|BTF|XDP|SK)_[A-Z0-9_]+)\b(?=\s*(?:=|,|\s|$))", RegexOptions.Multiline))
        if (flagNames.Contains(d.Groups["n"].Value))
            flagFirstSeen.TryAdd(d.Groups["n"].Value, release.Version);
// A header names the helpers an enum is for, and names fewer of them over time (clone_redirect's flags became "bpf_redirect and bpf_redirect_map's"):
// an enum of the newest header belongs to every helper any release named for it.
var everNamed = new Dictionary<(string Parameter, string First), HashSet<string>>();
foreach (var release in releases)
    foreach (var e in ReadHelperEnums(File.ReadAllText(release.Path), helpers.Values.Select(h => h.Name).ToHashSet()))
    {
        var key = (e.Parameter, e.Members[0].Name);
        if (!everNamed.TryGetValue(key, out var names))
            everNamed[key] = names = [];
        names.UnionWith(e.Helpers);
    }
foreach (var e in ReadHelperEnums(File.ReadAllText(newest.Path), helpers.Values.Select(h => h.Name).ToHashSet()))
{
    foreach (var name in everNamed[(e.Parameter, e.Members[0].Name)])
        if (!e.Helpers.Contains(name))
            e.Helpers.Add(name);
    flagGroups.Add(e);
}

// (helper, parameter) -> the enum for it. A helper named by two enums for one parameter (l4_csum_replace has two flags enums) gets the members of both.
var flagByParameter = new Dictionary<(string Helper, string Parameter), FlagEnum>();
foreach (var e in flagGroups)
    foreach (var helper in e.Helpers.Where(h => prototypes.TryGetValue(h, out var proto) && proto.Parameters.Any(p => ParameterName(p) == e.Parameter)))
    {
        var key = (helper, e.Parameter);
        flagByParameter[key] = flagByParameter.TryGetValue(key, out var existing) ? existing.Merge(e) : e;
    }

// An enum type is named for the helper's first appearance, so the same members are one type however many helpers share them.
var spelledTypes = new Dictionary<string, string> { ["MapUpdateElemFlags"] = "MapUpdateFlags" };
var flagTypes = new Dictionary<string, FlagEnum>();  // C# name -> enum
var flagTypeOf = new Dictionary<(string Helper, string Parameter), string>();
foreach (var (key, e) in flagByParameter.OrderBy(k => k.Value.Order).ThenBy(k => k.Key.Helper))
{
    var signature = string.Join(",", e.Members.Select(m => $"{m.Name}={m.Value}"));
    var existing = flagTypes.FirstOrDefault(t => string.Join(",", t.Value.Members.Select(m => $"{m.Name}={m.Value}")) == signature && t.Value.Parameter == e.Parameter);
    if (existing.Key is not null)
    {
        flagTypeOf[key] = existing.Key;
        continue;
    }

    var derived = e.TypeName(key.Helper, flagByParameter.Where(k => ReferenceEquals(k.Value, e) || k.Value.Members[0].Name == e.Members[0].Name && k.Key.Parameter == e.Parameter).Select(k => k.Key.Helper).ToList());
    var name = spelledTypes.GetValueOrDefault(derived, derived);
    if (flagTypes.ContainsKey(name))
        return Fail($"two different enums would both be named {name}; name one in the generator");
    flagTypes[name] = e;
    flagTypeOf[key] = name;
}

// Bpf.* stubs. A helper of integers (and the program's context) is one C# method with the same arguments. One that takes memory, a map or a kernel object has a method
// whose [HelperStub] says which C# argument, or the size of which, fills each register: a buffer and its size are one `ref T` or `in T`. Every helper is generated here, or
// listed as written by hand or covered by a member of the surface; the generator fails on a helper that is none of these.
var scalars = new Dictionary<string, string>
{
    ["u8"] = "byte", ["u16"] = "ushort", ["u32"] = "uint", ["u64"] = "ulong",
    ["s8"] = "sbyte", ["s16"] = "short", ["s32"] = "int", ["s64"] = "long",
    ["int"] = "int", ["long"] = "long", ["unsigned long"] = "ulong", ["size_t"] = "ulong",
    ["__be16"] = "ushort", ["__be32"] = "uint", ["__wsum"] = "uint",
};
var keywords = new HashSet<string> { "lock", "event", "params", "ref", "out", "in", "object", "string", "base", "checked", "fixed", "operator" };

var byHand = new Dictionary<string, string>
{
    ["get_current_comm"] = "Bpf.GetCurrentComm", ["skb_load_bytes"] = "Bpf.SkbLoadBytes", ["csum_diff"] = "Bpf.CsumDiff",
    ["map_lookup_elem"] = "the maps' Lookup", ["map_update_elem"] = "the maps' Update", ["map_delete_elem"] = "the maps' Delete",
    ["map_push_elem"] = "QueueMap and StackMap", ["map_pop_elem"] = "QueueMap and StackMap", ["map_peek_elem"] = "QueueMap and StackMap",
    ["ringbuf_output"] = "RingBuffer", ["ringbuf_reserve"] = "RingBuffer", ["ringbuf_submit"] = "RingBuffer", ["ringbuf_discard"] = "RingBuffer",
    ["tail_call"] = "ProgramArray.TailCall",
    ["kptr_xchg"] = "Bpf.KptrXchg", ["per_cpu_ptr"] = "Bpf.PerCpuPtr", ["this_cpu_ptr"] = "Bpf.ThisCpuPtr",
    ["timer_init"] = "the maps' InitTimer", ["timer_set_callback"] = "the maps' SetTimerCallback",
    ["snprintf_btf"] = "Vmlinux.SnprintfBtf", ["seq_printf"] = "Bpf.SeqPrintf", ["seq_printf_btf"] = "Vmlinux.SeqPrintfBtf",
    ["loop"] = "Bpf.Loop", ["for_each_map_elem"] = "the maps' ForEach", ["find_vma"] = "Vmlinux.FindVma",
    ["trace_printk"] = "Bpf.TracePrintk", ["trace_vprintk"] = "Bpf.TracePrintk", ["snprintf"] = "Bpf.Snprintf", ["strncmp"] = "Bpf.Strncmp",
    ["map_lookup_percpu_elem"] = "the per-CPU maps' LookupOnCpu", ["ringbuf_query"] = "RingBuffer.Query",
    ["perf_event_output"] = "PerfEventArray.Output", ["skb_output"] = "PerfEventArray.SkbOutput", ["xdp_output"] = "PerfEventArray.XdpOutput",
    ["perf_event_read"] = "PerfEventArray.Read", ["perf_event_read_value"] = "PerfEventArray.ReadValue", ["get_stackid"] = "StackTraceMap.GetStackId",
    ["current_task_under_cgroup"] = "CgroupArray.CurrentTaskUnderCgroup", ["skb_under_cgroup"] = "CgroupArray.SkbUnderCgroup", ["redirect_map"] = "the redirect maps' Redirect",
    ["sk_storage_get"] = "SkStorage", ["sk_storage_delete"] = "SkStorage.Delete", ["inode_storage_get"] = "InodeStorage", ["inode_storage_delete"] = "InodeStorage.Delete",
    ["task_storage_get"] = "TaskStorage", ["task_storage_delete"] = "TaskStorage.Delete", ["cgrp_storage_get"] = "CgrpStorage", ["cgrp_storage_delete"] = "CgrpStorage.Delete",
    ["get_local_storage"] = "CgroupStorage.Get and PerCpuCgroupStorage.Get", ["user_ringbuf_drain"] = "UserRingBuffer.Drain",
    ["sk_redirect_map"] = "SockMap.Redirect", ["sk_redirect_hash"] = "SockHash.Redirect", ["msg_redirect_map"] = "SockMap.Redirect", ["msg_redirect_hash"] = "SockHash.Redirect",
    ["sock_map_update"] = "SockMap.Update", ["sock_hash_update"] = "SockHash.Update", ["sk_select_reuseport"] = "ReusePortSockArray.Select",
};


// Where the prototype does not say enough, the role of each parameter ("" is what the prototype says): ctx any context; skb; in/buf a buffer read/written whose size is the
// next parameter (size); ref a structure of a fixed size; addr an address in user or kernel memory; sock a pointer to a socket of the kernel; perf a perf event program's
// context; seq where an iterator writes. Entries are added, not indexed, so that a helper listed twice stops the generator.
var roles = new Dictionary<string, string[]>
{
    { "skb_load_bytes_relative", ["skb", "", "buf", "size", ""] },
    { "skb_set_tunnel_key", ["", "in", "size", ""] },
    { "skb_set_tunnel_opt", ["", "in", "size"] },
    { "bind", ["", "in", "size"] },
    { "setsockopt", ["ctx", "", "", "in", "size"] },
    { "getsockopt", ["ctx", "", "", "buf", "size"] },
    { "lwt_push_encap", ["", "", "in", "size"] },
    { "lwt_seg6_action", ["", "", "in", "size"] },
    { "tcp_send_ack", ["sock", ""] },
    { "xdp_store_bytes", ["", "", "in", "size"] },
    { "probe_write_user", ["addr", "in", "size"] },
    { "redirect_neigh", ["", "in", "size", ""] },
    { "tcp_raw_gen_syncookie_ipv4", ["ref", "buf", "size"] },
    { "tcp_raw_gen_syncookie_ipv6", ["ref", "buf", "size"] },
    { "dynptr_from_mem", ["buf", "size", "", "dynptr"] },
    { "ringbuf_reserve_dynptr", ["ringbuf", "", "", "dynptr"] },
    { "ringbuf_submit_dynptr", ["dynptr", ""] },
    { "ringbuf_discard_dynptr", ["dynptr", ""] },
    { "dynptr_read", ["buf", "size", "dynptr", "", ""] },
    { "dynptr_write", ["dynptr", "", "in", "size", ""] },
    { "dynptr_data", ["dynptr", "", "result-size"] },
    { "spin_lock", ["lock"] }, { "spin_unlock", ["lock"] }, { "timer_start", ["timer", "", ""] }, { "timer_cancel", ["timer"] },
    { "sk_lookup_tcp", ["", "in", "size", "", ""] }, { "sk_lookup_udp", ["", "in", "size", "", ""] }, { "skc_lookup_tcp", ["", "in", "size", "", ""] },
    { "sk_release", ["socket"] }, { "sk_fullsock", ["socket"] }, { "tcp_sock", ["socket"] }, { "get_listener_sock", ["socket"] }, { "sk_assign", ["", "socket", ""] },
    { "tcp_check_syncookie", ["socket", "in", "size", "in", "size"] }, { "tcp_gen_syncookie", ["socket", "in", "size", "in", "size"] },
    { "perf_prog_read_value", ["perf", "buf", "size"] },
    { "read_branch_records", ["perf", "buf", "size", ""] },
    { "seq_write", ["seq", "in", "size"] },
    { "bprm_opts_set", ["kptr", ""] },
    { "ima_inode_hash", ["kptr", "buf", "size"] },
    { "ima_file_hash", ["kptr", "buf", "size"] },
};
// The structures the kernel's prototypes name a program's context by, and the context's C# type.
var contextParameters = new Dictionary<string, string>
{
    ["sk_msg_buff"] = "SkMsgContext", ["bpf_sock_ops"] = "SockOpsContext", ["bpf_sock_addr"] = "SockAddrContext", ["bpf_sysctl"] = "SysctlContext",
    ["bpf_sk_lookup"] = "SkLookupContext",
};
var returns = new Dictionary<string, string> { ["task_pt_regs"] = "struct pt_regs *" };

// The structures of the UAPI header that a program is handed a pointer to: the contexts of the program types, the flow dissector's keys and the two sockets the
// lookup helpers and the contexts give. Every field of each is generated, by one writer: its offset, which the kernel rewrites accesses at, and the first release
// that has it. A pointer to a socket or to the flow keys is typed; a pair of data pointers is some bytes (a cursor and the pointers).
//
// Writes lists the fields some program type may write, which get setters; the verifier still decides for each program type and attach type. The headers do not say
// this in a form to generate from: the lists are what the kernel's *_is_valid_access functions allow (net/core/filter.c and kernel/bpf/cgroup.c; for the flow
// keys, check_flow_keys_access of verifier.c, which allows them all). Where the header does say "no write" of a field (SaysNoWrite) the two are checked against
// each other. Not listed: xdp_md.rx_queue_index, which only an offloaded program writes, and elements 1 to 3 of bpf_sock_ops' reply union (only its first four
// bytes, `reply`, may be written).
var contextKinds = new (string Struct, string Type, string About, string[] Writes, StructureKind Kind, bool SaysNoWrite)[]
{
    ("xdp_md", "XdpContext", "", [], StructureKind.Context, false),
    ("__sk_buff", "SkBuffContext", "", ["mark", "queue_mapping", "priority", "tc_index", "cb", "tc_classid", "tstamp"], StructureKind.Context, false),
    ("bpf_sock", "SockContext", "The context of a <c>cgroup/sock_create</c> or <c>cgroup/post_bind</c> program: the socket (<c>struct bpf_sock</c>)",
        ["bound_dev_if", "mark", "priority"], StructureKind.Context, false),
    ("bpf_sock_addr", "SockAddrContext", "The context of a cgroup socket address program (<c>cgroup/connect4</c>, <c>bind6</c>, <c>sendmsg4</c>, <c>getpeername4</c>, ...): the address the call is made with (<c>struct bpf_sock_addr</c>), which the program may rewrite",
        ["user_ip4", "user_ip6", "user_port", "msg_src_ip4", "msg_src_ip6"], StructureKind.Context, true),
    ("bpf_sock_ops", "SockOpsContext", "The context of a <c>sockops</c> program: the TCP event and the state of its connection (<c>struct bpf_sock_ops</c>)",
        ["reply", "sk_txhash"], StructureKind.Context, false),
    ("sk_msg_md", "SkMsgContext", "The context of a <c>sk_msg</c> program: a message being sent on a socket of a sockmap (<c>struct sk_msg_md</c>)", [], StructureKind.Context, false),
    ("sk_reuseport_md", "SkReuseportContext", "The context of a <c>sk_reuseport</c> program: the packet that is choosing a socket of a reuseport group (<c>struct sk_reuseport_md</c>)", [], StructureKind.Context, false),
    ("bpf_sk_lookup", "SkLookupContext", "The context of a <c>sk_lookup</c> program: a lookup of the listening socket for a new connection or datagram (<c>struct bpf_sk_lookup</c>)", [], StructureKind.Context, false),
    ("bpf_sockopt", "SockoptContext", "The context of a <c>cgroup/getsockopt</c> or <c>cgroup/setsockopt</c> program (<c>struct bpf_sockopt</c>)",
        ["level", "optname", "optlen", "retval"], StructureKind.Context, false),
    ("bpf_sysctl", "SysctlContext", "The context of a <c>cgroup/sysctl</c> program: a read or write of a file under <c>/proc/sys</c> (<c>struct bpf_sysctl</c>)", ["file_pos"], StructureKind.Context, true),
    ("bpf_cgroup_dev_ctx", "CgroupDevContext", "The context of a <c>cgroup/dev</c> program: the access to a device node (<c>struct bpf_cgroup_dev_ctx</c>)", [], StructureKind.Context, false),
    ("bpf_flow_keys", "BpfFlowKeys", "The keys a flow dissector fills in (<c>struct bpf_flow_keys</c>), from <c>SkBuffContext.FlowKeys</c>",
        ["nhoff", "thoff", "addr_proto", "is_frag", "is_first_frag", "is_encap", "ip_proto", "n_proto", "sport", "dport", "ipv4_src", "ipv4_dst", "ipv6_src", "ipv6_dst", "flags", "flow_label"], StructureKind.Pointee, false),
    ("bpf_sock", "BpfSocket", "A socket a helper found or a context holds (<c>struct bpf_sock</c>). Check <see cref=\"IsNull\"/> before anything else. The socket of <c>SkBuffContext.Sk</c> and <c>SkReuseportContext.MigratingSk</c> may be only the part every socket has, of which the verifier refuses the type, protocol, mark and priority: <c>Bpf.SkFullsock</c> gives the whole socket",
        [], StructureKind.Socket, false),
    ("bpf_tcp_sock", "BpfTcpSocket", "The TCP state of a socket (<c>struct bpf_tcp_sock</c>), from <c>Bpf.TcpSock</c>. Check <see cref=\"IsNull\"/> before anything else", [], StructureKind.Socket, false),
};

// The C# names of the kernel's structures, from the marker types of Nbpf.Kernel.Types.
var markers = Regex.Matches(File.ReadAllText(Path.Combine(root, "src", "Nbpf.Kernel.Types", "Vmlinux.g.cs")), """\[KernelType\("(?<kernel>\w+)"\)\]\s*public (?:readonly )?struct (?<name>\w+)""")
    .ToDictionary(m => m.Groups["kernel"].Value, m => m.Groups["name"].Value);

// The structures a program builds, or has filled in, in memory of its own: their layouts are generated for it (HelperStructs.g.cs, and docs/design-time/kernel-type-generation.md for
// the rule). A structure is one when the newest bpf.h defines it, a helper takes it by pointer as memory, and no helper says it is anything else: a context
// or a socket (the kernel's memory), or an object with a type of its own in Nbpf.Kernel (a spin lock, a timer, a dynptr). Those Nbpf.Kernel already
// declares for its maps (bpf_perf_event_value and the like, below) have their layout there.
var mapStructKinds = new (string Struct, string Type, string About)[]
{
    ("bpf_devmap_val", "BpfDevmapVal", "The value of a device map entry that runs a program: the interface and the program (an fd when the host writes it, the program's id when it is read)"),
    ("bpf_cpumap_val", "BpfCpumapVal", "The value of a CPU map entry that runs a program: the length of the CPU's queue and the program (an fd when the host writes it, the program's id when it is read)"),
    ("bpf_xdp_sock", "BpfXdpSock", "What a lookup in an XSK map gives: the receive queue the socket is bound to"),
    ("bpf_perf_event_value", "BpfPerfEventValue", "A perf counter's reading (<c>bpf_perf_event_read_value</c>): the count, and the nanoseconds it was enabled and counting"),
    ("bpf_cgroup_storage_key", "BpfCgroupStorageKey", "The key of the legacy cgroup storage maps: the cgroup's id (its directory's inode number) and how the program is attached"),
};
var newestHeaderText = File.ReadAllText(releases[^1].Path);
var takenAsMemory = new Dictionary<string, List<string>>(); // the structure, and the helpers that take it as memory
var notMemory = contextKinds.Select(c => c.Struct).Concat(contextParameters.Keys).Concat(mapStructKinds.Select(m => m.Struct)).ToHashSet();
foreach (var (id, info) in helpers.Where(h => h.Key != 0))
{
    var parameters = prototypes[info.Name].Parameters;
    for (var i = 0; i < parameters.Length; i++)
    {
        var pointer = Regex.Match(parameters[i], @"^(?:const )?struct (?<struct>\w+) \*\s*\w+$");
        if (!pointer.Success)
            continue;
        var structure = pointer.Groups["struct"].Value;
        if (roles.GetValueOrDefault(info.Name)?[i] is { Length: > 0 } role && role is not ("in" or "buf" or "ref"))
            notMemory.Add(structure);
        else if (Regex.IsMatch(newestHeaderText, $@"^struct {structure} \{{", RegexOptions.Multiline))
        {
            if (!takenAsMemory.TryGetValue(structure, out var by))
                takenAsMemory[structure] = by = [];
            by.Add(info.Name);
        }
    }
}

var helperStructures = takenAsMemory.Where(t => !notMemory.Contains(t.Key)).OrderBy(t => t.Key, StringComparer.Ordinal).ToDictionary(t => t.Key, t => t.Value);
// The acceptance of the rule: if a header or a role changes so that one of these is no longer picked, say so instead of dropping its layout.
foreach (var expected in new[] { "bpf_tunnel_key", "bpf_fib_lookup", "bpf_redir_neigh", "bpf_sock_tuple" })
    if (!helperStructures.ContainsKey(expected))
        return Fail($"the rule no longer picks struct {expected}");

var stubs = new StringBuilder();
var typed = new StringBuilder();
foreach (var file in new[] { stubs, typed })
{
    file.AppendLine("// <auto-generated>");
    file.AppendLine("// By eng/gen-helpers.cs from the kernel's headers. Do not edit; rerun the generator. The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
    file.AppendLine("// </auto-generated>");
    if (file == typed)
        file.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
    file.AppendLine("namespace Nbpf.Kernel;");
    file.AppendLine();
}
stubs.AppendLine("public static partial class Bpf");
stubs.AppendLine("{");
typed.AppendLine("public static partial class Vmlinux");
typed.AppendLine("{");

// The values of these have no comment in a header that ties them to the helper.
foreach (var (helper, parameter, type) in new[]
{
    ("sock_ops_cb_flags_set", "argval", "SockOpsCbFlags"), ("lwt_push_encap", "type", "LwtEncapMode"), ("load_hdr_opt", "flags", "LoadHdrOptFlags"),
    ("lwt_seg6_action", "action", "Seg6LocalAction"), ("rc_keydown", "protocol", "RcProtocol"), ("fib_lookup", "flags", "FibLookupFlags"),
})
{
    var declared = prototypes.TryGetValue(helper, out var proto) ? proto.Parameters.FirstOrDefault(p => ParameterName(p) == parameter) : null;
    var underlying = standalone.FirstOrDefault(s => s.Name == type).Underlying;
    if (declared is null || underlying is null || scalars.GetValueOrDefault(declared[..declared.LastIndexOf(' ')]) != underlying)
        return Fail($"{type} is not the type of the {parameter} of bpf_{helper}");
    flagTypeOf[(helper, parameter)] = type;
}
// What the prototype cannot say about how a helper is called, after its summary.
const string SocketOptions = " <paramref name=\"bpfSocket\"/> is the program's context in <c>sockops</c> and socket address programs, and the context's socket (<c>ctx.Sk</c>) in a <c>cgroup/setsockopt</c> one. The level is <see cref=\"SockOptLevel.Socket\"/> or a protocol (<see cref=\"IpProto.Tcp\"/>), and the option a member of <see cref=\"SocketOption\"/>, <see cref=\"TcpSocketOption\"/>, <see cref=\"IpSocketOption\"/> or <see cref=\"Ipv6SocketOption\"/>.";
var notes = new Dictionary<string, string> { { "setsockopt", SocketOptions }, { "getsockopt", SocketOptions } };
// What the size means to a helper that takes one of the kernel's structures (net/core/filter.c), after the summary of the overload that takes it.
const string TunnelKeySize = " The kernel takes the structure's size at its own release, or at an older one: see the <c>SizeFromLinux</c> constants of <c>Nbpf.Kernel.Structs.BpfTunnelKey</c>.";
const string TupleSize = " The size says which of the tuple's two members is meant: that of <c>Ipv4</c> or that of <c>Ipv6</c>.";
var sizeNotes = new Dictionary<string, string>
{
    ["skb_get_tunnel_key"] = TunnelKeySize, ["skb_set_tunnel_key"] = TunnelKeySize,
    ["sk_lookup_tcp"] = TupleSize, ["sk_lookup_udp"] = TupleSize, ["skc_lookup_tcp"] = TupleSize,
    ["redirect_neigh"] = " A size of 0 gives no next hop: the kernel takes it from the packet's route.",
    ["fib_lookup"] = " The kernel refuses a size smaller than its own <c>struct bpf_fib_lookup</c>.",
};

var stubCount = 0;
var accounted = new HashSet<string>(byHand.Keys);
foreach (var unknown in accounted.Concat(roles.Keys).Concat(returns.Keys).Concat(notes.Keys).Where(n => !helpers.Values.Any(h => h.Name == n)))
    return Fail($"'{unknown}' is listed in the generator and is no helper");

var signatures = new HashSet<string>();
foreach (var (key, e) in flagByParameter.Where(k => k.Value.Context is not null))
    if (!forms[key.Helper].Any(f => TakesContext(f, e.Context!)))
        return Fail($"no form of bpf_{key.Helper} takes a struct {e.Context}, the context its {key.Parameter} are said to be for");

foreach (var (id, info, form) in helpers.Where(h => h.Key != 0 && !accounted.Contains(h.Value.Name)).SelectMany(h => forms[h.Value.Name].Select(form => (h.Key, h.Value, form))))
{
    var (returnType, parameters) = (form.ReturnType, form.Parameters);
    returnType = returns.GetValueOrDefault(info.Name, returnType);
    // "*sk* can also be NULL to reset any previous selection.": the argument a form takes a null pointer for.
    var nullable = Regex.Match(form.Description, @"\*(?<name>\w+)\* can also be NULL[^.]*\.");
    var nulls = 0;

    var declarations = new List<string>();
    var generics = new List<(string Name, string Constraint)>();
    var registers = new List<string>();
    var buffers = new List<string>();
    (int Declaration, string Name, string CsType)? sizedStructure = null; // a buffer that is one of helperStructures, and how its size is declared
    var onTypes = false; // names kernel structures, so it goes in Nbpf.Kernel.Types
    for (var i = 0; i < parameters.Length; i++)
    {
        var parsed = Regex.Match(parameters[i], @"^(?<const>const )?(?<type>(?:struct )?(?:unsigned long|\w+)) ?(?<star>\*)?\s*(?<name>\w+)$");
        if (!parsed.Success)
            return Fail($"{info.Name}: cannot read the parameter '{parameters[i]}'; say what it is in the generator");
        var (type, pointer, cName) = (parsed.Groups["type"].Value, parsed.Groups["star"].Success, parsed.Groups["name"].Value);
        var structure = type.StartsWith("struct ") ? type[7..] : null;
        var name = string.Concat(cName.Split('_').Select((part, n) => n == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..]));
        name = keywords.Contains(name) ? "@" + name : name;
        var next = i + 1 < parameters.Length ? parameters[i + 1][(parameters[i + 1].LastIndexOfAny([' ', '*']) + 1)..] : "";
        var sized = pointer && Regex.IsMatch(next, "(len|size|_sz|^sz)$");
        var role = roles.GetValueOrDefault(info.Name)?[i] ?? "";
        if (role == "")
        {
            role = !pointer ? (i > 0 && registers[^1] == "buffer" ? "size" : "scalar")
                : type == "void" && cName == "ctx" ? "ctx"
                : structure is not null && contextParameters.ContainsKey(structure) ? "context"
                : structure is "__sk_buff" or "sk_buff" ? "skb"
                : structure is "xdp_md" or "xdp_buff" ? "xdp"
                : structure == "pt_regs" ? "kprobe"
                : sized ? (parsed.Groups["const"].Success ? "in" : "buf")
                : cName is "unsafe_ptr" or "user_ptr" ? "addr"
                : (type == "void" || structure == "sock") && cName is "sk" or "sock" ? "sock"
                : structure is "task_struct" or "path" or "file" or "linux_binprm" or "inode" ? "kptr"
                : scalars.ContainsKey(type) ? "outref"
                : structure is not null ? "ref"
                : "";
        }

        if (registers.Count > 0 && registers[^1] == "buffer")
        {
            registers[^1] = (declarations.Count - 1).ToString();
            if (role is not ("size" or "scalar"))
                return Fail($"{info.Name}: the parameter after a buffer is not its size: '{parameters[i]}'");
            registers.Add("s" + (declarations.Count - 1));
            var bufferedStructure = Regex.Match(parameters[i - 1], @"struct (?<struct>\w+) \*").Groups["struct"].Value;
            if (helperStructures.ContainsKey(bufferedStructure))
                sizedStructure = (declarations.Count - 1, buffers[^1], scalars[type]);
            continue;
        }

        var index = declarations.Count;
        switch (role)
        {
            case "scalar" or "size" when scalars.ContainsKey(type):
                // The flags, mode or level the headers define values for are an enum, not a bare integer.
                var scalar = flagTypeOf.TryGetValue((info.Name, ParameterName(parameters[i])), out var enumName)
                    && !(flagByParameter.TryGetValue((info.Name, ParameterName(parameters[i])), out var values) && values.Context is { } only && !TakesContext(form, only))
                        ? enumName : scalars[type];
                declarations.Add($"{scalar} {name}");
                registers.Add(index.ToString());
                break;
            case "ctx":
                generics.Add(("TContext", "allows ref struct"));
                declarations.Add($"TContext {name}");
                registers.Add(index.ToString());
                break;
            case "context":
                declarations.Add($"{contextParameters[structure!]} {name}");
                registers.Add(index.ToString());
                break;
            case "skb" or "xdp" or "kprobe":
                declarations.Add($"{(role == "skb" ? "SkBuffContext" : role == "xdp" ? "XdpContext" : "KprobeContext")} {name}");
                registers.Add(index.ToString());
                break;
            case "perf" or "seq":
                declarations.Add($"{(role == "perf" ? "PerfEventContext" : "SeqOutput")} {name}");
                registers.Add(index.ToString());
                break;
            case "in" or "buf" or "ref":
                var generic = generics.Any(g => g.Name == "T") ? "T" + char.ToUpperInvariant(name.TrimStart('@')[0]) + name.TrimStart('@')[1..] : "T";
                generics.Add((generic, "unmanaged"));
                declarations.Add($"{(role == "in" ? "in" : "ref")} {generic} {name}");
                registers.Add(role == "ref" ? index.ToString() : "buffer");
                buffers.Add(name.TrimStart('@'));
                break;
            case "outref":
                declarations.Add($"ref {scalars[type]} {name}");
                registers.Add(index.ToString());
                break;
            case "lock" or "timer":
                declarations.Add($"ref {(role == "lock" ? "BpfSpinLock" : "BpfTimer")} {name}");
                registers.Add(index.ToString());
                break;
            case "socket":
                declarations.Add($"BpfSocket {name}");
                if (nullable.Success && nullable.Groups["name"].Value == cName)
                {
                    registers.Add("o" + index);
                    nulls++;
                }
                else
                {
                    registers.Add(index.ToString());
                }
                break;
            case "dynptr":
                declarations.Add($"{(parsed.Groups["const"].Success ? "in" : "ref")} BpfDynptr {name}");
                registers.Add(index.ToString());
                break;
            case "ringbuf":
                declarations.Add($"RingBuffer {name}");
                registers.Add(index.ToString());
                break;
            case "result-size":
                // The size of what the helper points to, which is the type the caller asks for.
                generics.Add(("T", "unmanaged"));
                registers.Add("sR");
                break;
            case "addr":
                declarations.Add($"ulong {name}");
                registers.Add(index.ToString());
                break;
            case "sock":
                generics.Add(("TSock", "struct"));
                declarations.Add($"KPtr<TSock> {name}");
                registers.Add(index.ToString());
                break;
            case "kptr" when structure is not null && markers.TryGetValue(structure, out var marker):
                onTypes = true;
                declarations.Add($"KPtr<Vmlinux.{marker}> {name}");
                registers.Add(index.ToString());
                break;
            default:
                return Fail($"{info.Name}: nothing says what '{parameters[i]}' is; give it a role in the generator");
        }
    }

    if (registers.Contains("buffer"))
        return Fail($"{info.Name}: a buffer has no size after it");
    if (nullable.Success && nulls != 1)
        return Fail($"{info.Name}: the header says that {nullable.Groups["name"].Value} can be null, and the generator has no rule for a null one of its kind");

    string result;
    if (registers.Contains("sR"))
        returnType = "MapValue<T>";
    // The sockets the lookup helpers give are the UAPI's own structures, read directly.
    returnType = returnType switch { "struct bpf_sock *" => "BpfSocket", "struct bpf_tcp_sock *" => "BpfTcpSocket", _ => returnType };
    var returned = Regex.Match(returnType, @"^struct (?<struct>\w+) \*$");
    if (returned.Success && markers.TryGetValue(returned.Groups["struct"].Value, out var returnedMarker))
    {
        (result, onTypes) = ($"KPtr<Vmlinux.{returnedMarker}>", true);
    }
    else if (returnType == "void" || scalars.ContainsKey(returnType))
        result = returnType == "void" ? "void" : scalars[returnType];
    else if (returnType is "MapValue<T>" or "BpfSocket" or "BpfTcpSocket")
        result = returnType;
    else
        return Fail($"{info.Name}: returns '{returnType}'; handle it in the generator");

    var method = string.Concat(info.Name.Split('_').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    var into = onTypes ? typed : stubs;
    var memory = buffers.Count == 0 ? "" : $" The size of {string.Join(" and ", buffers.Select(b => $"<paramref name=\"{b}\"/>"))} is its type's.";
    // What tells the forms of an overloaded helper apart, from each one's own description.
    if (forms[info.Name].Count > 1)
        foreach (Match said in Regex.Matches(form.Description, @"The \*(?<name>\w+)\* argument must be zero\.|\*(?<name>\w+)\* can also be NULL[^.]*\."))
            memory += " " + System.Net.WebUtility.HtmlEncode(said.Value).Replace($"*{said.Groups["name"].Value}*", $"<paramref name=\"{said.Groups["name"].Value}\"/>");
    into.AppendLine($"    /// <summary><c>bpf_{info.Name}</c> (helper {id}), added in Linux {info.Since.Major}.{info.Since.Minor}.{memory}{notes.GetValueOrDefault(info.Name)} See <see href=\"https://docs.ebpf.io/linux/helper-function/bpf_{info.Name}/\">bpf_{info.Name} on docs.ebpf.io</see> and the kernel's bpf-helpers(7).</summary>");
    if (!registers.SequenceEqual(Enumerable.Range(0, declarations.Count).Select(n => n.ToString())) || onTypes || generics.Count > 0 || declarations.Any(d => d.StartsWith("ref ") || d.StartsWith("Bpf")))
        into.AppendLine($"    [HelperStub(\"{info.Name}\", \"{string.Join(",", registers)}\")]");
    // A map value or socket the helper returns points into the kernel, not at an argument: without scoped, C# assumes it may. A socket argument is left, as the
    // result can be that same socket.
    if (result is "MapValue<T>" or "BpfSocket" or "BpfTcpSocket")
        declarations = declarations.Select(d => d.StartsWith("in ") || d.StartsWith("ref ") || d.StartsWith("TContext ") ? "scoped " + d : d).ToList();
    var names = generics.Count == 0 ? "" : $"<{string.Join(", ", generics.Select(g => g.Name))}>";
    var constraints = string.Concat(generics.Select(g => $" where {g.Name} : {g.Constraint}"));
    if (!signatures.Add($"{method}{names}({string.Join(", ", declarations.Select(d => d[..d.LastIndexOf(' ')]))})"))
        return Fail($"{info.Name}: two of its forms would be one C# method; say in the generator what tells them apart");
    into.AppendLine($"    public static {result} {method}{names}({string.Join(", ", declarations)}){constraints} => throw KernelOnly.Exception();");
    into.AppendLine();
    stubCount++;

    // The same helper with the size the program means, where the buffer is a structure of the kernel's: C's `bpf_skb_set_tunnel_key(skb, &key, size, 0)`.
    if (sizedStructure is var (buffer, buffered, sizeType))
    {
        // The new parameter follows the buffer; the arguments after it move up by one, and the size register is the parameter as it is ("c": compiled only when
        // it is no more than the buffer's type holds).
        var explicitDeclarations = declarations.ToList();
        explicitDeclarations.Insert(buffer + 1, $"{sizeType} size");
        var explicitRegisters = registers.Select(r => r == "s" + buffer ? "c" + (buffer + 1) : int.Parse(r) > buffer ? (int.Parse(r) + 1).ToString() : r);
        into.AppendLine($"    /// <summary><c>bpf_{info.Name}</c> (helper {id}), added in Linux {info.Since.Major}.{info.Since.Minor}, with the size of <paramref name=\"{buffered}\"/> given: the helper is handed its first <paramref name=\"size\"/> bytes, no more than its type has. The overload without one passes the whole type.{sizeNotes.GetValueOrDefault(info.Name)} See <see href=\"https://docs.ebpf.io/linux/helper-function/bpf_{info.Name}/\">bpf_{info.Name} on docs.ebpf.io</see> and the kernel's bpf-helpers(7).</summary>");
        into.AppendLine($"    [HelperStub(\"{info.Name}\", \"{string.Join(",", explicitRegisters)}\")]");
        into.AppendLine($"    public static {result} {method}{names}({string.Join(", ", explicitDeclarations)}){constraints} => throw KernelOnly.Exception();");
        into.AppendLine();
    }
}
foreach (var file in new[] { stubs, typed })
{
    file.Length -= Environment.NewLine.Length;
    file.AppendLine("}");
}

var pointees = new Dictionary<string, string> { ["bpf_sock"] = "BpfSocket", ["bpf_flow_keys"] = "BpfFlowKeys" };
// A pair of pointers to some bytes: by the field that points to them, the field that ends them, what they are and what the cursor over them is called. The members
// that give the pointers are named from their fields. The metadata before a packet has no end of its own: it ends where the packet (data) starts.
var packetPointers = new Dictionary<string, (string End, string Of, string Cursor)>
{
    ["data"] = ("data_end", "packet", "Packet"),
    ["data_meta"] = ("data", "metadata before the packet", "Metadata"),
    ["optval"] = ("optval_end", "option's value", "OptionValue"),
    ["skb_data"] = ("skb_data_end", "packet's first bytes (its headers)", "Headers"),
};
// The contexts that wrap a frame on the host too (Xdp.cs, Tc.cs): their packet members are partial, implemented there.
var onTheHost = new HashSet<string> { "XdpContext", "SkBuffContext" };
var csharpTypes = new Dictionary<string, (string Name, int Size)>
{
    ["u8"] = ("byte", 1), ["u16"] = ("ushort", 2), ["be16"] = ("ushort", 2), ["u32"] = ("uint", 4), ["be32"] = ("uint", 4), ["s32"] = ("int", 4), ["u64"] = ("ulong", 8),
};
var contextText = new StringBuilder();
contextText.AppendLine("// <auto-generated>");
contextText.AppendLine($"// By eng/gen-helpers.cs from the context structures of the kernel's include/uapi/linux/bpf.h ({releases[0].Tag} to {newest.Tag}). Do not edit; rerun the generator.");
contextText.AppendLine("// The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
contextText.AppendLine("// </auto-generated>");
contextText.AppendLine("namespace Nbpf.Kernel;");
var sockets = new StringBuilder();
sockets.AppendLine("// <auto-generated>");
sockets.AppendLine($"// By eng/gen-helpers.cs from `struct bpf_sock` and `struct bpf_tcp_sock` in the kernel's include/uapi/linux/bpf.h ({releases[0].Tag} to {newest.Tag}). Do not edit;");
sockets.AppendLine("// rerun the generator. The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
sockets.AppendLine("// </auto-generated>");
sockets.AppendLine("namespace Nbpf.Kernel;");
// What the object's BTF says of each context: the structure as the header lays it out.
var layouts = new StringBuilder();
layouts.AppendLine("// <auto-generated>");
layouts.AppendLine($"// By eng/gen-helpers.cs from the context structures of the kernel's include/uapi/linux/bpf.h ({releases[0].Tag} to {newest.Tag}). Do not edit; rerun the generator.");
layouts.AppendLine("// The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
layouts.AppendLine("// </auto-generated>");
layouts.AppendLine("namespace Nbpf.Compiler.Object;");
layouts.AppendLine();
layouts.AppendLine("internal static class ContextLayouts");
layouts.AppendLine("{");
layouts.AppendLine("    internal static readonly IReadOnlyDictionary<string, ContextLayout> All = new Dictionary<string, ContextLayout>");
layouts.AppendLine("    {");
var contextFieldCount = 0;
foreach (var (structure, type, about, writes, kind, saysNoWrite) in contextKinds)
{
    var fields = new Dictionary<string, (string Type, int Count, int Offset, string Comment, (int Major, int Minor) Since)>();
    var order = new List<string>();
    foreach (var release in releases)
        foreach (var m in ReadFields(File.ReadAllText(release.Path), structure).Members)
        {
            if (fields.TryGetValue(m.Name, out var known))
            {
                if (known.Offset != m.Offset || known.Count != m.Count)
                    return Fail($"{structure}.{m.Name} is at {known.Offset} before {release.Tag} and at {m.Offset} in it");
                // A newer header may narrow the type (bpf_sock.dst_port was a __u32 before 5.18); the newest is what programs are written against.
                fields[m.Name] = known with { Type = m.Type, Comment = m.Comment.Length > 0 ? m.Comment : known.Comment };
            }
            else
            {
                fields[m.Name] = (m.Type, m.Count, m.Offset, m.Comment, release.Version);
                order.Add(m.Name);
            }
        }

    if (fields.Count == 0)
        return Fail($"no struct {structure} in the headers");
    var noWrite = fields.Where(f => f.Value.Comment.Contains("no write", StringComparison.OrdinalIgnoreCase)).Select(f => f.Key).ToHashSet();
    if (saysNoWrite != noWrite.Count > 0)
        return Fail($"{structure}: the header was expected to say 'no write' of {(saysNoWrite ? "some field and says it of none" : "no field and says it of " + string.Join(", ", noWrite))}; check what may be written and update the generator");
    foreach (var name in writes)
    {
        if (!fields.ContainsKey(name))
            return Fail($"{structure}.{name} is listed as writable and the headers have no such field");
        if (noWrite.Contains(name))
            return Fail($"{structure}.{name} is listed as writable and the header says 'no write' of it");
    }

    var since = releases.First(r => ReadFields(File.ReadAllText(r.Path), structure).Members.Count > 0).Version;
    var into = kind == StructureKind.Socket ? sockets : contextText;
    into.AppendLine();
    if (kind == StructureKind.Context)
    {
        if (about.Length > 0)
            into.AppendLine($"/// <summary>{about}, from Linux {since.Major}.{since.Minor}.</summary>");
        into.AppendLine($"[ProgramContext(\"{structure}\")]");
    }
    else
        into.AppendLine($"/// <summary>{about}.</summary>");
    into.AppendLine($"public readonly ref partial struct {type}");
    into.AppendLine("{");
    var names = new HashSet<string>(StringComparer.Ordinal);
    var first = true;
    void Separate()
    {
        if (!first)
            into.AppendLine();
        first = false;
    }

    if (kind == StructureKind.Socket)
    {
        Separate();
        into.AppendLine("    public bool IsNull => throw KernelOnly.Exception();");
    }

    foreach (var name in order.OrderBy(n => fields[n].Offset))
    {
        var f = fields[name];
        // The end of a pair is written with its start; data is a start of its own, as well as where the metadata ends.
        if (!packetPointers.ContainsKey(name) && packetPointers.Values.Any(p => p.End == name))
            continue;
        var property = Pascal(name);
        if (!names.Add(property))
            return Fail($"{structure}.{name} would be named {property}, which another field has; name it in the generator");
        var order2 = f.Type.StartsWith("be", StringComparison.Ordinal) && !f.Comment.Contains("network", StringComparison.OrdinalIgnoreCase) ? " In network byte order." : "";
        var comment = f.Comment.Length > 0 ? $" {System.Net.WebUtility.HtmlEncode(f.Comment.TrimEnd('.'))}." : "";
        var summary = $"<c>{structure}.{name}</c>, at offset {f.Offset}, added in Linux {f.Since.Major}.{f.Since.Minor}.{comment}{order2}";

        if (packetPointers.TryGetValue(name, out var packet))
        {
            // 32-bit fields of the context that the kernel rewrites into pointers (xdp_md, __sk_buff), or pointers.
            var width = f.Type == "u32" ? 4 : 8;
            if (!fields.TryGetValue(packet.End, out var dataEnd))
                return Fail($"{structure} has {name} and no {packet.End}");
            var beforeThePacket = name == "data_meta";
            if (!beforeThePacket && dataEnd.Offset != f.Offset + width)
                return Fail($"{structure}.{packet.End} does not follow {name}");
            var at = $"{f.Offset}, {width}{(beforeThePacket ? $", EndOffset = {dataEnd.Offset}" : "")}";
            var host = onTheHost.Contains(type);
            void PointerMember(string documentation, string part, string returns, string member)
            {
                Separate();
                into.AppendLine($"    /// <summary>{documentation}</summary>");
                into.AppendLine($"    [ContextPacket(ContextPacketPart.{part}, {at})]");
                var unsafety = returns == "byte*" ? "unsafe " : "";
                into.AppendLine(host
                    ? $"    public {unsafety}partial {returns} {member} {{ get; }}"
                    : $"    public {unsafety}{returns} {member} => throw KernelOnly.Exception();");
            }

            PointerMember($"A bounds-checked cursor over the {packet.Of}, <c>{name}</c> to <c>{packet.End}</c>: the safe way to read it.", "Cursor", "Packet", packet.Cursor);
            PointerMember(beforeThePacket ? $"{summary} The metadata is what is from here to <c>Data</c>, which a pointer into it is compared with." : summary, "Start", "byte*", property);
            contextFieldCount++;
            if (!beforeThePacket)
            {
                PointerMember($"<c>{structure}.{packet.End}</c>: one past the last byte of <see cref=\"{property}\"/>.", "End", "byte*", Pascal(packet.End));
                contextFieldCount++;
            }

            continue;
        }

        string cs;
        int size;
        if (f.Type.StartsWith("ptr:", StringComparison.Ordinal))
        {
            if (!pointees.TryGetValue(f.Type[4..], out var target))
                return Fail($"{structure}.{name} points to '{f.Type[4..]}', which the generator has no type for");
            (cs, size) = (target, 8);
        }
        else if (csharpTypes.TryGetValue(f.Type, out var known))
            (cs, size) = known;
        else
            return Fail($"{structure}.{name} is a '{f.Type}', which the generator cannot write");

        var set = writes.Contains(name);
        Separate();
        if (f.Count == 1)
        {
            into.AppendLine($"    /// <summary>{summary}</summary>");
            into.AppendLine($"    [ContextField({f.Offset}, {size}, {f.Since.Major}, {f.Since.Minor})]");
            into.AppendLine(set
                ? $"    public {cs} {property} {{ get => throw KernelOnly.Exception(); set => throw KernelOnly.Exception(); }}"
                : $"    public {cs} {property} => throw KernelOnly.Exception();");
        }
        else
        {
            into.AppendLine($"    /// <summary>Element <paramref name=\"index\"/> (a constant below {f.Count}) of {summary}</summary>");
            into.AppendLine($"    [ContextField({f.Offset}, {size}, {f.Since.Major}, {f.Since.Minor}, Count = {f.Count})]");
            into.AppendLine($"    public {cs} {property}(int index) => throw KernelOnly.Exception();");
            if (set)
            {
                into.AppendLine();
                into.AppendLine($"    /// <summary>Sets element <paramref name=\"index\"/> (a constant below {f.Count}) of <c>{structure}.{name}</c>.</summary>");
                into.AppendLine($"    [ContextField({f.Offset}, {size}, {f.Since.Major}, {f.Since.Minor}, Count = {f.Count})]");
                into.AppendLine($"    public void Set{property}(int index, {cs} value) => throw KernelOnly.Exception();");
            }
        }

        contextFieldCount++;
    }

    into.AppendLine("}");

    if (kind == StructureKind.Context)
    {
        var members = order.OrderBy(n => fields[n].Offset).Select(n =>
        {
            var f = fields[n];
            var (size, signed) = f.Type.StartsWith("ptr:", StringComparison.Ordinal) ? (8, false) : (csharpTypes[f.Type].Size, f.Type[0] == 's');
            return (Text: $"new(\"{n}\", {f.Offset}, {size}, {f.Count}{(signed ? ", Signed: true" : "")})", End: f.Offset + size * f.Count, Size: size);
        }).ToList();
        var alignment = members.Max(m => m.Size);
        var bytes = (members.Max(m => m.End) + alignment - 1) / alignment * alignment;
        layouts.AppendLine($"        [\"{structure}\"] = new({bytes},");
        layouts.AppendLine("        [");
        foreach (var member in members)
            layouts.AppendLine($"            {member.Text},");
        layouts.AppendLine("        ]),");
    }
}

layouts.AppendLine("    };");
layouts.AppendLine("}");

// Spellings the rules cannot find: words the kernel runs together, and a type named for the helper where the API names it for what it does.
var spelledMembers = new Dictionary<string, string> { ["BPF_NOEXIST"] = "NoExist", ["BPF_LOAD_HDR_OPT_TCP_SYN"] = "TcpSyn", ["BPF_F_LOCK"] = "Lock", ["ETH_P_8021Q"] = "Vlan8021Q", ["ETH_P_8021AD"] = "Vlan8021Ad" };
// What the headers do not say about a value, in words, for the members whose meaning is a convention rather than something in the enum.
var memberDocs = new Dictionary<string, string>
{
    ["NETKIT_NEXT"] = "Not decided: the next program on the device runs, and after the last the packet goes through.",
    ["NETKIT_PASS"] = "Let the packet go on to the other device of the pair.",
    ["NETKIT_DROP"] = "Drop the packet.",
    ["NETKIT_REDIRECT"] = "The packet is redirected, by <c>Bpf.Redirect</c> or one of its relatives.",
    ["XDP_ABORTED"] = "Something went wrong: the packet is dropped, and the <c>xdp:xdp_exception</c> tracepoint fires.",
    ["XDP_DROP"] = "Drop the packet, at the driver, before the kernel has spent anything on it.",
    ["XDP_PASS"] = "Let the packet go on into the kernel's network stack.",
    ["XDP_TX"] = "Send the packet back out of the interface it came in on.",
    ["XDP_REDIRECT"] = "Send the packet somewhere else: where <c>Bpf.Redirect</c> or <c>bpf_redirect_map</c> said.",
    ["TC_ACT_UNSPEC"] = "Not decided: the next classifier of the chain looks at the packet.",
    ["TC_ACT_OK"] = "Let the packet through.",
    ["TC_ACT_RECLASSIFY"] = "Classify the packet again, from the first classifier.",
    ["TC_ACT_SHOT"] = "Drop the packet.",
    ["TC_ACT_PIPE"] = "Go on with the next action of the pipeline.",
    ["TC_ACT_STOLEN"] = "The program took the packet: the kernel does not touch it again.",
    ["TC_ACT_QUEUED"] = "The packet was queued.",
    ["TC_ACT_REPEAT"] = "Run the action again.",
    ["TC_ACT_REDIRECT"] = "The packet is redirected, by <c>Bpf.Redirect</c> or one of its relatives.",
    ["TC_ACT_TRAP"] = "For a hardware path: trap the packet to the CPU.",
};
// The enums of the flags, one file.
var usedFlagTypes = flagTypeOf.Values.Distinct().ToHashSet();
var flagText = new StringBuilder();
flagText.AppendLine("// <auto-generated>");
flagText.AppendLine($"// By eng/gen-helpers.cs from the enums of the kernel's include/uapi/linux/bpf.h ({releases[0].Tag} to {newest.Tag}). Do not edit; rerun the generator.");
flagText.AppendLine("// Each enum is the one the header defines for a helper's `flags`, `mode` or `level`; the helpers that take it are named in each summary.");
flagText.AppendLine("// The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
flagText.AppendLine("// </auto-generated>");
flagText.AppendLine("namespace Nbpf.Kernel;");
foreach (var (name, e) in flagTypes.OrderBy(t => t.Value.Order))
{
    if (!usedFlagTypes.Contains(name))
        continue;
    var users = flagTypeOf.Where(k => k.Value == name).Select(k => $"<c>Bpf.{HelperMethod(k.Key.Helper)}</c>").Order();
    var underlyings = flagTypeOf.Where(k => k.Value == name)
        .Select(k => prototypes[k.Key.Helper].Parameters.Single(p => ParameterName(p) == k.Key.Parameter))
        .Select(p => scalars[p[..p.LastIndexOf(' ')]]).Distinct().ToList();
    if (underlyings.Count != 1)
        return Fail($"{name} is the {e.Parameter} of helpers whose parameters are {string.Join(" and ", underlyings)}; split it in the generator");
    var underlying = underlyings[0];
    flagText.AppendLine();
    var where = e.Context is null ? "" : $", in the form that takes a <c>{contextParameters[e.Context]}</c>";
    flagText.AppendLine($"/// <summary>The {e.Parameter} of {string.Join(", ", users)}{where}: the kernel's {string.Join(", ", e.Members.Take(3).Select(m => $"<c>{m.Name}</c>"))}{(e.Members.Count > 3 ? ", ..." : "")}.</summary>");
    var problem = WriteEnum(flagText, name, e, underlying, e.Parameter == "flags");
    if (problem is not null)
        return Fail(problem);
}

// The enums that are no helper's, in a file of their own.
var constantsText = new StringBuilder();
constantsText.AppendLine("// <auto-generated>");
constantsText.AppendLine($"// By eng/gen-helpers.cs from the kernel's include/uapi/linux/bpf.h ({releases[0].Tag} to {newest.Tag}). Do not edit; rerun the generator.");
constantsText.AppendLine("// The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
constantsText.AppendLine("// </auto-generated>");
constantsText.AppendLine("namespace Nbpf.Kernel;");
foreach (var (name, summary, e, isFlags, underlying) in standalone)
{
    constantsText.AppendLine();
    constantsText.AppendLine($"/// <summary>{summary}</summary>");
    var problem = WriteEnum(constantsText, name, e, underlying, isFlags);
    if (problem is not null)
        return Fail(problem);
}

// The numbers of the headers, one static class of constants each.
foreach (var (name, prefix, type, summary) in numbers)
{
    constantsText.AppendLine();
    constantsText.AppendLine($"/// <summary>{summary}</summary>");
    constantsText.AppendLine($"public static class {name}");
    constantsText.AppendLine("{");
    var taken = new HashSet<string>();
    foreach (var (kernelName, value, comment) in numberMembers[name].OrderBy(m => m.Value).ThenBy(m => m.Name, StringComparer.Ordinal))
    {
        var member = spelledMembers.TryGetValue(kernelName, out var chosen)
            ? chosen
            : string.Concat(kernelName[prefix.Length..].Split('_', StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant()));
        if (char.IsDigit(member[0]))
            member = "P" + member; // a protocol named by its number: 802.3, 802.1Q
        if (!taken.Add(member))
            return Fail($"{name}: {kernelName} would be named {member}, which another member has; name it in the generator");
        var since = flagFirstSeen[kernelName];
        var when = since == releases[0].Version ? $"in every release from Linux {since.Major}.{since.Minor} (the oldest header read)" : $"added in Linux {since.Major}.{since.Minor}";
        var literal = type == "ushort" ? "0x" + value.ToString("X4") : value.ToString();
        var said = comment.Length == 0 ? "" : " " + System.Net.WebUtility.HtmlEncode(comment);
        constantsText.AppendLine($"    /// <summary><c>{kernelName}</c> = {literal}, {when}.{said}</summary>");
        constantsText.AppendLine($"    [KernelConstant(\"{kernelName}\")]");
        constantsText.AppendLine($"    public const {type} {member} = {literal};");
    }

    constantsText.AppendLine("}");
}

// One enum: its attributes, its members (named by the prefix they share, or by a spelling the generator was given), each with the kernel's name and the release that added it.
string? WriteEnum(StringBuilder sb, string name, FlagEnum e, string underlying, bool isFlags)
{
    if (isFlags)
        sb.AppendLine("[Flags]");
    sb.AppendLine($"public enum {name} : {underlying}");
    sb.AppendLine("{");
    var memberNames = new HashSet<string>();
    var strip = e.StripPrefix();
    foreach (var m in e.Members)
    {
        var member = spelledMembers.TryGetValue(m.Name, out var spelled)
            ? spelled
            : string.Concat(m.Name[strip..].Split('_', StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant()));
        if (member.Length == 0 || char.IsDigit(member[0]))
            member = "F" + member;
        if (!memberNames.Add(member))
            return $"{name}: {m.Name} would be named {member}, which another member has; name it in the generator";
        var since = flagFirstSeen[m.Name];
        var literal = underlying == "int" ? unchecked((int)m.Value).ToString() : m.Value < 10 ? m.Value.ToString() : "0x" + m.Value.ToString("X");
        var suffix = underlying switch { "ulong" => "UL", "uint" => "U", _ => "" };
        // The oldest header read is 3.19: a constant already there is older, and the release it was added in is not known from here.
        var when = since == releases[0].Version ? $"in every release from Linux {since.Major}.{since.Minor} (the oldest header read)" : $"added in Linux {since.Major}.{since.Minor}";
        sb.AppendLine($"    /// <summary><c>{m.Name}</c> = {literal}, {when}.{(memberDocs.TryGetValue(m.Name, out var doc) ? " " + doc : "")}</summary>");
        sb.AppendLine($"    [KernelConstant(\"{m.Name}\")]");
        sb.AppendLine($"    {member} = {literal}{suffix},");
    }

    sb.AppendLine("}");
    return null;
}

// The UAPI structures of map values and keys that programs and hosts read: the values of the device, CPU and XSK maps, a perf counter's reading and the legacy
// cgroup storage's key. `union { int fd; __u32 id; } bpf_prog` is one field, the fd: it is what a write takes, and a read gives the id in the same bytes.
var mapStructs = new StringBuilder();
mapStructs.AppendLine("// <auto-generated>");
mapStructs.AppendLine($"// By eng/gen-helpers.cs from the structures of the kernel's include/uapi/linux/bpf.h ({releases[0].Tag} to {newest.Tag}). Do not edit; rerun the generator.");
mapStructs.AppendLine("// The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
mapStructs.AppendLine("// </auto-generated>");
mapStructs.AppendLine("namespace Nbpf.Kernel;");
foreach (var (structure, type, about) in mapStructKinds)
{
    var fields = new List<(string Name, string Type)>();
    var members = new Dictionary<string, (string Type, int Offset)>();
    foreach (var release in releases)
    {
        var header = Regex.Replace(File.ReadAllText(release.Path), @"union\s*\{\s*int\s+fd;[^\n]*\n\s*__u32\s+id;[^\n]*\n\s*\}\s*bpf_prog;", "__s32 bpf_prog_fd;");
        foreach (var m in ReadFields(header, structure).Members)
        {
            if (members.TryGetValue(m.Name, out var known))
            {
                if (known.Offset != m.Offset || known.Type != m.Type)
                    return Fail($"{structure}.{m.Name} is at {known.Offset} before {release.Tag} and at {m.Offset} in it");
                continue;
            }

            members[m.Name] = (m.Type, m.Offset);
            fields.Add((m.Name, m.Type));
        }
    }

    if (fields.Count == 0)
        return Fail($"no struct {structure} in the headers");
    var csharp = new Dictionary<string, string> { ["u32"] = "uint", ["s32"] = "int", ["u64"] = "ulong" };
    mapStructs.AppendLine();
    mapStructs.AppendLine($"/// <summary>{about} (<c>struct {structure}</c>).</summary>");
    mapStructs.AppendLine($"[KernelType(\"{structure}\")]");
    mapStructs.AppendLine($"public struct {type}");
    mapStructs.AppendLine("{");
    foreach (var (name, width) in fields)
    {
        mapStructs.AppendLine($"    /// <summary><c>{structure}.{name}</c>.</summary>");
        mapStructs.AppendLine($"    public {csharp[width]} {string.Concat(name.Split('_').Select(part => char.ToUpperInvariant(part[0]) + part[1..]))};");
    }

    mapStructs.AppendLine("}");
}

// The layouts of helperStructures (docs/design-time/kernel-type-generation.md): the value types a program builds on its stack, or has a helper fill in. They go in Nbpf.Kernel.Types, under
// the names every structure's layout has (Nbpf.Kernel.Structs.BpfFibLookup), and eng/gen-vmlinux.cs leaves these to this generator. Unlike the BTF, the
// header has the kernel's comments, and every release of it says when a field appeared and how large the structure was.
const string Structs = "global::Nbpf.Kernel.Structs.";
var structureNotes = new Dictionary<string, string>
{
    ["bpf_sock_tuple"] = "The size given to a socket lookup says which member is meant, so pass <c>in tuple.Ipv4</c> (12 bytes) or <c>in tuple.Ipv6</c> (36 bytes): <c>in tuple</c> is the 36 bytes of IPv6.",
    ["bpf_redir_neigh"] = "<c>Bpf.RedirectNeigh</c> with a size of 0 gives no next hop, and the kernel takes it from the packet's route.",
};
var helperStructText = new StringBuilder();
helperStructText.AppendLine("// <auto-generated>");
helperStructText.AppendLine($"// By eng/gen-helpers.cs from the structures of the kernel's include/uapi/linux/bpf.h that helpers take ({releases[0].Tag} to {newest.Tag}). Do not edit; rerun the generator.");
helperStructText.AppendLine("// The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
helperStructText.AppendLine("// </auto-generated>");
helperStructText.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
helperStructText.AppendLine("namespace Nbpf.Kernel.Structs;");
var headerTexts = releases.Select(r => (r.Version, Text: File.ReadAllText(r.Path))).ToList();
// A structure that grew is a size a kernel may be too old for, which the compiler warns about (NBPF5004): for each helper that takes one, which parameter is
// the size, and the sizes.
var grownText = new StringBuilder();
grownText.AppendLine("// <auto-generated>");
grownText.AppendLine($"// By eng/gen-helpers.cs from the structures of the kernel's include/uapi/linux/bpf.h that helpers take ({releases[0].Tag} to {newest.Tag}). Do not edit; rerun the generator.");
grownText.AppendLine("// The kernel headers are GPL-2.0 WITH Linux-syscall-note.");
grownText.AppendLine("// </auto-generated>");
grownText.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
grownText.AppendLine("namespace Nbpf.Compiler.Helpers;");
grownText.AppendLine();
grownText.AppendLine("internal static partial class HelperTable");
grownText.AppendLine("{");
grownText.AppendLine("    /// <summary>The size parameters of the helpers that take a structure which has had more than one size.</summary>");
grownText.AppendLine("    internal static readonly IReadOnlyList<GrownStructureArgument> GrownStructureArguments =");
grownText.AppendLine("    [");
foreach (var (structure, by) in helperStructures)
{
    var history = headerTexts.Select(h => (h.Version, Read: ReadFields(h.Text, structure))).Where(h => h.Read.Members.Count > 0).ToList();
    var (members, size) = history[^1].Read;
    var since = history[0].Version;

    // Every member by its path ("ipv4.saddr"): a release must not move one, and the first that has it is the one it is from.
    static IEnumerable<(string Path, HeaderField Field)> Paths(List<HeaderField> fields, string prefix) =>
        fields.SelectMany(f => f.Members is null ? [(prefix + f.Name, f)] : Paths(f.Members, prefix + f.Name + ".").Prepend((prefix + f.Name, f)));
    var added = new Dictionary<string, (HeaderField Field, (int Major, int Minor) Since)>();
    var sizes = new List<(int Size, (int Major, int Minor) Since)>();
    foreach (var (version, read) in history)
    {
        foreach (var (path, field) in Paths(read.Members, ""))
        {
            if (!added.TryGetValue(path, out var known))
                added[path] = (field, version);
            else if (known.Field.Offset != field.Offset || known.Field.Count != field.Count)
                return Fail($"{structure}.{path} is at byte {known.Field.Offset} and at {field.Offset} in Linux {version.Major}.{version.Minor}");
        }

        if (sizes.Count == 0 || sizes[^1].Size != read.Size)
        {
            if (sizes.Count > 0 && read.Size < sizes[^1].Size)
                return Fail($"struct {structure} shrank in Linux {version.Major}.{version.Minor}");
            sizes.Add((read.Size, version));
        }
    }

    foreach (var helper in sizes.Count > 1 ? by.Distinct() : [])
    {
        var declared = prototypes[helper].Parameters;
        for (var index = 0; index < declared.Length; index++)
        {
            if (!Regex.IsMatch(declared[index], $@"^(?:const )?struct {structure} \*\s*\w+$"))
                continue;
            if (index + 1 >= declared.Length || !Regex.IsMatch(ParameterName(declared[index + 1]), "(len|size|_sz|^sz)$"))
                return Fail($"{helper}: struct {structure} has had more than one size, and no size follows it; say in the generator how the helper is told which it has");
            grownText.AppendLine($"        new(\"bpf_{helper}\", {index + 1}, \"{structure}\", \"{Pascal(structure)}\", [{string.Join(", ", sizes.Select(s => $"(new({s.Since.Major}, {s.Since.Minor}), {s.Size})"))}]),");
        }
    }

    var comment = Regex.Match(headerTexts[^1].Text, @"/\*(?<c>(?:(?!\*/)[\s\S])*)\*/[ \t]*\n" + $@"struct {structure} \{{", RegexOptions.None);
    var says = comment.Success ? " The header says: " + Sentence(Xml(Regex.Replace(Regex.Replace(comment.Groups["c"].Value, @"\s*\n\s*\*?\s*", " "), @"\s+", " ").Trim())) : "";
    var takers = by.Distinct().Select(h => $"<c>bpf_{h}</c>").ToList();
    var who = takers.Count == 1 ? $"{takers[0]} takes" : $"{string.Join(", ", takers.Take(takers.Count - 1))} and {takers[^1]} take";
    var name = Pascal(structure);
    helperStructText.AppendLine();
    helperStructText.AppendLine($"/// <summary><c>struct {structure}</c>, {size} bytes, from Linux {since.Major}.{since.Minor}: what {who}, in memory of the program's own.{(structureNotes.TryGetValue(structure, out var note) ? " " + note : "")}{says}</summary>");
    Open(helperStructText, "", name, size);
    foreach (var (at, (bytes, release)) in sizes.Count > 1 ? sizes.Index() : [])
    {
        var until = at + 1 < sizes.Count ? $"from Linux {release.Major}.{release.Minor} until {sizes[at + 1].Since.Major}.{sizes[at + 1].Since.Minor} made it larger" : $"from Linux {release.Major}.{release.Minor} on, which is the whole of this type";
        helperStructText.AppendLine($"    /// <summary>The {bytes} bytes the structure was {until}. A kernel takes no size larger than its own, so give the one of the oldest kernel the program runs on to the helper's overload with a size.</summary>");
        helperStructText.AppendLine($"    public const uint SizeFromLinux{release.Major}_{release.Minor} = {bytes};");
        helperStructText.AppendLine();
    }

    Members(helperStructText, "    ", members, structure, "");
    helperStructText.Length -= Environment.NewLine.Length;
    helperStructText.AppendLine("}");

    void Members(StringBuilder into, string indent, List<HeaderField> fields, string kernelName, string prefix)
    {
        foreach (var field in fields)
        {
            var path = prefix + field.Name;
            var from = added[path].Since;
            var member = Pascal(field.Name);
            // Before the field's own comment stands what was said of it, or of the union it is in.
            var said = Xml($"{field.Above} {field.Comment}".Trim());
            var doc = $"<c>{kernelName}.{field.Name}</c> at byte {field.Offset}{(from == since ? "" : $", from Linux {from.Major}.{from.Minor}")}.{(said.Length > 0 ? " " + Sentence(said) : "")}";
            if (field.Members is not null)
            {
                var type = member + (field.Type == "union" ? "Union" : "Struct");
                into.AppendLine($"{indent}/// <summary>The {field.Type} of <c>{kernelName}.{field.Name}</c>, {field.Size} bytes.</summary>");
                Open(into, indent, type, field.Size);
                Members(into, indent + "    ", field.Members, $"{kernelName}.{field.Name}", path + ".");
                into.Length -= Environment.NewLine.Length;
                into.AppendLine($"{indent}}}");
                into.AppendLine();
                into.AppendLine($"{indent}/// <summary>{doc}</summary>");
                into.AppendLine($"{indent}[global::System.Runtime.InteropServices.FieldOffset({field.Offset})] public {type} {member};");
            }
            else if (field.Type.StartsWith("ptr:", StringComparison.Ordinal))
            {
                var target = field.Type[4..] == "void" ? "Void" : markers[field.Type[4..]];
                into.AppendLine($"{indent}/// <summary>{doc}</summary>");
                into.AppendLine($"{indent}[global::System.Runtime.InteropServices.FieldOffset({field.Offset})] public global::Nbpf.Kernel.KPtr<global::Nbpf.Kernel.Vmlinux.{target}> {member};");
            }
            else
            {
                var wire = field.Type.StartsWith("be", StringComparison.Ordinal) ? "__" + field.Type : null;
                var scalar = field.Type switch { "u8" => "byte", "s8" => "sbyte", "u16" or "be16" => "ushort", "s16" => "short", "u32" or "be32" => "uint", "s32" => "int", "s64" => "long", _ => "ulong" };
                if (wire is not null && field.Count == 1)
                {
                    into.AppendLine($"{indent}[global::System.Runtime.InteropServices.FieldOffset({field.Offset})] private {scalar} _{member};");
                    into.AppendLine($"{indent}/// <summary>{doc} A <c>{wire}</c>: big-endian in memory, read and written in host order.</summary>");
                    into.AppendLine($"{indent}public {scalar} {member} {{ readonly get => global::Nbpf.Kernel.NetworkOrder.ToHost(_{member}); set => _{member} = global::Nbpf.Kernel.NetworkOrder.ToNetwork(value); }}");
                }
                else
                {
                    var element = wire is null ? scalar : "global::Nbpf.Kernel.Be" + field.Type[2..];
                    into.AppendLine($"{indent}/// <summary>{doc}{(wire is null ? "" : $" <c>{wire}</c> elements.")}</summary>");
                    into.AppendLine($"{indent}[global::System.Runtime.InteropServices.FieldOffset({field.Offset})] public {(field.Count > 1 ? $"{Structs}Array{field.Count}<{element}>" : element)} {member};");
                }
            }

            into.AppendLine();
        }
    }
}

grownText.AppendLine("    ];");
grownText.AppendLine("}");

static void Open(StringBuilder into, string indent, string name, int size)
{
    into.AppendLine($"{indent}[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = {size}, Pack = 1)]");
    into.AppendLine($"{indent}[global::Nbpf.Kernel.KernelLayout({size})]");
    into.AppendLine($"{indent}public struct {name}");
    into.AppendLine($"{indent}{{");
}


static string Xml(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

static string Sentence(string text) => text.EndsWith('.') || text.EndsWith(':') ? text : text + ".";

var outputs = new (string Path, string Text)[]
{
    (Path.Combine(root, "src", "Nbpf.Kernel", "MapStructs.g.cs"), mapStructs.ToString()),
    (Path.Combine(root, "src", "Nbpf.Kernel.Types", "HelperStructs.g.cs"), helperStructText.ToString()),
    (output, text.ToString()),
    (helperNames, table.ToString()),
    (Path.Combine(root, "src", "Nbpf.Core", "Verifier", "MeasuredKernels.g.cs"), programs.ToString()),
    (Path.Combine(root, "src", "Nbpf.Compiler", "Helpers", "HelperStructureSizes.g.cs"), grownText.ToString()),
    (Path.Combine(root, "src", "Nbpf.Kernel", "Bpf.g.cs"), stubs.ToString()),
    (Path.Combine(root, "src", "Nbpf.Kernel.Types", "Helpers.g.cs"), typed.ToString()),
    (Path.Combine(root, "src", "Nbpf.Kernel", "Contexts.g.cs"), contextText.ToString()),
    (Path.Combine(root, "src", "Nbpf.Kernel", "Sockets.g.cs"), sockets.ToString()),
    (Path.Combine(root, "src", "Nbpf.Compiler", "Object", "ContextLayouts.g.cs"), layouts.ToString()),
    (Path.Combine(root, "src", "Nbpf.Kernel", "HelperFlags.g.cs"), flagText.ToString()),
    (Path.Combine(root, "src", "Nbpf.Kernel", "KernelConstants.g.cs"), constantsText.ToString()),
};

if (check)
{
    var stale = outputs.Where(o => !File.Exists(o.Path) || File.ReadAllText(o.Path) != o.Text).ToList();
    if (stale.Count > 0)
        return Fail($"out of date: {string.Join(", ", stale.Select(o => Path.GetRelativePath(root, o.Path)))}; rerun dotnet run eng/gen-helpers.cs");
    Console.WriteLine("helper tables are up to date");
    return 0;
}

foreach (var (path, content) in outputs)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, content);
}
Console.WriteLine($"wrote {outputs.Length} files: {helpers.Count - 1} helpers ({releases[0].Tag} to {newest.Tag}), {probeFiles.Count} probed kernels, {stubCount} Bpf.* stubs, {contextFieldCount} context fields, {usedFlagTypes.Count} flag enums");
return 0;

/// <summary>
/// The members of a structure of the header, with their offsets by the C layout rules, and its size: scalars, arrays, pointers (<c>__bpf_md_ptr</c>, type
/// <c>ptr:name</c>), padding bit-fields, the unnamed unions and structures, whose members are the structure's own, and the named ones (<c>struct { ... } ipv4;</c>),
/// which are one member with members of its own. <c>Comment</c> is the one on the member's line, <c>Above</c> what stands on lines of its own before it.
/// </summary>
static (List<HeaderField> Members, int Size) ReadFields(string header, string structure)
{
    var block = Regex.Match(header, @"^struct " + structure + @" \{\n(?<body>.*?)\n\}(?<attr>[^;\n]*);", RegexOptions.Singleline | RegexOptions.Multiline);
    if (!block.Success)
        return ([], 0);

    // Comments go out of the way first, each leaving its number on the line it starts on.
    var comments = new List<string>();
    var body = Regex.Replace(block.Groups["body"].Value, @"/\*(?<c>.*?)\*/", m =>
    {
        comments.Add(Regex.Replace(Regex.Replace(m.Groups["c"].Value, @"\s*\n\s*\*?\s*", " "), @"\s+", " ").Trim());
        return $" \u00A7{comments.Count - 1} ";
    }, RegexOptions.Singleline);
    var lines = body.Split('\n').Select(raw =>
    {
        var comment = Regex.Match(raw, "\u00A7(?<n>\\d+)");
        return (Text: Regex.Replace(raw, "\u00A7\\d+", "").Trim(), Comment: comment.Success ? comments[int.Parse(comment.Groups["n"].Value)] : "");
    }).Where(l => l.Text.Length > 0 || l.Comment.Length > 0).ToList();

    // `__attribute__((packed, aligned(2)))` after a closing brace: the alignment it asks for, in bits.
    static int? Aligned(string attributes) => Regex.Match(attributes, @"aligned\((?<n>\d+)\)") is { Success: true } a ? int.Parse(a.Groups["n"].Value) * 8 : null;

    var next = 0;
    var above = "";
    // The members of one aggregate from the current line to its closing brace: their offsets from its start, its size and alignment in bits, and the name
    // its closing brace gives it.
    (List<HeaderField> Members, int Bits, int Align, string Name) Aggregate(bool union)
    {
        var members = new List<HeaderField>();
        var (at, size, align) = (0, 0, 8);
        void Place(int width, int alignment, int count, Action<int> add)
        {
            var offset = union ? 0 : (at + alignment - 1) / alignment * alignment;
            add(offset);
            align = Math.Max(align, alignment);
            at = union ? 0 : offset + width * count;
            size = Math.Max(size, offset + width * count);
        }

        var name = "";
        while (next < lines.Count)
        {
            var (line, comment) = lines[next++];
            if (line.Length == 0)
            {
                above = $"{above} {comment}".Trim();
                continue;
            }

            if (line.StartsWith('}'))
            {
                var closing = Regex.Match(line, @"^\}\s*(?:__attribute__\(\((?<attr>.*)\)\))?\s*(?<name>\w*)\s*;?$");
                if (!closing.Success)
                    throw new InvalidOperationException($"{structure}: cannot read '{line}'");
                name = closing.Groups["name"].Value;
                align = Aligned(closing.Groups["attr"].Value) ?? align;
                above = "";
                break;
            }

            if (Regex.Match(line, @"^(?<kind>union|struct)\s*\{$") is { Success: true } nested)
            {
                above = $"{above} {comment}".Trim();
                var kind = nested.Groups["kind"].Value;
                var (inner, innerBits, innerAlign, innerName) = Aggregate(kind == "union");
                Place(innerBits, innerAlign, 1, offset =>
                {
                    if (innerName.Length == 0)
                        members.AddRange(inner.Select(m => m with { Offset = offset / 8 + m.Offset }));
                    else
                        members.Add(new HeaderField(innerName, kind, 1, offset / 8, "", "", innerBits / 8, inner));
                });
                continue;
            }

            // `__u32 :24;`, padding that takes bits and has no name.
            if (Regex.Match(line, @"^__(?:u|be)(?<w>8|16|32|64)\s*:\s*(?<n>\d+);$") is { Success: true } pad)
            {
                var bits = int.Parse(pad.Groups["n"].Value);
                Place(bits, 1, 1, _ => { });
                continue;
            }

            void Member(string member, string type, int width, int count)
            {
                var before = above;
                Place(width, width, count, offset => members.Add(new HeaderField(member, type, count, offset / 8, comment, before, width / 8 * count)));
                above = "";
            }

            // `__bpf_md_ptr(struct x *, name);` is a union of the pointer and a 64-bit integer.
            if (Regex.Match(line, @"^__bpf_md_ptr\((?:struct\s+)?(?<target>\w+)\s*\*,\s*(?<name>\w+)\);$") is { Success: true } pointer)
            {
                Member(pointer.Groups["name"].Value, "ptr:" + pointer.Groups["target"].Value, 64, 1);
                continue;
            }

            // The oldest headers wrote a context's pointers bare (`void *data;`): 64 bits, as BPF has them.
            if (Regex.Match(line, @"^(?:struct\s+)?(?<target>\w+)\s*\*\s*(?<name>\w+);$") is { Success: true } bare)
            {
                Member(bare.Groups["name"].Value, "ptr:" + bare.Groups["target"].Value, 64, 1);
                continue;
            }

            var field = Regex.Match(line, @"^__(?<kind>u|s|be)(?<w>8|16|32|64)\s+(?<name>\w+)(?:\[(?<n>\d+)\])?;$");
            if (!field.Success)
                throw new InvalidOperationException($"{structure}: cannot read '{line}'");
            Member(field.Groups["name"].Value, field.Groups["kind"].Value + field.Groups["w"].Value, int.Parse(field.Groups["w"].Value),
                field.Groups["n"].Success ? int.Parse(field.Groups["n"].Value) : 1);
        }

        return (members, (size + align - 1) / align * align, align, name);
    }

    var (result, total, alignment, _) = Aggregate(union: false);
    var outer = Aligned(block.Groups["attr"].Value) ?? alignment;
    return (result, (total + outer - 1) / outer * outer / 8);
}

/// <summary>Whether a form of a helper is the one for programs whose context is <c>struct</c> <paramref name="structure"/>.</summary>
static bool TakesContext(Prototype form, string structure) => form.Parameters.Length > 0 && form.Parameters[0].StartsWith($"struct {structure} *", StringComparison.Ordinal);

/// <summary>The C name of a prototype parameter: "u64 flags" is flags, "struct sk_buff *skb" is skb.</summary>
static string ParameterName(string parameter) => Regex.Match(parameter, @"(\w+)$").Groups[1].Value;

/// <summary>The C# name of a helper's method: skb_store_bytes is SkbStoreBytes.</summary>
static string HelperMethod(string helper) => string.Concat(helper.Split('_').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

/// <summary>The C# name of a structure's field: src_ip6 is SrcIp6.</summary>
static string Pascal(string name) => string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

/// <summary>The enums the headers define for the flags, modes and levels of helpers, each under a comment that names the helpers it is for.</summary>
static List<FlagEnum> ReadHelperEnums(string header, HashSet<string> helperNames)
{
    var result = new List<FlagEnum>();
    var order = 0;
    foreach (Match m in Regex.Matches(header, @"/\*(?<c>(?:(?!\*/).)*?)\*/\s*\nenum\s*(?<name>\w*)\s*\{(?<b>.*?)\n\};", RegexOptions.Singleline))
    {
        var comment = Regex.Replace(m.Groups["c"].Value, @"\s*\n\s*\*?\s*", " ").Trim();
        // The helpers are named in the first sentence: the rest explains the values.
        var sentenceEnd = Regex.Match(comment, @"\.(\s|$)");
        var sentence = sentenceEnd.Success ? comment[..sentenceEnd.Index] : comment;
        var lower = sentence.ToLowerInvariant();
        var parameter = lower.Contains("flags") ? "flags" : lower.StartsWith("mode for") ? "mode" : lower.Contains("level values") ? "level" : null;
        if (parameter is null)
            continue;

        var named = new List<string>();
        foreach (Match t in Regex.Matches(sentence, @"(?:BPF_FUNC_|\bbpf_)(?<n>[a-z0-9_]+)|\bBPF_(?<c>MAP_[A-Z]+_ELEM)\b"))
        {
            // `BPF_MAP_UPDATE_ELEM command` is the syscall's name for what the helper map_update_elem does with the same flags.
            var n = t.Groups["c"].Success ? t.Groups["c"].Value.ToLowerInvariant() : t.Groups["n"].Value;
            if (n.StartsWith("bpf_"))
                n = n["bpf_".Length..];
            if (helperNames.Contains(n) && !named.Contains(n))
                named.Add(n);
        }

        if (named.Count == 0)
            continue;

        var members = new List<(string Name, ulong Value)>();
        var known = new Dictionary<string, ulong>();
        ulong next = 0;
        foreach (var raw in m.Groups["b"].Value.Split('\n'))
        {
            var line = Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", ""), @"//.*$", "").Trim();
            var member = Regex.Match(line, @"^(?<n>[A-Z][A-Z0-9_]*)\s*(?:=\s*(?<v>[^,]+?))?\s*,?$");
            if (!member.Success)
                continue;
            var value = member.Groups["v"].Success ? EvalConst(member.Groups["v"].Value, known) : next;
            known[member.Groups["n"].Value] = value;
            members.Add((member.Groups["n"].Value, value));
            next = value + 1;
        }

        if (members.Count > 0)
        {
            var context = Regex.Match(sentence, @"\bin (?<context>bpf_\w+) context\b");
            result.Add(new FlagEnum(m.Groups["name"].Value, parameter, named, members, order++) { Context = context.Success ? context.Groups["context"].Value : null });
        }
    }

    return result;
}

/// <summary>A C constant expression as the headers write them: integers (hex, with ULL), <c>&lt;&lt;</c>, <c>|</c>, parentheses and earlier names.</summary>
static ulong EvalConst(string expression, Dictionary<string, ulong> known)
{
    var tokens = Regex.Matches(expression, @"0[xX][0-9a-fA-F]+[uUlL]*|\d+[uUlL]*|<<|-|\||\(|\)|[A-Z_][A-Z0-9_]*").Select(t => t.Value).ToList();
    var position = 0;
    ulong Primary()
    {
        var t = tokens[position++];
        if (t == "-")
            return unchecked(0 - Primary());
        if (t == "(")
        {
            var inner = Or();
            position++; // )
            return inner;
        }

        if (char.IsDigit(t[0]))
        {
            var digits = t.TrimEnd('u', 'U', 'l', 'L');
            return digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToUInt64(digits[2..], 16) : ulong.Parse(digits);
        }

        return known.TryGetValue(t, out var value) ? value : throw new InvalidOperationException($"unknown constant {t} in '{expression}'");
    }

    ulong Shift()
    {
        var value = Primary();
        while (position < tokens.Count && tokens[position] == "<<")
        {
            position++;
            value <<= (int)Primary();
        }

        return value;
    }

    ulong Or()
    {
        var value = Shift();
        while (position < tokens.Count && tokens[position] == "|")
        {
            position++;
            value |= Shift();
        }

        return value;
    }

    var result = Or();
    if (position != tokens.Count)
        throw new InvalidOperationException($"cannot read '{expression}'");
    return result;
}

/// <summary>The `#define PREFIX_NAME value` macros whose value is a plain integer (or a parenthesized one, as `(-1)`), as a FlagEnum with no helpers.</summary>
static FlagEnum ReadMacroEnum(string header, string prefix)
{
    var members = new List<(string Name, ulong Value)>();
    foreach (Match m in Regex.Matches(header, $@"^#define\s+(?<n>{prefix}[A-Z0-9_]+)\s+\(?\s*(?<v>-?\d+)\s*\)?(?:\s|$)", RegexOptions.Multiline))
        members.Add((m.Groups["n"].Value, unchecked((ulong)long.Parse(m.Groups["v"].Value))));
    return new FlagEnum("", "value", [], members, 0);
}

/// <summary>
/// The names that start with <paramref name="prefix"/> and have a plain number: `#define NAME 0x0800` and the enum members `NAME = 6,`, each with the
/// comment that follows it. `..._MAX` is a count, not a protocol, unless <paramref name="maxIsAName"/>: a socket option such as TCP_BPF_DELACK_MAX.
/// </summary>
static List<(string Name, ulong Value, string Comment)> ReadNumbers(string header, string prefix, bool maxIsAName = false)
{
    var found = new List<(string Name, ulong Value, string Comment)>();
    foreach (Match m in Regex.Matches(header, $@"^(?:#define[ \t]+(?<n>{prefix}[A-Z0-9_]+)[ \t]+|[ \t]*(?<n>{prefix}[A-Z0-9_]+)[ \t]*=[ \t]*)(?<v>0x[0-9a-fA-F]+|\d+)[ \t]*,?[ \t]*(?:/\*(?<c>(?:(?!\*/)[\s\S])*)\*/)?", RegexOptions.Multiline))
    {
        var name = m.Groups["n"].Value;
        if (!maxIsAName && name.EndsWith("_MAX", StringComparison.Ordinal))
            continue;
        var digits = m.Groups["v"].Value;
        var value = digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToUInt64(digits[2..], 16) : ulong.Parse(digits);
        var comment = Regex.Replace(m.Groups["c"].Value, @"[ \t]*\n[ \t]*\*?[ \t]*", " ");
        comment = Regex.Replace(comment, @"\s+", " ").Trim().Trim('*').Trim();
        found.Add((name, value, comment));
    }

    return found;
}

/// <summary>`enum name { ... };` as a FlagEnum with no helpers.</summary>
static FlagEnum? ReadNamedEnum(string header, string name)
{
    var m = Regex.Match(header, $@"^enum {name}\s*\{{(?<b>.*?)\n\}};", RegexOptions.Singleline | RegexOptions.Multiline);
    return m.Success ? new FlagEnum(name, "value", [], EnumMembers(m.Groups["b"].Value), 0) : null;
}

/// <summary>The anonymous enum that has the member <paramref name="member"/>.</summary>
static FlagEnum? ReadEnumWith(string header, string member)
{
    foreach (Match m in Regex.Matches(header, @"^enum\s*\{(?<b>[^}]*?)\n\};", RegexOptions.Multiline))
        if (Regex.IsMatch(m.Groups["b"].Value, $@"\b{member}\b"))
            return new FlagEnum("", "flags", [], EnumMembers(m.Groups["b"].Value), 0);
    return null;
}

/// <summary>The anonymous enum under a comment that contains <paramref name="comment"/>.</summary>
static FlagEnum? ReadCommentedEnum(string header, string comment)
{
    foreach (Match m in Regex.Matches(header, @"/\*(?<c>(?:(?!\*/).)*?)\*/\s*\nenum\s*(?<name>\w*)\s*\{(?<b>.*?)\n\};", RegexOptions.Singleline))
        if (Regex.Replace(m.Groups["c"].Value, @"\s*\n\s*\*?\s*", " ").Contains(comment, StringComparison.OrdinalIgnoreCase))
            return new FlagEnum(m.Groups["name"].Value, "flags", [], EnumMembers(m.Groups["b"].Value), 0);
    return null;
}

/// <summary>The members of an enum body, with values: explicit ones (C constant expressions), or the next integer.</summary>
static List<(string Name, ulong Value)> EnumMembers(string body)
{
    var members = new List<(string Name, ulong Value)>();
    var known = new Dictionary<string, ulong>();
    ulong next = 0;
    // Comments go first, whole: one that runs on to the next line would otherwise hide the member it follows.
    foreach (var raw in Regex.Replace(body, @"/\*.*?\*/", "", RegexOptions.Singleline).Split('\n'))
    {
        var line = Regex.Replace(raw, @"//.*$", "").Trim();
        var member = Regex.Match(line, @"^(?<n>[A-Z][A-Z0-9_]*)\s*(?:=\s*(?<v>[^,]+?))?\s*,?$");
        if (!member.Success)
            continue;
        var value = member.Groups["v"].Success ? EvalConst(member.Groups["v"].Value, known) : next;
        known[member.Groups["n"].Value] = value;
        members.Add((member.Groups["n"].Value, value));
        next = value + 1;
    }

    return members;
}

static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

static int Fail(string message)
{
    Console.Error.WriteLine($"gen-helpers: {message}");
    return 1;
}

static string FindRoot(string start)
{
    for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "nBPF.sln")))
            return dir.FullName;
    throw new InvalidOperationException("run from inside the nBPF checkout");
}

static (int Major, int Minor) Version(string tag)
{
    var parts = tag.TrimStart('v').Split('.');
    return (int.Parse(parts[0]), int.Parse(parts[1]));
}

static Dictionary<int, string> ReadEnum(string header)
{
    var result = new Dictionary<int, string>();

    // The mapper macro: `FN(name)` (id = position) or `FN(name, id, ##ctx)`.
    var macro = Regex.Match(header, @"#define\s+_{2,3}BPF_FUNC_MAPPER\([^)]*\)(?<body>(?:[^\n]*\\\n)*[^\n]*)");
    if (macro.Success)
    {
        var position = 0;
        foreach (Match m in Regex.Matches(macro.Groups["body"].Value, @"FN\(\s*(?<name>\w+)\s*(?:,\s*(?<id>\d+))?"))
        {
            var id = m.Groups["id"].Success ? int.Parse(m.Groups["id"].Value) : position;
            result[id] = m.Groups["name"].Value;
            position = id + 1;
        }
        return result;
    }

    // The plain enum of the first releases.
    var block = Regex.Match(header, @"enum bpf_func_id\s*\{(?<body>.*?)\n\};", RegexOptions.Singleline);
    if (!block.Success)
        return result;
    var next = 0;
    foreach (Match m in Regex.Matches(block.Groups["body"].Value, @"^\s*(?<name>__?BPF_FUNC_\w+|BPF_FUNC_\w+)\s*,", RegexOptions.Multiline))
    {
        var name = m.Groups["name"].Value;
        if (name.StartsWith("__"))
            continue; // __BPF_FUNC_MAX_ID
        result[next++] = name["BPF_FUNC_".Length..];
    }
    return result;
}

static Dictionary<string, List<Prototype>> ReadPrototypes(string header, HashSet<string> names)
{
    var result = new Dictionary<string, List<Prototype>>();
    var lines = header.Split('\n');
    const string Heading = @"^ \* (?<type>[A-Za-z_][\w \*]*?)\s*\*?\bbpf_(?<name>\w+)\((?<rest>.*)$";
    for (var i = 0; i < lines.Length; i++)
    {
        var m = Regex.Match(lines[i], Heading);
        if (!m.Success || !names.Contains(m.Groups["name"].Value))
            continue;

        // The prototype may continue on the next lines until its closing parenthesis.
        var rest = m.Groups["rest"].Value;
        var end = i + 1;
        while (!rest.TrimEnd().EndsWith(')') && end < lines.Length)
            rest += " " + lines[end++].TrimStart(' ', '*', '\t');
        // A heading is followed by its description: a sentence that names a helper with its parentheses is not one.
        if (end >= lines.Length || !Regex.IsMatch(lines[end], @"^ \*\s+Description\s*$"))
            continue;
        var description = new List<string>();
        for (var j = end + 1; j < lines.Length && lines[j].StartsWith(" *", StringComparison.Ordinal) && !lines[j].StartsWith(" */", StringComparison.Ordinal)
            && !(Regex.Match(lines[j], Heading) is { Success: true } next && names.Contains(next.Groups["name"].Value) && Regex.IsMatch(lines[j], @"\)\s*$|,\s*$")); j++)
            description.Add(lines[j][2..].Trim());
        var close = rest.LastIndexOf(')');
        var parameters = rest[..close].Split(',').Select(p => Regex.Replace(p.Trim(), @"\s+", " ")).Where(p => p.Length > 0 && p != "void").ToArray();

        // `void *bpf_x(...)`: the star belongs to the type.
        var prefix = lines[i][3..lines[i].IndexOf("bpf_" + m.Groups["name"].Value + "(", StringComparison.Ordinal)];
        if (!result.TryGetValue(m.Groups["name"].Value, out var found))
            result[m.Groups["name"].Value] = found = [];
        found.Add(new Prototype(Regex.Replace(prefix.Trim(), @"\s+", " "), parameters, Regex.Replace(string.Join(" ", description), @"\s+", " ")));
    }
    return result;
}

/// <summary>The helpers whose comment in the header warns that a call to them invalidates the checks done on packet pointers.</summary>
static HashSet<string> ReadPacketMovers(string header, HashSet<string> names)
{
    var result = new HashSet<string>();
    string? current = null;
    var comment = new System.Text.StringBuilder();
    void Close()
    {
        if (current is not null && Regex.Replace(comment.ToString(), @"\s+", " ").Contains("susceptible to change the underlying packet buffer", StringComparison.Ordinal))
            result.Add(current);
        comment.Clear();
    }
    foreach (var line in header.Split('\n'))
    {
        var m = Regex.Match(line, @"^ \* [A-Za-z_][\w \*]*?\s*\*?\bbpf_(?<name>\w+)\(");
        if (m.Success && names.Contains(m.Groups["name"].Value))
        {
            Close();
            current = m.Groups["name"].Value;
        }
        else
        {
            comment.Append(line.TrimStart(' ', '*', '\t')).Append(' ');
        }
    }

    Close();
    return result;
}

/// <summary>What a generated structure of the header is to a program: its context, what its context points to, or a socket it is given.</summary>
enum StructureKind
{
    Context,
    Pointee,
    Socket,
}

/// <summary>One documented form of a helper: what it returns, its parameters, and its description on one line.</summary>
sealed record Prototype(string ReturnType, string[] Parameters, string Description);

/// <summary>One enum of a helper's flags, mode or level, as a header defines it.</summary>
sealed class FlagEnum(string cName, string parameter, List<string> helpers, List<(string Name, ulong Value)> members, int order)
{
    /// <summary>The enum's C name when it has one (<c>bpf_adj_room_mode</c>), else empty.</summary>
    public string CName { get; } = cName;
    public string Parameter { get; } = parameter;
    public List<string> Helpers { get; } = helpers;
    public List<(string Name, ulong Value)> Members { get; } = members;
    public int Order { get; } = order;

    /// <summary>The context structure of the one form of the helper that takes these values, where the comment says ("flags in bpf_sk_lookup context"); else null.</summary>
    public string? Context { get; init; }

    /// <summary>The members of both, for a helper two enums are defined for.</summary>
    public FlagEnum Merge(FlagEnum other)
    {
        if (Context != other.Context)
            throw new InvalidOperationException($"{Members[0].Name} and {other.Members[0].Name} are of one parameter in different contexts");
        var merged = new List<(string Name, ulong Value)>(Members);
        foreach (var member in other.Members)
        {
            var known = merged.FindIndex(m => m.Name == member.Name);
            if (known < 0)
                merged.Add(member);
            else if (merged[known].Value != member.Value)
                throw new InvalidOperationException($"{member.Name} is {merged[known].Value} in one enum and {member.Value} in another");
        }

        return new FlagEnum(CName, Parameter, Helpers.Union(other.Helpers).ToList(), merged, Math.Min(Order, other.Order)) { Context = Context };
    }

    /// <summary>The C# type's name: a named enum's own (<c>bpf_adj_room_mode</c> is AdjRoomMode), else the helper's and the parameter's (SkbStoreBytesFlags).</summary>
    public string TypeName(string helper, List<string> sharing)
    {
        static string Pascal(string name) => string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
        if (CName.Length > 0)
            return Pascal(CName.StartsWith("bpf_") ? CName["bpf_".Length..] : CName);

        // Helpers that share an enum are named for what they share: the words they begin with (ringbuf_output, ringbuf_discard: Ringbuf), or the one whose name
        // the others contain (redirect, clone_redirect, redirect_map: redirect), else the first of them. "get", "set" and the like name nothing.
        var stem = helper;
        var words = sharing.Select(h => h.Split('_')).ToList();
        var common = 0;
        while (words.Count > 1 && words.All(w => w.Length > common && w[common] == words[0][common]))
            common++;
        if (common > 0 && !(common == 1 && words[0][0] is "get" or "set" or "skb" or "sk"))
            stem = string.Join("_", words[0].Take(common));
        else if (sharing.FirstOrDefault(h => sharing.All(other => other.Contains(h))) is { } contained)
            stem = contained;
        var suffix = char.ToUpperInvariant(Parameter[0]) + Parameter[1..];
        var type = Pascal(stem);
        return type.EndsWith(suffix, StringComparison.Ordinal) ? type : type + suffix;
    }

    /// <summary>How many characters of each member's name are the prefix they share (<c>BPF_F_</c>, or <c>BPF_F_ADJ_ROOM_</c>), cut at an underscore.</summary>
    public int StripPrefix()
    {
        var first = Members[0].Name;
        var common = first.Length;
        foreach (var member in Members)
        {
            var n = 0;
            while (n < common && n < member.Name.Length && member.Name[n] == first[n])
                n++;
            common = n;
        }

        var cut = first[..common].LastIndexOf('_') + 1;
        if (Members.Count == 1 || Members.Any(m => m.Name.Length <= cut))
            cut = first.StartsWith("BPF_F_") ? "BPF_F_".Length : first.StartsWith("BPF_") ? "BPF_".Length : 0;
        return cut;
    }
}

/// <summary>A member of a structure of the header: <c>Type</c> is <c>u8</c> to <c>be64</c>, <c>ptr:name</c>, or <c>struct</c> or <c>union</c> with <c>Members</c>.</summary>
sealed record HeaderField(string Name, string Type, int Count, int Offset, string Comment, string Above, int Size, List<HeaderField>? Members = null);
