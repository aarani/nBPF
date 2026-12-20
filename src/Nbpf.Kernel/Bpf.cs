namespace Nbpf.Kernel;

/// <summary>
/// BPF helper calls, as PascalCase versions of the kernel's <c>bpf_*</c> names. The members are in
/// <c>Bpf.g.cs</c>, generated from the kernel's own headers by <c>eng/gen-helpers.cs</c>, so the
/// name, the number and the kernel release that added each helper are the kernel's. The helpers whose
/// arguments and result are plain integers are generated; the ones that take a buffer on the stack are
/// written here (the size is the buffer type's, never a number to get wrong); the ones that take a map, a
/// kernel object or a program type's context arrive with the types that describe them. A call to one the compiler's target kernel or
/// program type does not allow is a compile error that names the release it needs. Stubs: they throw on
/// the host.
/// </summary>
public static partial class Bpf
{
    /// <summary>
    /// <c>bpf_get_current_comm</c> (helper 16), added in Linux 4.2: copies the name of the running task (<c>task_struct.comm</c>, up to 16 bytes
    /// and padded with zero bytes) into <paramref name="buffer"/>, which is as large as the type <typeparamref name="T"/> says. Returns 0, or a
    /// negative error. A buffer larger than the name is zeroed after it; a smaller one gets the name cut short and a terminating zero.
    /// </summary>
    /// <seealso href="https://docs.ebpf.io/linux/helper-function/bpf_get_current_comm/"/>
    public static long GetCurrentComm<T>(ref T buffer) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>
    /// <c>bpf_skb_load_bytes</c> (helper 26), added in Linux 4.5: copies <c>sizeof(T)</c> bytes of the packet, from <paramref name="offset"/>, into <paramref name="to"/>.
    /// It reads from anywhere in the packet, including the parts a direct access cannot reach (a fragment of a non-linear one). Returns 0, or a negative
    /// error (the offset is past the packet's end; <paramref name="to"/> is zeroed then).
    /// </summary>
    /// <seealso href="https://docs.ebpf.io/linux/helper-function/bpf_skb_load_bytes/"/>
    public static long SkbLoadBytes<T>(SkBuffContext skb, uint offset, ref T to) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>
    /// <c>bpf_csum_diff</c> (helper 28), added in Linux 4.6: the 32-bit ones'-complement sum of the 32-bit words of <paramref name="data"/>,
    /// starting from <paramref name="seed"/> (fold it to 16 bits for an Internet checksum), or a negative error. The size of <typeparamref name="T"/> must be a multiple of 4.
    /// </summary>
    /// <seealso href="https://docs.ebpf.io/linux/helper-function/bpf_csum_diff/"/>
    public static long CsumDiff<T>(in T data, uint seed) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>
    /// <c>bpf_csum_diff</c> (helper 28), added in Linux 4.6: the checksum after the words of <paramref name="from"/> are replaced by those of
    /// <paramref name="to"/>, starting from <paramref name="seed"/> (the incremental update of a header checksum), or a negative error. Both sizes must be multiples of 4.
    /// </summary>
    /// <seealso href="https://docs.ebpf.io/linux/helper-function/bpf_csum_diff/"/>
    public static long CsumDiff<TFrom, TTo>(in TFrom from, in TTo to, uint seed) where TFrom : unmanaged where TTo : unmanaged => throw KernelOnly.Exception();
}
