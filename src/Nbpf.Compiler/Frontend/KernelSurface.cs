using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>The kinds of access to an inline array that C# emits.</summary>
internal enum InlineArrayAccess
{
    None,
    First,
    Element,

    /// <summary>A span over the array, which a variable index needs: not something a BPF program has.</summary>
    Span,
}

/// <summary>
/// What the compiler knows about <c>Nbpf.Kernel</c>: which members are intrinsics (become IR
/// operations rather than calls), and which assemblies are the framework. One table, read by
/// both the restriction checker and the IR builder, so what is allowed and what is compiled
/// cannot drift apart.
/// </summary>
internal static class KernelSurface
{
    internal const string Assembly = "Nbpf.Kernel";

    /// <summary>The context of a USDT program, whose members the compiler lowers to the methods of <see cref="UsdtRuntime"/>.</summary>
    internal const string UsdtContext = "Nbpf.Kernel.UsdtContext";

    /// <summary>The class of Nbpf.Kernel that reads USDT arguments: its methods are inlined, and its map is one of the object's.</summary>
    internal const string UsdtRuntime = "Nbpf.Kernel.UsdtRuntime";

    /// <summary>The generated kernel types (Vmlinux.*), which are their own assembly so that nothing derived from the kernel's internals is in Nbpf.Kernel.</summary>
    internal const string TypesAssembly = "Nbpf.Kernel.Types";

    /// <summary>True for the assemblies that are the surface a program is written against: Nbpf.Kernel, the core types, and the group packages (Nbpf.Kernel.Types.Net, ...).</summary>
    internal static bool IsKernelAssembly(string? name) => name is Assembly or TypesAssembly || (name is not null && name.StartsWith(TypesAssembly + ".", StringComparison.Ordinal));

    /// <summary>
    /// The maps a program indexes by key and the three operations they share, <c>Lookup</c>, <c>Update</c> and (where the map has keys to remove) <c>Delete</c>, which are
    /// the same helpers whatever the map's type; the type is only what the object's BTF says the map is (<c>BPF_MAP_TYPE_*</c>).
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, (MapKind Kind, int BpfType, bool Deletes)> KeyedMaps = new Dictionary<string, (MapKind, int, bool)>
    {
        ["Nbpf.Kernel.ArrayMap`2"] = (MapKind.Array, 2, false),
        ["Nbpf.Kernel.HashMap`2"] = (MapKind.Hash, 1, true),
        ["Nbpf.Kernel.PerCpuArrayMap`2"] = (MapKind.PerCpuArray, 6, false),
        ["Nbpf.Kernel.PerCpuHashMap`2"] = (MapKind.PerCpuHash, 5, true),
        ["Nbpf.Kernel.LruHashMap`2"] = (MapKind.LruHash, 9, true),
        ["Nbpf.Kernel.LruPerCpuHashMap`2"] = (MapKind.LruPerCpuHash, 10, true),
        ["Nbpf.Kernel.LpmTrieMap`2"] = (MapKind.LpmTrie, 11, true),
    };

    /// <summary>The maps that hold values in an order and have no keys: a queue and a stack, with the kernel type of each, and what they do (push, pop and peek, which are three helpers).</summary>
    internal static readonly IReadOnlyDictionary<string, (MapKind Kind, int BpfType)> SequenceMaps = new Dictionary<string, (MapKind, int)>
    {
        ["Nbpf.Kernel.QueueMap`1"] = (MapKind.Queue, 22),
        ["Nbpf.Kernel.StackMap`1"] = (MapKind.Stack, 23),
    };

    /// <summary>Members of Nbpf.Kernel the builder lowers by name. <c>Bpf.*</c> is handled by prefix.</summary>
    internal static readonly IReadOnlySet<string> Intrinsics = new HashSet<string>
    {
        "Nbpf.Kernel.UsdtContext::get_ArgCount",
        "Nbpf.Kernel.UsdtContext::get_Cookie",
        "Nbpf.Kernel.UsdtContext::Arg",
        "Nbpf.Kernel.UsdtContext::TryArg",
        "Nbpf.Kernel.UsdtRuntime::RegistersAddress",
        "Nbpf.Kernel.UsdtRuntime::ArgAt",
        "Nbpf.Kernel.Vmlinux::Regs",
        "Nbpf.Kernel.Bpf::KptrRead",
        "Nbpf.Kernel.FentryContext::Arg",
        "Nbpf.Kernel.FexitContext::Arg",
        "Nbpf.Kernel.FexitContext::get_ReturnValue",
        "Nbpf.Kernel.RawTracepointContext::Arg",
        "Nbpf.Kernel.FmodRetContext::Arg",
        "Nbpf.Kernel.FmodRetContext::get_ReturnValue",
        "Nbpf.Kernel.LsmContext::Arg",
        "Nbpf.Kernel.IteratorContext::get_Seq",
        "Nbpf.Kernel.IteratorContext::get_SessionId",
        "Nbpf.Kernel.IteratorContext::get_SequenceNumber",
        "Nbpf.Kernel.PerfEventContext::get_SamplePeriod",
        "Nbpf.Kernel.PerfEventContext::get_Address",
        "Nbpf.Kernel.PerfEventContext::get_InstructionPointer",
        "Nbpf.Kernel.PerfEventContext::get_StackPointer",
        "Nbpf.Kernel.PerfEventContext::get_FramePointer",
        "Nbpf.Kernel.PerfEventContext::Arg",
        "Nbpf.Kernel.Packet::TryRead",
        "Nbpf.Kernel.Packet::Has",
        "Nbpf.Kernel.Packet::RefAt",
        "Nbpf.Kernel.MapValue`1::get_IsNull",
        "Nbpf.Kernel.KPtr`1::get_IsNull",
        "Nbpf.Kernel.BpfSocket::get_IsNull",
        "Nbpf.Kernel.BpfTcpSocket::get_IsNull",
        "Nbpf.Kernel.PercpuPtr`1::get_IsNull",
        "Nbpf.Kernel.Vmlinux::CurrentTask",
        "Nbpf.Kernel.MapValue`1::get_Value",
        "Nbpf.Kernel.ProgramArray::TailCall",
        "Nbpf.Kernel.RingBuffer::Output",
        "Nbpf.Kernel.RingBuffer::Reserve",
        "Nbpf.Kernel.RingBuffer::Submit",
        "Nbpf.Kernel.RingBuffer::Discard",
        "Nbpf.Kernel.RingBuffer`1::Output",
        "Nbpf.Kernel.RingBuffer`1::Reserve",
        "Nbpf.Kernel.RingBuffer`1::Submit",
        "Nbpf.Kernel.RingBuffer`1::Discard",
        "Nbpf.Kernel.Atomic::Add",
        "Nbpf.Kernel.Atomic::FetchAdd",
        "Nbpf.Kernel.NetworkOrder::ToHost",
        "Nbpf.Kernel.NetworkOrder::ToNetwork",
    };

