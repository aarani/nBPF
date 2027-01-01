using System.Runtime.CompilerServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

public sealed partial class BpfProgram
{
    private const int EINVAL = 22;

    /// <summary>
    /// Attaches this raw tracepoint program to the tracepoint its section names, such as <c>SEC("raw_tp/sched_process_exec")</c>. Dispose the
    /// result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The section names no tracepoint; use the overload that takes one.</exception>
    public RawTracepointAttachment AttachRawTracepoint()
    {
        var name = SectionName is null ? null : RawTracepointAttachment.ParseSection(SectionName);
        return name is null
            ? throw new InvalidOperationException("This program has no section that names a tracepoint; pass its name to AttachRawTracepoint.")
            : AttachRawTracepoint(name);
    }

    /// <summary>Attaches this raw tracepoint program to tracepoint <paramref name="name"/> (without a category: <c>sched_process_exec</c>).</summary>
    public RawTracepointAttachment AttachRawTracepoint(string name) => RawTracepointAttachment.Attach(this, name).Of(this);

    /// <summary>
    /// Binds this iterator program to what it walks; read the result to run it. <paramref name="options"/> says what to walk, for the iterators
    /// that need or take that: a map, one process, a cgroup.
    /// </summary>
    public IteratorAttachment AttachIterator(IteratorOptions? options = null) => IteratorAttachment.Attach(this, options).Of(this);

    /// <summary>
    /// Puts this perf_event program on perf events opened for <paramref name="options"/>: what to sample, how often, and where (by default,
    /// every online CPU). Dispose the result to close them.
    /// </summary>
    public PerfEventProgramAttachment AttachPerfEvent(PerfEventOptions options, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => PerfEventProgramAttachment.Attach(this, options, mechanism).Of(this);

    /// <summary>
    /// Puts this perf_event program on a perf event the caller opened with perf_event_open. The attachment takes the fd over: disposing it closes
    /// the event.
    /// </summary>
    public PerfEventProgramAttachment AttachPerfEvent(int perfEventFd, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => PerfEventProgramAttachment.Attach(this, perfEventFd, mechanism).Of(this);

    /// <summary>
    /// Runs this syscall program (BPF_PROG_TEST_RUN) with <paramref name="context"/> as its context and returns its return value, an <c>int</c>
    /// as the program returns it (by convention 0 or a negative errno). What the program writes to the context is in <paramref name="context"/>
    /// afterwards. The program runs in this thread and may sleep.
    /// </summary>
    public unsafe int RunSyscall<TContext>(ref TContext context) where TContext : unmanaged
    {
        fixed (TContext* at = &context)
            return RunSyscall(at, (uint)sizeof(TContext));
    }

    /// <summary>Runs this syscall program without a context.</summary>
    public unsafe int RunSyscall() => RunSyscall(null, 0);

    private unsafe int RunSyscall(void* context, uint size)
    {
        if (Type != BpfProgType.Syscall)
            throw new InvalidOperationException($"RunSyscall is for syscall programs; this one is {Type}.");
        var result = BpfSyscall.TryProgRunContext(Handle, context, size, out var error);
        if (error == EINVAL)
            throw new BpfException(
                $"BPF_PROG_TEST_RUN failed with EINVAL: the context ({size} bytes) is smaller than what the program reads and writes, or larger than 64 KiB.",
                error);
        if (error != 0)
            throw BpfSyscall.TranslateError(error, "BPF_PROG_TEST_RUN");
        return unchecked((int)result); // the kernel's attr.retval is the 32 bits the program returned
    }
}
