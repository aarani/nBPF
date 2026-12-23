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

    /// <summary>A line in the kernel's trace pipe (<c>/sys/kernel/tracing/trace_pipe</c>), for debugging (<c>bpf_trace_printk</c>). <paramref name="format"/> is a literal with the kernel's <c>printk</c> conversions.</summary>
    [HelperStub("trace_printk", "t0,n0")]
    public static long TracePrintk(string format) => throw KernelOnly.Exception();

    /// <summary>A line in the kernel's trace pipe (<c>/sys/kernel/tracing/trace_pipe</c>), for debugging (<c>bpf_trace_printk</c>). <paramref name="format"/> is a literal with the kernel's <c>printk</c> conversions.</summary>
    [HelperStub("trace_printk", "t0,n0,1")]
    public static long TracePrintk(string format, long a) => throw KernelOnly.Exception();

    /// <summary>A line in the kernel's trace pipe (<c>/sys/kernel/tracing/trace_pipe</c>), for debugging (<c>bpf_trace_printk</c>). <paramref name="format"/> is a literal with the kernel's <c>printk</c> conversions.</summary>
    [HelperStub("trace_printk", "t0,n0,1,2")]
    public static long TracePrintk(string format, long a, long b) => throw KernelOnly.Exception();

    /// <summary>A line in the kernel's trace pipe (<c>/sys/kernel/tracing/trace_pipe</c>), for debugging (<c>bpf_trace_printk</c>). <paramref name="format"/> is a literal with the kernel's <c>printk</c> conversions.</summary>
    [HelperStub("trace_printk", "t0,n0,1,2,3")]
    public static long TracePrintk(string format, long a, long b, long c) => throw KernelOnly.Exception();

    /// <summary>A line in the kernel's trace pipe (<c>/sys/kernel/tracing/trace_pipe</c>), for debugging (<c>bpf_trace_vprintk</c>, Linux 5.16). <paramref name="format"/> is a literal with the kernel's <c>printk</c> conversions.</summary>
    [HelperStub("trace_vprintk", "t0,n0,v1,z")]
    public static long TracePrintk(string format, long a, long b, long c, long d) => throw KernelOnly.Exception();

    /// <summary>A line in the kernel's trace pipe (<c>/sys/kernel/tracing/trace_pipe</c>), for debugging (<c>bpf_trace_vprintk</c>, Linux 5.16). <paramref name="format"/> is a literal with the kernel's <c>printk</c> conversions.</summary>
    [HelperStub("trace_vprintk", "t0,n0,v1,z")]
    public static long TracePrintk(string format, long a, long b, long c, long d, long e) => throw KernelOnly.Exception();

    /// <summary>A line in the kernel's trace pipe (<c>/sys/kernel/tracing/trace_pipe</c>), for debugging (<c>bpf_trace_vprintk</c>, Linux 5.16). <paramref name="format"/> is a literal with the kernel's <c>printk</c> conversions.</summary>
    [HelperStub("trace_vprintk", "t0,n0,v1,z")]
    public static long TracePrintk(string format, long a, long b, long c, long d, long e, long f) => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments into <paramref name="buffer"/> (<c>bpf_snprintf</c>, Linux 5.13): the result is the length the text needs, NUL included.</summary>
    [HelperStub("snprintf", "0,s0,t1,v2,z")]
    public static long Snprintf<T>(ref T buffer, string format) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments into <paramref name="buffer"/> (<c>bpf_snprintf</c>, Linux 5.13): the result is the length the text needs, NUL included.</summary>
    [HelperStub("snprintf", "0,s0,t1,v2,z")]
    public static long Snprintf<T>(ref T buffer, string format, long a) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments into <paramref name="buffer"/> (<c>bpf_snprintf</c>, Linux 5.13): the result is the length the text needs, NUL included.</summary>
    [HelperStub("snprintf", "0,s0,t1,v2,z")]
    public static long Snprintf<T>(ref T buffer, string format, long a, long b) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments into <paramref name="buffer"/> (<c>bpf_snprintf</c>, Linux 5.13): the result is the length the text needs, NUL included.</summary>
    [HelperStub("snprintf", "0,s0,t1,v2,z")]
    public static long Snprintf<T>(ref T buffer, string format, long a, long b, long c) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments into <paramref name="buffer"/> (<c>bpf_snprintf</c>, Linux 5.13): the result is the length the text needs, NUL included.</summary>
    [HelperStub("snprintf", "0,s0,t1,v2,z")]
    public static long Snprintf<T>(ref T buffer, string format, long a, long b, long c, long d) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments into <paramref name="buffer"/> (<c>bpf_snprintf</c>, Linux 5.13): the result is the length the text needs, NUL included.</summary>
    [HelperStub("snprintf", "0,s0,t1,v2,z")]
    public static long Snprintf<T>(ref T buffer, string format, long a, long b, long c, long d, long e) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments into <paramref name="buffer"/> (<c>bpf_snprintf</c>, Linux 5.13): the result is the length the text needs, NUL included.</summary>
    [HelperStub("snprintf", "0,s0,t1,v2,z")]
    public static long Snprintf<T>(ref T buffer, string format, long a, long b, long c, long d, long e, long f) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments to what the host reads from an iterator (<c>bpf_seq_printf</c>, Linux 5.8): 0, or a negative error where the buffer is full.</summary>
    [HelperStub("seq_printf", "0,t1,n1,v2,z")]
    public static long SeqPrintf(SeqOutput seq, string format) => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments to what the host reads from an iterator (<c>bpf_seq_printf</c>, Linux 5.8): 0, or a negative error where the buffer is full.</summary>
    [HelperStub("seq_printf", "0,t1,n1,v2,z")]
    public static long SeqPrintf(SeqOutput seq, string format, long a) => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments to what the host reads from an iterator (<c>bpf_seq_printf</c>, Linux 5.8): 0, or a negative error where the buffer is full.</summary>
    [HelperStub("seq_printf", "0,t1,n1,v2,z")]
    public static long SeqPrintf(SeqOutput seq, string format, long a, long b) => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments to what the host reads from an iterator (<c>bpf_seq_printf</c>, Linux 5.8): 0, or a negative error where the buffer is full.</summary>
    [HelperStub("seq_printf", "0,t1,n1,v2,z")]
    public static long SeqPrintf(SeqOutput seq, string format, long a, long b, long c) => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments to what the host reads from an iterator (<c>bpf_seq_printf</c>, Linux 5.8): 0, or a negative error where the buffer is full.</summary>
    [HelperStub("seq_printf", "0,t1,n1,v2,z")]
    public static long SeqPrintf(SeqOutput seq, string format, long a, long b, long c, long d) => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments to what the host reads from an iterator (<c>bpf_seq_printf</c>, Linux 5.8): 0, or a negative error where the buffer is full.</summary>
    [HelperStub("seq_printf", "0,t1,n1,v2,z")]
    public static long SeqPrintf(SeqOutput seq, string format, long a, long b, long c, long d, long e) => throw KernelOnly.Exception();

    /// <summary>Writes <paramref name="format"/>, a literal, with its arguments to what the host reads from an iterator (<c>bpf_seq_printf</c>, Linux 5.8): 0, or a negative error where the buffer is full.</summary>
    [HelperStub("seq_printf", "0,t1,n1,v2,z")]
    public static long SeqPrintf(SeqOutput seq, string format, long a, long b, long c, long d, long e, long f) => throw KernelOnly.Exception();

    /// <summary>Compares <paramref name="s1"/>, a NUL-terminated string in a buffer, with a literal as C's <c>strncmp</c> does, looking no further than the buffer's size (<c>bpf_strncmp</c>, Linux 5.17).</summary>
    [HelperStub("strncmp", "0,s0,t1")]
    public static long Strncmp<T>(in T s1, string s2) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>
    /// Calls <paramref name="callback"/> <paramref name="count"/> times at most, with the index of each (<c>bpf_loop</c>, Linux 5.17): a loop the verifier does not
    /// have to walk, so <paramref name="count"/> may be large and need not be a constant. The result is how many times it was called, or a negative error.
    /// </summary>
    [HelperStub("loop", "0,1,2,#0")]
    public static long Loop<TContext>(uint count, LoopCallback<TContext> callback, ref TContext context) where TContext : unmanaged => throw KernelOnly.Exception();

    /// <summary>Puts <paramref name="obj"/> in <paramref name="field"/> and takes what was there, null at first (<c>bpf_kptr_xchg</c>, Linux 6.1).</summary>
    [HelperStub("kptr_xchg", "0,1")]
    public static MapValue<T> KptrXchg<T>(scoped ref Kptr<T> field, scoped MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Takes what is in <paramref name="field"/>, leaving it empty (<c>bpf_kptr_xchg</c> with NULL).</summary>
    [HelperStub("kptr_xchg", "0,#0")]
    public static MapValue<T> KptrTake<T>(scoped ref Kptr<T> field) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The copy of a per-CPU object for the CPU the program runs on (<c>bpf_this_cpu_ptr</c>, Linux 5.10).</summary>
    [HelperStub("this_cpu_ptr", "0")]
    public static MapValue<T> ThisCpuPtr<T>(PercpuPtr<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The copy of a per-CPU object for CPU <paramref name="cpu"/>, null when there is no such CPU (<c>bpf_per_cpu_ptr</c>, Linux 5.10).</summary>
    [HelperStub("per_cpu_ptr", "0,1")]
    public static MapValue<T> PerCpuPtr<T>(PercpuPtr<T> obj, uint cpu) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Puts a per-CPU object in <paramref name="field"/> and takes what was there, null at first (<c>bpf_kptr_xchg</c>).</summary>
    [HelperStub("kptr_xchg", "0,1")]
    public static PercpuPtr<T> KptrXchg<T>(ref PercpuKptr<T> field, PercpuPtr<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Puts a referenced kernel object in <paramref name="field"/> and takes what was there, null at first (<c>bpf_kptr_xchg</c>).</summary>
    [HelperStub("kptr_xchg", "0,1")]
    public static KPtr<T> KptrXchg<T>(ref Kptr<T> field, KPtr<T> value) where T : struct => throw KernelOnly.Exception();

    /// <summary>Takes the kernel object out of <paramref name="field"/>, leaving it empty; the caller releases it or puts it back.</summary>
    [HelperStub("kptr_xchg", "0,#0")]
    public static KPtr<T> KptrTakeKernel<T>(ref Kptr<T> field) where T : struct => throw KernelOnly.Exception();

    /// <summary>This CPU's copy of a per-CPU kernel structure (<c>bpf_this_cpu_ptr</c>).</summary>
    [HelperStub("this_cpu_ptr", "0")]
    public static KPtr<T> ThisCpuStruct<T>(PercpuPtr<T> variable) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>A CPU's copy of a per-CPU kernel structure; null for a CPU there is none of (<c>bpf_per_cpu_ptr</c>).</summary>
    [HelperStub("per_cpu_ptr", "0,1")]
    public static KPtr<T> PerCpuStruct<T>(PercpuPtr<T> variable, uint cpu) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>What <paramref name="field"/> keeps, which stays there; null when it is empty. A plain load of the map value.</summary>
    public static PercpuPtr<T> KptrRead<T>(ref PercpuKptr<T> field) where T : unmanaged => throw KernelOnly.Exception();
}
