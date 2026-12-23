using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>A raw tracepoint program (section <c>raw_tp/name</c>): attached to the tracepoint its section names, or to another.</summary>
public sealed class RawTracepointProgram
{
    public BpfProgram Program { get; }

    public RawTracepointProgram(BpfProgram program) =>
        Program = TypedProgram.Expect(program, "a raw tracepoint", BpfProgType.RawTracepoint, BpfProgType.RawTracepointWritable);

    /// <summary>Attaches to the tracepoint the section names; dispose the result to detach.</summary>
    public RawTracepointAttachment Attach() => Program.AttachRawTracepoint();

    /// <summary>Attaches to the tracepoint <paramref name="name"/>.</summary>
    public RawTracepointAttachment Attach(string name) => Program.AttachRawTracepoint(name);

    public static implicit operator BpfProgram(RawTracepointProgram program) => program.Program;
}

/// <summary>An LSM program (section <c>lsm/hook</c>), on a security hook for the whole system. One for a cgroup (<c>lsm_cgroup/hook</c>) is a <see cref="CgroupProgram"/>.</summary>
public sealed class LsmProgram
{
    public BpfProgram Program { get; }

    public LsmProgram(BpfProgram program)
    {
        Program = TypedProgram.Expect(program, "an LSM", BpfProgType.Lsm);
        if (program.TracingTarget?.AttachType == TracingAttachType.LsmCgroup)
            throw new ArgumentException("This LSM program is for a cgroup (lsm_cgroup), so it is a CgroupProgram.", nameof(program));
    }

    /// <summary>Attaches to the hook the program was loaded for; dispose the result to detach.</summary>
    public TracingAttachment Attach() => Program.AttachTracing();

    public static implicit operator BpfProgram(LsmProgram program) => program.Program;
}

/// <summary>An iterator program (section <c>iter/target</c>): bound to what it walks and then read.</summary>
public sealed class IteratorProgram
{
    public BpfProgram Program { get; }

    public IteratorProgram(BpfProgram program)
    {
        Program = TypedProgram.Expect(program, "an iterator", BpfProgType.Tracing);
        if (program.TracingTarget?.AttachType != TracingAttachType.Iterator)
            throw new ArgumentException("This tracing program is not an iterator.", nameof(program));
    }

    /// <summary>Binds the iterator to what <paramref name="options"/> says (by default, all there is); read the result to run the program.</summary>
    public IteratorAttachment Attach(IteratorOptions? options = null) => Program.AttachIterator(options);

    /// <summary>Binds the iterator to the elements of <paramref name="map"/> (<c>bpf_map_elem</c> and the other map iterators).</summary>
    public IteratorAttachment Attach(BpfMapHandle map) => Program.AttachIterator(new IteratorOptions { Map = map });

    public static implicit operator BpfProgram(IteratorProgram program) => program.Program;
}

/// <summary>An freplace program (section <c>freplace/function</c>): put in the place of a function of another program.</summary>
public sealed class FreplaceProgram
{
    public BpfProgram Program { get; }

    public FreplaceProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "an freplace", BpfProgType.Ext);

    /// <summary>Replaces the function the program was loaded for; dispose the result to put it back.</summary>
    public FreplaceAttachment Attach() => Program.AttachFreplace();

    /// <summary>Replaces <paramref name="function"/> of <paramref name="target"/>, with the same signature and program type (Linux 5.10).</summary>
    public FreplaceAttachment Attach(BpfProgram target, string function) => Program.AttachFreplace(target, function);

    public static implicit operator BpfProgram(FreplaceProgram program) => program.Program;
}

/// <summary>A syscall program (section <c>syscall</c>): not attached, but run with a context, in the calling thread.</summary>
public sealed class SyscallProgram
{
    public BpfProgram Program { get; }

    public SyscallProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a syscall", BpfProgType.Syscall);

    /// <summary>Runs the program with <paramref name="context"/>, which holds what the program wrote to it afterwards; returns what it returned.</summary>
    public int Run<TContext>(ref TContext context) where TContext : unmanaged => Program.RunSyscall(ref context);

    /// <summary>Runs the program without a context.</summary>
    public int Run() => Program.RunSyscall();

    public static implicit operator BpfProgram(SyscallProgram program) => program.Program;
}

/// <summary>A perf_event program (section <c>perf_event</c>): attached to perf events, which run it as they sample.</summary>
public sealed class PerfEventProgram
{
    public BpfProgram Program { get; }

    public PerfEventProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a perf_event", BpfProgType.PerfEvent);

    /// <summary>Attaches to perf events opened for <paramref name="options"/>; dispose the result to close them.</summary>
    public PerfEventProgramAttachment Attach(PerfEventOptions options, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => Program.AttachPerfEvent(options, mechanism);

    /// <summary>Attaches to a perf event the caller opened, and takes its fd over.</summary>
    public PerfEventProgramAttachment Attach(int perfEventFd, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => Program.AttachPerfEvent(perfEventFd, mechanism);

    public static implicit operator BpfProgram(PerfEventProgram program) => program.Program;
}
