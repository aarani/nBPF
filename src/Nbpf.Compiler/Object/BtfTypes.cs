using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using System.Reflection.Metadata;

namespace Nbpf.Compiler.Object;

/// <summary>Maps C# types to BTF types: integers by size and sign, enums as their underlying integer, structs by layout.</summary>
internal sealed class BtfTypes(BtfBuilder btf)
{
    private readonly Dictionary<string, int> _structs = [];
    private int _xdpMd;
    private int _skBuff;

    internal int Int32 => btf.Int("int", 4, true);

    /// <summary>The index type arrays in map definitions are given: libbpf's <c>__ARRAY_SIZE_TYPE__</c>.</summary>
    internal int ArrayIndex => btf.Int("__ARRAY_SIZE_TYPE__", 4, false);

    /// <summary>The BTF id for a C# type, or throws <see cref="NotSupportedException"/> for one with no BTF form here.</summary>
    internal int For(TypeSig type)
    {
        switch (type)
        {
            case ModifiedSig m:
                return For(m.Unmodified);
            case PrimitiveSig p:
                return p.Code switch
                {
                    PrimitiveTypeCode.Boolean => btf.Int("_Bool", 1, false, isBool: true),
                    PrimitiveTypeCode.Byte => btf.Int("unsigned char", 1, false),
                    PrimitiveTypeCode.SByte => btf.Int("signed char", 1, true),
                    PrimitiveTypeCode.Char or PrimitiveTypeCode.UInt16 => btf.Int("unsigned short", 2, false),
                    PrimitiveTypeCode.Int16 => btf.Int("short", 2, true),
                    PrimitiveTypeCode.Int32 => btf.Int("int", 4, true),
                    PrimitiveTypeCode.UInt32 => btf.Int("unsigned int", 4, false),
                    PrimitiveTypeCode.Int64 or PrimitiveTypeCode.IntPtr => btf.Int("long long", 8, true),
                    PrimitiveTypeCode.UInt64 or PrimitiveTypeCode.UIntPtr => btf.Int("unsigned long long", 8, false),
                    _ => throw new NotSupportedException($"'{type}' has no BTF type"),
                };
            case ByRefSig or PointerSig:
                var element = type is ByRefSig r ? r.Element : ((PointerSig)type).Element;
                return btf.Pointer(element is PrimitiveSig { Code: PrimitiveTypeCode.Void } ? 0 : For(element));
            case NamedSig named when TypeLayouts.EnumUnderlying(named) is { } underlying:
                return For(underlying);
            case NamedSig { IsValueType: true } named when TypeLayouts.Of(named, out _)?.Array is { } array:
                return Array(array);
            case NamedSig { IsValueType: true } named:
                return Struct(named);
            case GenericInstSig { Generic.FullName: "Nbpf.Kernel.KPtr`1" }:
                // A kernel pointer held in a structure: a `void *` as far as this object knows.
                return btf.Pointer(0);
            case GenericInstSig generic when TypeLayouts.Of(generic, out _)?.Array is { } array:
                return Array(array);
            // A list head or a tree root is opaque, under the kernel's name; what it holds is said by a tag on the member it is (Struct).
            case GenericInstSig { Generic.FullName: ListHead }:
                return Opaque("bpf_list_head", 16);
            case GenericInstSig { Generic.FullName: RbRoot }:
                return Opaque("bpf_rb_root", 16);
            case GenericInstSig { Generic.FullName: "Nbpf.Kernel.Kptr`1" or "Nbpf.Kernel.PercpuKptr`1" } kptr:
                // __kptr / __percpu_kptr: a pointer with that type tag to the object's type; a kernel structure is only its name, which the kernel finds in its BTF.
                var target = kptr.Arguments[0];
                var pointed = target is NamedSig kernel && KernelName(kernel) is { } kernelType ? btf.Struct(kernelType, 0, []) : For(target);
                return btf.Pointer(btf.TypeTag(kptr.Generic.FullName == "Nbpf.Kernel.Kptr`1" ? "kptr" : "percpu_kptr", pointed));
            default:
                throw new NotSupportedException($"'{type}' has no BTF type");
        }
    }

    private const string ListHead = "Nbpf.Kernel.BpfListHead`1", RbRoot = "Nbpf.Kernel.BpfRbRoot`1";

    private int Opaque(string name, int size) => _structs.TryGetValue(name, out var id) ? id : _structs[name] = btf.Struct(name, size, []);

    /// <summary>The type of an extern variable: a kernel structure is only its name, as in a kfunc's prototype.</summary>
    internal int Extern(TypeSig type) => type is NamedSig named && KernelName(named) is { } kernel ? Opaque(kernel, 0) : For(type);

    private int Array(InlineArrayLayout array) => btf.Array(For(array.Element), ArrayIndex, array.Length);

