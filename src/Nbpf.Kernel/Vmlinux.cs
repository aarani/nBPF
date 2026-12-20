namespace Nbpf.Kernel;

/// <summary>
/// Kernel types and their fields. Hand-written for now, with the two fields the first CO-RE
/// program reads; the rest is generated from the pinned kernel BTF (COMPILER.md, decisions 10 and 11), in
/// PascalCase, with the kernel's own names in the attributes. The offsets are Ubuntu 6.8's.
/// </summary>
public static class Vmlinux
{
    /// <summary><c>struct task_struct</c>.</summary>
    public struct TaskStruct;

    /// <summary>
    /// <c>bpf_get_current_task</c>, as a pointer to the running thread's <c>task_struct</c>. A raw address: every
    /// field read through it is a <c>bpf_probe_read_kernel</c> that fails to zero, not to a fault. (A pointer-returning
    /// helper cannot be a <c>Bpf.*</c> stub, which are the helpers one to one, so these live here.)
    /// </summary>
    public static KPtr<TaskStruct> CurrentTask() => throw KernelOnly.Exception();

    extension(KPtr<TaskStruct> task)
    {
        /// <summary><c>task_struct.pid</c>: the thread id.</summary>
        [KernelField("task_struct", "pid", 2464)]
        public int Pid => throw KernelOnly.Exception();

        /// <summary><c>task_struct.tgid</c>: the process id.</summary>
        [KernelField("task_struct", "tgid", 2468)]
        public int Tgid => throw KernelOnly.Exception();
    }
}
