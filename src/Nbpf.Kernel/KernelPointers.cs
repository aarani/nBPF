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
}

/// <summary>
/// The context of a tracepoint program: <c>R1</c>, a pointer to the tracepoint's arguments. Nothing reads
/// it yet; programs get at kernel data through <see cref="Bpf.CurrentTask"/>.
/// </summary>
public readonly ref struct TracepointContext;
