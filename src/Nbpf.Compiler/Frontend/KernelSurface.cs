using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>
/// What the compiler knows about <c>Nbpf.Kernel</c>: which members are intrinsics (become IR
/// operations rather than calls), and which assemblies are the framework. One table, read by
/// both the restriction checker and the IR builder, so what is allowed and what is compiled
/// cannot drift apart.
/// </summary>
internal static class KernelSurface
{
    internal const string Assembly = "Nbpf.Kernel";

    /// <summary>The generated kernel types (Vmlinux.*), which are their own assembly so that nothing derived from the kernel's internals is in Nbpf.Kernel.</summary>
    internal const string TypesAssembly = "Nbpf.Kernel.Types";

    /// <summary>True for the assemblies that are the surface a program is written against: Nbpf.Kernel, the core types, and the group packages (Nbpf.Kernel.Types.Net, ...).</summary>
    internal static bool IsKernelAssembly(string? name) => name is Assembly or TypesAssembly || (name is not null && name.StartsWith(TypesAssembly + ".", StringComparison.Ordinal));

    /// <summary>Members of Nbpf.Kernel the builder lowers by name. <c>Bpf.*</c> is handled by prefix.</summary>
    internal static readonly IReadOnlySet<string> Intrinsics = new HashSet<string>
    {
        "Nbpf.Kernel.XdpContext::get_Packet",
        "Nbpf.Kernel.SkBuffContext::get_Packet",
        "Nbpf.Kernel.Vmlinux::Regs",
        "Nbpf.Kernel.Packet::TryRead",
        "Nbpf.Kernel.Packet::Has",
        "Nbpf.Kernel.Packet::RefAt",
        "Nbpf.Kernel.MapValue`1::get_IsNull",
        "Nbpf.Kernel.KPtr`1::get_IsNull",
        "Nbpf.Kernel.Vmlinux::CurrentTask",
        "Nbpf.Kernel.MapValue`1::get_Value",
        "Nbpf.Kernel.ArrayMap`2::Lookup",
        "Nbpf.Kernel.ArrayMap`2::Update",
        "Nbpf.Kernel.HashMap`2::Lookup",
        "Nbpf.Kernel.HashMap`2::Update",
        "Nbpf.Kernel.HashMap`2::Delete",
        "Nbpf.Kernel.ProgramArray::TailCall",
        "Nbpf.Kernel.RingBuffer::Output",
        "Nbpf.Kernel.RingBuffer::Reserve",
        "Nbpf.Kernel.RingBuffer::Submit",
        "Nbpf.Kernel.RingBuffer::Discard",
        "Nbpf.Kernel.Atomic::Add",
        "Nbpf.Kernel.Atomic::FetchAdd",
        "Nbpf.Kernel.NetworkOrder::ToHost",
        "Nbpf.Kernel.NetworkOrder::ToNetwork",
    };

    /// <summary>The class a call's declaring type names, with generic instantiations reduced to their definition.</summary>
    internal static NamedSig? OwnerOf(MethodRef method) => method.DeclaringType switch
    {
        NamedSig named => named,
        GenericInstSig generic => generic.Generic,
        _ => null,
    };

    /// <summary>True for a member the builder lowers by name (<c>Bpf.*</c> included).</summary>
    internal static bool IsIntrinsic(MethodRef method) =>
        OwnerOf(method) is { } owner && IsKernelAssembly(owner.Assembly)
        && (owner.FullName == "Nbpf.Kernel.Bpf" || Intrinsics.Contains($"{owner.FullName}::{method.Name}") || ContextFields.Find(method) is not null);

    /// <summary>The framework: never compiled, whatever is on the search path.</summary>
    internal static bool IsFrameworkAssembly(string? name) =>
        name is not null
        && (name.StartsWith("System", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.", StringComparison.Ordinal)
            || name is "mscorlib" or "netstandard" or "WindowsBase");
}
