namespace Nbpf.Kernel;

/// <summary>
/// BPF helper calls, as PascalCase versions of the kernel's <c>bpf_*</c> names. Only a
/// sample is declared here; the full set is generated, with the kernel version and
/// program types each one needs, by milestone M7 of COMPILER.md. Stubs: they throw on
/// the host.
/// </summary>
public static class Bpf
{
    /// <summary><c>bpf_ktime_get_ns</c>: nanoseconds since boot.</summary>
    public static ulong KtimeGetNs() => throw KernelOnly.Exception();

    /// <summary><c>bpf_get_current_pid_tgid</c>: tgid in the high 32 bits, pid in the low 32.</summary>
    public static ulong GetCurrentPidTgid() => throw KernelOnly.Exception();

    /// <summary><c>bpf_get_smp_processor_id</c>: the CPU the program runs on.</summary>
    public static uint GetSmpProcessorId() => throw KernelOnly.Exception();
}
