namespace Nbpf.Kernel;

/// <summary>Run by <c>Vmlinux.FindVma</c> with the mapping that has the address. It returns 0 or 1. Give a static method by name.</summary>
[BpfCallback(0)]
public delegate long VmaCallback<TContext>(KPtr<Vmlinux.TaskStruct> task, KPtr<Vmlinux.VmAreaStruct> vma, ref TContext context) where TContext : unmanaged;

public static partial class Vmlinux
{
    /// <summary>
    /// <c>bpf_snprintf_btf</c> (helper 149), added in Linux 5.10: writes what <paramref name="value"/> points to into <paramref name="buffer"/> as C would declare it
    /// (<c>(struct task_struct){.state = ...}</c>), from the kernel's BTF. The result is the length the text needs, or a negative error.
    /// </summary>
    [HelperStub("snprintf_btf", "0,s0,b1,#16,2")]
    public static long SnprintfBtf<TBuffer, T>(ref TBuffer buffer, KPtr<T> value, ulong flags) where TBuffer : unmanaged where T : struct => throw KernelOnly.Exception();

    /// <summary>
    /// <c>bpf_seq_printf_btf</c> (helper 150), added in Linux 5.10: writes what <paramref name="value"/> points to, as C would declare it, to what the host reads
    /// from an iterator. <paramref name="flags"/> are those of <see cref="SnprintfBtfFlags"/>. 0, or a negative error.
    /// </summary>
    [HelperStub("seq_printf_btf", "0,b1,#16,2")]
    public static long SeqPrintfBtf<T>(SeqOutput seq, KPtr<T> value, ulong flags) where T : struct => throw KernelOnly.Exception();

    /// <summary>
    /// <c>bpf_find_vma</c> (helper 180), added in Linux 5.17: calls <paramref name="callback"/> with the mapping of <paramref name="task"/> that has
    /// <paramref name="addr"/>. 0 when there was one, a negative error otherwise.
    /// </summary>
    [HelperStub("find_vma", "0,1,2,3,#0")]
    public static long FindVma<TContext>(KPtr<TaskStruct> task, ulong addr, VmaCallback<TContext> callback, ref TContext context) where TContext : unmanaged =>
        throw KernelOnly.Exception();
}
