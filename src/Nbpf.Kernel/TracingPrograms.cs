namespace Nbpf.Kernel;

// The program types that trace the kernel, hook into it, or implement one of its interfaces: raw and BTF tracepoints, fmod_ret, LSM, BPF iterators, syscall
// programs, perf events and struct_ops.

/// <summary>
/// A program that replaces a function of a loaded BPF program (section <c>freplace/function</c>, Linux 5.6): every call of the function runs this instead,
/// until it is detached. The function is a global one of the target (the whole of an XDP or tc program is one), and the program is named when the object is
/// loaded (<c>BpfLoadOptions.AttachTargets</c>). Signature: the function's, a static method whose parameters are the program's context type
/// (<c>XdpContext</c>, <c>SkBuffContext</c>, …) or numbers, as the function has them, and which returns a number:
/// <c>static XdpAction Replacement(XdpContext ctx)</c>. The kernel checks the two against each other when the object is loaded, and verifies this program as one
/// of the target's type.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_EXT/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FreplaceAttribute(string function) : Attribute
{
    public string Function { get; } = function;
}

/// <summary>
/// A raw tracepoint program (section <c>raw_tp/name</c>, Linux 4.17): it runs at the tracepoint with its arguments as the kernel passes them, before any record
/// is made of them. Signature: <c>int Name(...)</c>, whose parameters are an optional <see cref="RawTracepointContext"/> and then the tracepoint's arguments in
/// order, or the first of them: <c>static int OnSwitch(bool preempt, KPtr&lt;Vmlinux.TaskStruct&gt; prev, KPtr&lt;Vmlinux.TaskStruct&gt; next)</c>. A pointer's
/// fields are read with probe reads: the verifier does not know what a raw tracepoint's arguments are.
/// <para>
/// With <see cref="Writable"/> (section <c>raw_tp.w/name</c>, Linux 5.2) it may also change the buffer a tracepoint declared writable hands it, its first
/// argument, which the parameter takes by <c>ref</c>: <c>static int OnFinish(ref int err)</c>. The buffer is read and written in place, at constant offsets.
/// </para>
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_RAW_TRACEPOINT/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class RawTracepointAttribute(string name) : Attribute
{
    public string Name { get; } = name;

    /// <summary>
    /// The program may write to the tracepoint's buffer (<c>BPF_PROG_TYPE_RAW_TRACEPOINT_WRITABLE</c>). The kernel attaches it only to a tracepoint declared
    /// writable, <c>bpf_test_finish</c> and <c>nbd_send_request</c> among them, and only if it stays within the size that tracepoint declares.
    /// </summary>
    public bool Writable { get; init; }
}

/// <summary>
/// A BTF-typed raw tracepoint program (section <c>tp_btf/name</c>, Linux 5.5). As <see cref="RawTracepointAttribute"/>, but the verifier knows the types of the
/// arguments, so their fields are read with plain loads, and they can be passed to helpers that take a kernel pointer.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_TRACING/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class BtfTracepointAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>The context of a raw tracepoint program, raw or BTF-typed: the tracepoint's arguments.</summary>
public readonly ref struct RawTracepointContext
{
    /// <summary>The argument <paramref name="index"/> of the tracepoint, in all 64 bits. The index must be a constant.</summary>
    public ulong Arg(int index) => throw KernelOnly.Exception();
}

/// <summary>
/// A program that decides what a kernel function returns (section <c>fmod_ret/function</c>, Linux 5.7). The kernel runs it before the function: when it returns
/// anything but 0, the function does not run and the caller gets that value. The kernel allows it on functions that are marked for error injection and on the
/// security hooks (<c>security_*</c>). Signature: <c>int Name(...)</c>, whose parameters are an optional <see cref="FmodRetContext"/>, then the function's
/// arguments in order and, after all of them, what a program before this one set the return value to.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_TRACING/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FmodRetAttribute(string function) : Attribute
{
    public string Function { get; } = function;

    /// <summary>The program may sleep (<c>fmod_ret.s</c>, Linux 5.10), on the functions the kernel allows it on.</summary>
    public bool Sleepable { get; init; }
}

