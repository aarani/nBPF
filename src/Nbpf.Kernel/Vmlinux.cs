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
