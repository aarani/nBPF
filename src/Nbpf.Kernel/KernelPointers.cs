namespace Nbpf.Kernel;

/// <summary>
/// A pointer to a kernel structure, as a read-only handle. It has no dereference, no arithmetic and no
/// casts: a field is read through a generated accessor (<c>task.Pid</c>), which the compiler turns into a
/// CO-RE-relocated load. See COMPILER.md, "Kernel pointers (decision 9)". It exists only in compiled
/// code, where it is one 64-bit address.
/// </summary>
public readonly struct KPtr<T> where T : struct
{
    private readonly ulong _address;

    internal KPtr(ulong address) => _address = address;

    /// <summary>True when the kernel handed over a null pointer (a field that holds none, for example).</summary>
    public bool IsNull => _address == 0;
}

/// <summary>
/// Marks a kernel field accessor: the compiler lowers a read of this property to a load of
/// <see cref="Member"/> of <c>struct <see cref="Struct"/></c> at <see cref="Offset"/>, with a CO-RE
/// relocation so the offset is corrected for the kernel the program is loaded on. The C# type of the
/// property is the field's type. Generated for every field; the offset is the pinned kernel's, and only a
/// default.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Method)]
public sealed class KernelFieldAttribute(string structName, string member, int offset) : Attribute
{
    /// <summary>The kernel's name for the structure, as in BTF (<c>task_struct</c>).</summary>
    public string Struct { get; } = structName;

    /// <summary>The kernel's name for the member (<c>pid</c>).</summary>
    public string Member { get; } = member;

    /// <summary>The byte offset of the member in the pinned kernel.</summary>
    public int Offset { get; } = offset;

    /// <summary>For a member that is a pointer: the kernel's name for the structure it points to. The property then returns a <see cref="KPtr{T}"/>.</summary>
    public string? Pointee { get; init; }

    /// <summary>For a member whose type is an enum: the kernel's name for it. The property then returns the enum's integer type. It lets the object describe the member as an enum, which a strict CO-RE matcher compares with the kernel's.</summary>
    public string? Enum { get; init; }
}

/// <summary>
/// Marks an accessor for a structure embedded in another (<c>sk-&gt;__sk_common</c>): it reads nothing, and returns the address of
/// the member, which is how <c>&amp;sk-&gt;__sk_common</c> works in C. The address is corrected by the same CO-RE relocation as a read.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Method)]
public sealed class KernelFieldAddressAttribute(string structName, string member, int offset, string target) : Attribute
{
    /// <summary>The kernel's name for the containing structure.</summary>
    public string Struct { get; } = structName;

    /// <summary>The kernel's name for the member.</summary>
    public string Member { get; } = member;

    /// <summary>The byte offset of the member in the pinned kernel.</summary>
    public int Offset { get; } = offset;

    /// <summary>The kernel's name for the embedded structure's type.</summary>
    public string Target { get; } = target;
}

/// <summary>
/// Marks an accessor for an array member of a kernel structure (<c>char comm[16]</c>): a method that takes the index and reads that element,
/// <c>task.Comm(0)</c>. The element type is the method's return type, the array starts at <see cref="Offset"/> (corrected by the same CO-RE
/// relocation as a field), and an index outside the array reads what lies next to it, as in C: a probe read cannot fault.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class KernelFieldArrayAttribute(string structName, string member, int offset, int length) : Attribute
{
    /// <summary>The kernel's name for the containing structure.</summary>
    public string Struct { get; } = structName;

    /// <summary>The kernel's name for the member.</summary>
    public string Member { get; } = member;

    /// <summary>The byte offset of the array in the pinned kernel.</summary>
    public int Offset { get; } = offset;

    /// <summary>The number of elements in the pinned kernel.</summary>
    public int Length { get; } = length;

    /// <summary>For an array of structures: the kernel's name for the element type. The method then returns the address of the element, a <see cref="KPtr{T}"/>.</summary>
    public string? ElementStruct { get; init; }

    /// <summary>The size of one element of an array of structures, in the pinned kernel.</summary>
    public int ElementSize { get; init; }

    /// <summary>For an array of pointers: the kernel's name for what they point to (<c>void</c> for anything that is not a structure). The method then returns the pointer read from the element.</summary>
    public string? ElementPointee { get; init; }

    /// <summary>For an array of enums: the kernel's name for the enum.</summary>
    public string? ElementEnum { get; init; }
}

/// <summary>
/// Marks an accessor for a bit-field (<c>unsigned in_execve:1</c>): the compiler reads the smallest naturally aligned unit that holds it and
/// shifts the field out, with the byte offset, byte size and both shifts as CO-RE relocations, which is how libbpf reads one. The property's
/// type is the field's declared type.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class KernelFieldBitsAttribute(string structName, string member, int bitOffset, int bitSize) : Attribute
{
    /// <summary>The kernel's name for the containing structure.</summary>
    public string Struct { get; } = structName;

    /// <summary>The kernel's name for the member.</summary>
    public string Member { get; } = member;

    /// <summary>The offset of the field's first bit from the start of the structure, in the pinned kernel.</summary>
    public int BitOffset { get; } = bitOffset;

    /// <summary>The width of the field in bits.</summary>
    public int BitSize { get; } = bitSize;
}

/// <summary>The kernel's own name for the structure a generated marker type stands for (<c>sock</c> for <c>Vmlinux.Sock</c>), which a program's typed arguments are checked against.</summary>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class KernelTypeAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>
/// The context of a tracepoint program that reads none of its event's fields. A program that does takes the event's own type instead, from
/// <c>Nbpf.Kernel.Types.Tracepoints</c>; kernel data is also reached through <c>Vmlinux.CurrentTask()</c>.
/// </summary>
public readonly ref struct TracepointContext;

/// <summary>
/// Marks a value type of <c>Nbpf.Kernel.Structs</c>, a kernel structure's layout, with the structure's size in the pinned kernel. The skeleton generator
/// gives a map's value this very type on the host when the object's structure has its name, its size and its members.
/// </summary>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class KernelLayoutAttribute(int size) : Attribute
{
    /// <summary>The structure's size in bytes.</summary>
    public int Size { get; } = size;
}

/// <summary>
/// Marks a method that tells whether a member exists in the kernel the program runs on: the compiler lowers a call to a CO-RE "field exists" relocation
/// (<c>FIELD_EXISTS</c>), which the loader replaces with 1 where <see cref="Struct"/> has a member called <see cref="Member"/>, else 0. The verifier then knows the answer,
/// so the branch on it that is not taken is never explored: that is how one object reads the registers of both x86_64 and arm64.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class KernelFieldExistsAttribute(string structName, string member, int offset) : Attribute
{
    public string Struct { get; } = structName;
    public string Member { get; } = member;

    /// <summary>The offset the member has in the kernel the types were generated from; the local type needs one, and the loader's answer does not depend on it.</summary>
    public int Offset { get; } = offset;
}