/// <summary>The context of an fmod_ret program: the arguments of the function, and what an earlier program set the return value to.</summary>
public readonly ref struct FmodRetContext
{
    /// <inheritdoc cref="FentryContext.Arg"/>
    public ulong Arg(int index) => throw KernelOnly.Exception();

    /// <summary>What an earlier fmod_ret program returned: 0 when none did. The function has to be one the compiler knows.</summary>
    public ulong ReturnValue => throw KernelOnly.Exception();
}

/// <summary>
/// An LSM program (section <c>lsm/hook</c>, Linux 5.7): it runs at a security hook of the whole system, and may refuse what is about to happen. The kernel runs
/// these only where <c>bpf</c> is among the active security modules (<c>/sys/kernel/security/lsm</c>). Signature: <c>int Name(...)</c>, whose parameters are an
/// optional <see cref="LsmContext"/>, then the hook's arguments in order and, after all of them, what the modules before this one decided (0 when they allowed it).
/// It returns 0 to allow or a negative errno to refuse; a hook that returns nothing ignores the value.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_LSM/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class LsmAttribute(string hook) : Attribute
{
    /// <summary>The hook's name without the <c>security_</c> or <c>bpf_lsm_</c> prefix: <c>file_open</c>.</summary>
    public string Hook { get; } = hook;

    /// <summary>The program may sleep (<c>lsm.s</c>, Linux 5.10), on the hooks the kernel allows it on.</summary>
    public bool Sleepable { get; init; }
}

/// <summary>
/// An LSM program attached to a cgroup (section <c>lsm_cgroup/hook</c>, Linux 6.0): it runs at a security hook for that cgroup only. Which cgroup a call belongs
/// to is the kernel's choice per hook: the current task's, or for some socket hooks the socket's. Signature: <c>int Name(...)</c> with the hook's arguments, as <see cref="LsmAttribute"/> without the previous decision.
/// It returns 1 to allow or 0 to refuse (with <c>EPERM</c>, or the errno <c>Bpf.SetRetval</c> set); at a hook that returns nothing it returns 1.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_LSM/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class LsmCgroupAttribute(string hook) : Attribute
{
    /// <inheritdoc cref="LsmAttribute.Hook"/>
    public string Hook { get; } = hook;
}

/// <summary>The context of an LSM program: the hook's arguments.</summary>
public readonly ref struct LsmContext
{
    /// <inheritdoc cref="FentryContext.Arg"/>
    public ulong Arg(int index) => throw KernelOnly.Exception();
}

/// <summary>
/// A BPF iterator (section <c>iter/target</c>, Linux 5.8): the kernel runs it once for each object of one kind when the host reads the iterator, and what it
/// writes is what the host reads. Signature: <c>int Name(...)</c>, whose parameters are an optional <see cref="IteratorContext"/> and then what the target
/// passes, in order: for <c>task</c>, <c>KPtr&lt;Vmlinux.TaskStruct&gt; task</c>; for <c>bpf_map_elem</c>, <c>KPtr&lt;Vmlinux.BpfMap&gt; map</c>,
/// <c>MapValue&lt;TKey&gt; key</c> and <c>MapValue&lt;TValue&gt; value</c>. An object is null in the last call, after the last one, and has to be checked. It
/// returns 0, or 1 to have the kernel run it again for the same object.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_TRACING/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class IteratorAttribute(string target) : Attribute
{
    /// <summary>What it iterates: <c>task</c>, <c>task_file</c>, <c>task_vma</c>, <c>bpf_map</c>, <c>bpf_map_elem</c>, <c>bpf_prog</c>, <c>tcp</c>, <c>udp</c>, ...</summary>
    public string Target { get; } = target;

    /// <summary>The program may sleep (<c>iter.s</c>, Linux 5.11), on the targets the kernel allows it on.</summary>
    public bool Sleepable { get; init; }
}

/// <summary>Where an iterator program writes: the kernel's <c>struct seq_file</c>, for <c>Bpf.SeqPrintf</c> and <c>Bpf.SeqWrite</c>.</summary>
public readonly ref struct SeqOutput;

