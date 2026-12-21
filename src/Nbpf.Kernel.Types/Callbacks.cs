namespace Nbpf.Kernel;

/// <summary>Run by <c>Vmlinux.FindVma</c> with the mapping that has the address. It returns 0 or 1. Give a static method by name.</summary>
[BpfCallback(0)]
public delegate long VmaCallback<TContext>(KPtr<Vmlinux.TaskStruct> task, KPtr<Vmlinux.VmAreaStruct> vma, ref TContext context) where TContext : unmanaged;

public static partial class Vmlinux
{
    /// <summary>
    /// <c>bpf_find_vma</c> (helper 180), added in Linux 5.17: calls <paramref name="callback"/> with the mapping of <paramref name="task"/> that has
    /// <paramref name="addr"/>. 0 when there was one, a negative error otherwise.
    /// </summary>
    [HelperStub("find_vma", "0,1,2,3,#0")]
    public static long FindVma<TContext>(KPtr<TaskStruct> task, ulong addr, VmaCallback<TContext> callback, ref TContext context) where TContext : unmanaged =>
        throw KernelOnly.Exception();
}
