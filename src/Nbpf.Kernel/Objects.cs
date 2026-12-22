using System.Runtime.InteropServices;

namespace Nbpf.Kernel;

/// <summary>
/// The head of a linked list of allocated <typeparamref name="T"/> objects (<c>struct bpf_list_head</c>), a field of a map value next to the
/// <see cref="BpfSpinLock"/> that guards it. <typeparamref name="T"/> has one <see cref="BpfListNode"/> field, which links them.
/// </summary>
[KernelType("bpf_list_head")]
[StructLayout(LayoutKind.Sequential)]
public struct BpfListHead<T> where T : unmanaged
{
    private ulong _opaque0, _opaque1;
}

/// <summary>The link of an object in a list (<c>struct bpf_list_node</c>), a field of the object.</summary>
[KernelType("bpf_list_node")]
[StructLayout(LayoutKind.Sequential)]
public struct BpfListNode
{
    private ulong _opaque0, _opaque1, _opaque2;
}

/// <summary>
/// The root of a red-black tree of allocated <typeparamref name="T"/> objects (<c>struct bpf_rb_root</c>), a field of a map value next to the
/// <see cref="BpfSpinLock"/> that guards it. <typeparamref name="T"/> has one <see cref="BpfRbNode"/> field.
/// </summary>
[KernelType("bpf_rb_root")]
[StructLayout(LayoutKind.Sequential)]
public struct BpfRbRoot<T> where T : unmanaged
{
    private ulong _opaque0, _opaque1;
}

/// <summary>The link of an object in a red-black tree (<c>struct bpf_rb_node</c>), a field of the object.</summary>
[KernelType("bpf_rb_node")]
[StructLayout(LayoutKind.Sequential)]
public struct BpfRbNode
{
    private ulong _opaque0, _opaque1, _opaque2, _opaque3;
}

/// <summary>A reference count in an object (<c>struct bpf_refcount</c>), so that it can be in a list and a tree at once (<c>bpf_refcount_acquire</c>).</summary>
[KernelType("bpf_refcount")]
[StructLayout(LayoutKind.Sequential)]
public struct BpfRefcount
{
    private uint _opaque;
}

/// <summary>
/// A pointer a map value keeps to an allocated object or a kernel structure (<c>__kptr</c>), taken out and put back with <c>Bpf.KptrXchg</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct Kptr<T> where T : struct
{
    private ulong _address;
}

/// <summary>
/// A per-CPU object a map value keeps (<c>__percpu_kptr</c>, Linux 6.6). The kernel reaches a CPU's copy only through one kept like this: put the object in with
/// <c>Bpf.KptrXchg</c> and read it with <c>Bpf.KptrRead</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PercpuKptr<T> where T : unmanaged
{
    private ulong _address;
}

/// <summary>
/// A per-CPU object (<c>bpf_percpu_obj_new</c>) or a per-CPU variable of the kernel (declared <see cref="KsymAttribute"/>): reach one CPU's copy with
/// <c>Bpf.ThisCpuPtr</c> or <c>Bpf.PerCpuPtr</c>, a kernel structure's with <c>Bpf.ThisCpuStruct</c> or <c>Bpf.PerCpuStruct</c>.
/// </summary>
public readonly struct PercpuPtr<T> where T : unmanaged
{
    public bool IsNull => throw KernelOnly.Exception();
}

/// <summary>
/// A variable of the running kernel (<c>extern ... __ksym</c>): a static field of the object, named as the variable is, that the loader points at it. Only
/// per-CPU variables are declared so far, as a <see cref="PercpuPtr{T}"/> of the variable's type: an integer, or a kernel structure.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class KsymAttribute : Attribute
{
}