/// <summary>The context of an iterator program: where it writes, and how far it has got.</summary>
public readonly ref struct IteratorContext
{
    /// <summary>Where the program writes what the host reads.</summary>
    public SeqOutput Seq => throw KernelOnly.Exception();

    /// <summary>A number for each read session of the iterator.</summary>
    public ulong SessionId => throw KernelOnly.Exception();

    /// <summary>The number of this object in the session, from 0.</summary>
    public ulong SequenceNumber => throw KernelOnly.Exception();
}

/// <summary>
/// A syscall program (section <c>syscall</c>, Linux 5.14): the host runs it, as it calls a function, and it may sleep and make BPF system calls
/// (<c>Bpf.SysBpf</c>). Signature: <c>int Name(ref TContext context)</c> or <c>int Name()</c>: the context is a struct of the host's, which the program may
/// read and write, and the host reads back.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SYSCALL/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SyscallAttribute : Attribute;

/// <summary>
/// A program on a perf event (section <c>perf_event</c>, Linux 4.9): it runs each time the event overflows its sampling period. Signature:
/// <c>int Name(PerfEventContext ctx)</c> or <c>int Name()</c>. Returning 0 drops the sample; anything else lets the event record it.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_PERF_EVENT/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class PerfEventAttribute : Attribute;

/// <summary>The context of a perf event program: the sample, and the registers of what the event interrupted.</summary>
public readonly ref struct PerfEventContext
{
    /// <summary>How many events this sample stands for.</summary>
    public ulong SamplePeriod => throw KernelOnly.Exception();

    /// <summary>The address the event is about, for the events that have one (a page fault, a breakpoint).</summary>
    public ulong Address => throw KernelOnly.Exception();

    /// <summary>The instruction that was running.</summary>
    public ulong InstructionPointer => throw KernelOnly.Exception();

    /// <summary>The stack pointer.</summary>
    public ulong StackPointer => throw KernelOnly.Exception();

    /// <summary>The frame pointer.</summary>
    public ulong FramePointer => throw KernelOnly.Exception();

    /// <summary>
    /// The register the argument <paramref name="index"/> of a function is passed in, 0 to 5, a constant: the function's argument where the event fired on
    /// entry to one.
    /// </summary>
    public ulong Arg(int index) => throw KernelOnly.Exception();
}

/// <summary>
/// An implementation of one of the kernel's interfaces, a structure of function pointers (<c>struct_ops</c>, Linux 5.6): a TCP congestion control
/// (<c>tcp_congestion_ops</c>), a scheduler (<c>sched_ext_ops</c>, Linux 6.12), and the others the kernel has. It goes on a static class nested in the
/// <c>[BpfObject]</c> class; the host registers it by the class's name. Its members:
/// <list type="bullet">
/// <item>a static method with <see cref="StructOpsMemberAttribute"/> implements the function of that name, with the kernel's arguments and return type;</item>
/// <item>a constant sets a data member of that name: <c>public const string Name = "my_cc";</c>. It is an integer, a bool, an enum or a string for a character
/// array; a member that is a struct or a union cannot be set, and stays zero.</item>
/// </list>
/// Names match the kernel's without their underscores and whatever their case: <c>CongAvoid</c> is <c>cong_avoid</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_STRUCT_OPS/"/>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class StructOpsAttribute(string structure) : Attribute
{
    /// <summary>The kernel's structure: <c>tcp_congestion_ops</c>, <c>sched_ext_ops</c>.</summary>
    public string Structure { get; } = structure;

    /// <summary>
    /// The object asks for a link (section <c>.struct_ops.link</c>, Linux 6.4): a loader then has to register it as one, so that it goes when the process
    /// does. Without it (section <c>.struct_ops</c>) the nBPF loader still uses a link where the kernel has one.
    /// </summary>
    public bool Link { get; init; }
}

/// <summary>A method that implements a function of the interface its class is (see <see cref="StructOpsAttribute"/>).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class StructOpsMemberAttribute : Attribute
{
    /// <summary>The member is the one of the method's name.</summary>
    public StructOpsMemberAttribute()
    {
    }

    /// <summary>The member is <paramref name="member"/>, the kernel's name for it.</summary>
    public StructOpsMemberAttribute(string member) => Member = member;

    public string? Member { get; }

    /// <summary>The program may sleep (<c>struct_ops.s</c>), for the members the kernel allows it on.</summary>
    public bool Sleepable { get; init; }
}