    private int Struct(NamedSig type)
    {
        if (_structs.TryGetValue(type.FullName, out var known))
            return known;

        var layout = TypeLayouts.Of(type, out var reason) ?? throw new NotSupportedException(reason);
        var fields = layout.Fields.OrderBy(f => f.Value.Offset).ToList();
        // The struct has its id before its members have their types: a pointer among them may lead back to it.
        var id = _structs[type.FullName] = btf.Struct(Name(type), layout.Size, fields.Select(f => new BtfMemberSpec(f.Key, 0, f.Value.Offset * 8)).ToList());
        for (var i = 0; i < fields.Count; i++)
            btf.SetMemberType(id, i, For(fields[i].Value.Type));

        // __contains(node type, member): what a list head or a tree root holds, on the member that it is.
        var component = 0;
        foreach (var field in layout.Fields.OrderBy(f => f.Value.Offset))
        {
            if (field.Value.Type is GenericInstSig { Generic.FullName: ListHead or RbRoot } holder && holder.Arguments[0] is NamedSig node)
            {
                var link = holder.Generic.FullName == ListHead ? "bpf_list_node" : "bpf_rb_node";
                var member = TypeLayouts.Of(node, out _)?.Fields.Where(f => f.Value.Type is NamedSig n && KernelName(n) == link).Select(f => f.Key).ToList() ?? [];
                if (member.Count != 1)
                    throw new NotSupportedException($"'{node}', which '{field.Key}' holds, needs exactly one field of the type for {link}");
                For(node); // the node type is in the BTF, under its name
                btf.DeclTag($"contains:{Name(node)}:{member[0]}", id, component);
            }

            component++;
        }

        return id;
    }

    /// <summary>The name of a structure in the BTF: the kernel's for one it knows by name (bpf_spin_lock, bpf_timer), which the verifier finds by it.</summary>
    private static string Name(NamedSig type) => KernelName(type) ?? type.DisplayName[(type.DisplayName.LastIndexOfAny(['.', '+']) + 1)..];

    private static string? KernelName(NamedSig type) => type.Definition is { } definition
        ? definition.Assembly.GetType(definition.Handle).CustomAttributes.FirstOrDefault(a => a.TypeName == "Nbpf.Kernel.KernelTypeAttribute")?.FixedArguments[0].Value as string
        : null;

    /// <summary><c>struct xdp_md</c>, the context an XDP program is given.</summary>
    internal int XdpMd()
    {
        if (_xdpMd != 0)
            return _xdpMd;

        var u32 = btf.Int("unsigned int", 4, false);
        string[] fields = ["data", "data_end", "data_meta", "ingress_ifindex", "rx_queue_index"];
        return _xdpMd = btf.Struct("xdp_md", 20, fields.Select((n, i) => new BtfMemberSpec(n, u32, i * 32)).ToList());
    }

    /// <summary>
    /// <c>struct __sk_buff</c>, the context a traffic control program is given, as the kernel's UAPI header (<c>linux/bpf.h</c>) lays it out. The kernel
    /// compares the context type of a program by its name, so the members are only here to be a faithful description; reading them is for the compiler's
    /// context access, which uses the offsets.
    /// </summary>
    internal int SkBuff()
    {
        if (_skBuff != 0)
            return _skBuff;

        var u32 = btf.Int("unsigned int", 4, false);
        var u64 = btf.Int("unsigned long long", 8, false);
        var u8 = btf.Int("unsigned char", 1, false);
        var members = new List<BtfMemberSpec>();
        void Add(string name, int type, int offset) => members.Add(new BtfMemberSpec(name, type, offset * 8));
        void Words(string name, int offset, int count) => Add(name, count == 1 ? u32 : btf.Array(u32, u32, count), offset);

        string[] leading = ["len", "pkt_type", "mark", "queue_mapping", "protocol", "vlan_present", "vlan_tci", "vlan_proto", "priority", "ingress_ifindex", "ifindex", "tc_index"];
        for (var i = 0; i < leading.Length; i++)
            Words(leading[i], i * 4, 1);
        Words("cb", 48, 5);
        Words("hash", 68, 1);
        Words("tc_classid", 72, 1);
        Words("data", 76, 1);
        Words("data_end", 80, 1);
        Words("napi_id", 84, 1);
        Words("family", 88, 1);
        Words("remote_ip4", 92, 1);
        Words("local_ip4", 96, 1);
        Words("remote_ip6", 100, 4);
        Words("local_ip6", 116, 4);
        Words("remote_port", 132, 1);
        Words("local_port", 136, 1);
        Words("data_meta", 140, 1);
        Add("flow_keys", u64, 144);
        Add("tstamp", u64, 152);
        Words("wire_len", 160, 1);
        Words("gso_segs", 164, 1);
        Add("sk", u64, 168);
        Words("gso_size", 176, 1);
        Add("tstamp_type", u8, 180);
        Add("hwtstamp", u64, 184);
        return _skBuff = btf.Struct("__sk_buff", 192, members);
    }
}
