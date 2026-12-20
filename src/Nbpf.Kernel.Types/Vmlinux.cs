namespace Nbpf.Kernel;

/// <summary>
/// Kernel types and their fields. The types and the field accessors (<c>task.Pid</c>) are in <c>Vmlinux.g.cs</c>, generated from
/// the pinned kernel BTF by <c>eng/gen-vmlinux.cs</c>, in PascalCase, with the kernel's own names in the attributes; what is
/// here is what a BTF cannot say.
/// </summary>
public static partial class Vmlinux
{
    /// <summary>
    /// <c>bpf_get_current_task</c>, as a pointer to the running thread's <c>task_struct</c>. A raw address: every
    /// field read through it is a <c>bpf_probe_read_kernel</c> that fails to zero, not to a fault. (A pointer-returning
    /// helper cannot be a <c>Bpf.*</c> stub, which are the helpers one to one, so these live here.)
    /// </summary>
    public static KPtr<TaskStruct> CurrentTask() => throw KernelOnly.Exception();
}