    /// <summary>
    /// What C# writes into the program's own assembly to index an <c>[InlineArray]</c> (an array of a kernel structure, <c>eth.HDest[1]</c>): with a constant
    /// index it asks for the element's reference, with any other for a span over the whole array, which it then indexes with a range check.
    /// </summary>
    internal static InlineArrayAccess InlineArray(MethodRef method) =>
        OwnerOf(method)?.FullName != "<PrivateImplementationDetails>"
            ? InlineArrayAccess.None
            : method.Name switch
            {
                "InlineArrayElementRef" or "InlineArrayElementRefReadOnly" => InlineArrayAccess.Element,
                "InlineArrayFirstElementRef" or "InlineArrayFirstElementRefReadOnly" => InlineArrayAccess.First,
                "InlineArrayAsSpan" or "InlineArrayAsReadOnlySpan" => InlineArrayAccess.Span,
                _ => InlineArrayAccess.None,
            };

    /// <summary>
    /// <c>Unsafe.SizeOf&lt;T&gt;()</c>, the one member of the framework a program may call: the size of a header (<c>14 + Unsafe.SizeOf&lt;Iphdr&gt;()</c>), a
    /// constant when compiled. (<c>sizeof(T)</c> needs <c>unsafe</c> code.)
    /// </summary>
    internal static bool IsSizeOf(MethodRef method) =>
        OwnerOf(method)?.FullName == "System.Runtime.CompilerServices.Unsafe" && method.Name == "SizeOf" && method.GenericArguments.Length == 1 && method.Signature.Parameters.IsEmpty;

    /// <summary>The ring buffer that carries one kind of event (its type argument); the untyped <c>RingBuffer</c> carries any.</summary>
    internal const string TypedRingBuffer = "Nbpf.Kernel.RingBuffer`1";

    /// <summary>The class a call's declaring type names, with generic instantiations reduced to their definition.</summary>
    internal static NamedSig? OwnerOf(MethodRef method) => method.DeclaringType switch
    {
        NamedSig named => named,
        GenericInstSig generic => generic.Generic,
        _ => null,
    };

    /// <summary>True for <c>Lookup</c>, <c>Update</c> or (where the map has one) <c>Delete</c> of a map indexed by a key.</summary>
    internal static bool IsKeyedMapMember(string owner, string member) =>
        KeyedMaps.TryGetValue(owner, out var keyed) && (member is "Lookup" or "Update" || (keyed.Deletes && member == "Delete"));

    /// <summary>True for <c>Push</c>, <c>Pop</c> or <c>Peek</c> of a queue or a stack.</summary>
    internal static bool IsSequenceMapMember(string owner, string member) => SequenceMaps.ContainsKey(owner) && member is "Push" or "Pop" or "Peek";

    /// <summary>True for a member the builder lowers by name (<c>Bpf.*</c> included).</summary>
    internal static bool IsIntrinsic(MethodRef method) =>
        OwnerOf(method) is { } owner && IsKernelAssembly(owner.Assembly)
        && (owner.FullName == "Nbpf.Kernel.Bpf" || IsKeyedMapMember(owner.FullName, method.Name) || IsSequenceMapMember(owner.FullName, method.Name) || MapSurface.IsIntrinsic(owner.FullName, method.Name) ||Intrinsics.Contains($"{owner.FullName}::{method.Name}") || ContextFields.Find(method) is not null || ContextFields.FindPacket(method) is not null || HelperStubs.Find(method) is not null);

    /// <summary>The framework: never compiled, whatever is on the search path.</summary>
    internal static bool IsFrameworkAssembly(string? name) =>
        name is not null
        && (name.StartsWith("System", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.", StringComparison.Ordinal)
            || name is "mscorlib" or "netstandard" or "WindowsBase");
}
