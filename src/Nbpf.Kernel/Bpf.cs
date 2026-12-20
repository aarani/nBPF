namespace Nbpf.Kernel;

/// <summary>
/// BPF helper calls, as PascalCase versions of the kernel's <c>bpf_*</c> names. The members are in
/// <c>Bpf.g.cs</c>, generated from the kernel's own headers by <c>eng/gen-helpers.cs</c>, so the
/// name, the number and the kernel release that added each helper are the kernel's. Only helpers whose
/// arguments and result are plain integers have a stub so far; the ones that take a map, a buffer or a
/// kernel object arrive with the types that describe them. A call to one the compiler's target kernel or
/// program type does not allow is a compile error that names the release it needs. Stubs: they throw on
/// the host.
/// </summary>
public static partial class Bpf
{
    /// <summary><c>bpf_get_current_task</c>, as a pointer to the running thread's <c>task_struct</c>. A raw
    /// address: every field read through it is a <c>bpf_probe_read_kernel</c> that cannot fault.</summary>
    public static KPtr<Vmlinux.TaskStruct> CurrentTask() => throw KernelOnly.Exception();
}
