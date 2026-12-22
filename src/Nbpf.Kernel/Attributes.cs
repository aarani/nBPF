namespace Nbpf.Kernel;

/// <summary>
/// Marks a static class as one BPF object file (one <c>.o</c>). Its maps and global
/// data are shared by the programs it declares; an assembly may hold several objects.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class BpfObjectAttribute : Attribute
{
    /// <summary>The kernel license string, e.g. <c>"GPL"</c>. Helpers marked GPL-only need a GPL-compatible one.</summary>
    public string License { get; set; } = "GPL";
}

/// <summary>
/// The flags a map is created with (<c>map_flags</c>): <c>[MapFlags(MapCreateFlags.NoPrealloc)]</c> on a hash map, for example. The kernel refuses a combination that is not valid
/// for the map's type when the object is loaded. A longest-prefix-match trie always has <see cref="MapCreateFlags.NoPrealloc"/>, which the kernel requires.
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class MapFlagsAttribute(MapCreateFlags flags) : Attribute
{
    public MapCreateFlags Flags { get; } = flags;
}

/// <summary>
/// Pins the map the attributed static field declares by its name, libbpf's <c>__uint(pinning, LIBBPF_PIN_BY_NAME)</c>: the loader pins it as
/// <c>/sys/fs/bpf/&lt;field name&gt;</c> (or under <c>BpfLoadOptions.PinRootPath</c>), and takes the one pinned there already, with what it holds,
/// when its type, sizes, max entries and flags are this one's. It is how two programs, or one program before and after a restart, share a map.
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class PinByNameAttribute : Attribute;

/// <summary>The <c>max_entries</c> of the map the attributed static field declares.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class MaxEntriesAttribute(int maxEntries) : Attribute
{
    public int MaxEntries { get; } = maxEntries;
}

/// <summary>An XDP program (section <c>xdp</c>). Signature: <c>XdpAction Name(XdpContext ctx)</c>.</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_XDP/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class XdpAttribute : Attribute;

/// <summary>
/// A traffic control classifier program (section <c>tc</c>, <c>BPF_PROG_TYPE_SCHED_CLS</c>), attached to the ingress or egress of an interface.
/// Signature: <c>TcAction Name(SkBuffContext ctx)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SCHED_CLS/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class TcAttribute : Attribute;

/// <summary>
/// Where a field of a program context lives, and the kernel release that added it (written by <c>eng/gen-helpers.cs</c> from the kernel's UAPI headers, which is where
/// a context's layout is defined: the kernel rewrites accesses at these offsets for each kernel).
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public sealed class ContextFieldAttribute(int offset, int size, int sinceMajor, int sinceMinor) : Attribute
{
    public int Offset { get; } = offset;
    public int Size { get; } = size;
    public int SinceMajor { get; } = sinceMajor;
    public int SinceMinor { get; } = sinceMinor;
}

/// <summary>The kernel's own name for a constant (<c>BPF_F_INGRESS</c>), on the enum member that has its value (written by <c>eng/gen-helpers.cs</c>; tests check it against the kernel's BTF).</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class KernelConstantAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>
/// A tracepoint program (section <c>tracepoint/group/name</c>). Signature: <c>int Name(Tracepoints.Group.Event ctx)</c>, the event's own context type from
/// <c>Nbpf.Kernel.Types.Tracepoints</c>, whose members read the fields of its record, or <c>int Name(TracepointContext ctx)</c> where none is read.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_TRACEPOINT/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class TracepointAttribute(string group, string name) : Attribute
{
    public string Group { get; } = group;
    public string Name { get; } = name;
}

/// <summary>
/// A kprobe program (section <c>kprobe/function</c>): it runs when the function is entered. Signature: <c>int Name(...)</c>, whose parameters are an optional <see cref="KprobeContext"/> and then
/// the function's first arguments, at most six (the registers they are passed in), typed from the function's prototype: <c>static int Name(KprobeContext ctx, KPtr&lt;Vmlinux.Sock&gt; sk)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class KprobeAttribute(string function) : Attribute
{
    public string Function { get; } = function;
}

/// <summary>
/// A kretprobe program (section <c>kretprobe/function</c>): it runs when the function returns, and its context has the return value in the return register.
/// Signature: <c>int Name(...)</c>, whose parameters are an optional <see cref="KprobeContext"/> and then, optionally, the function's return value: <c>static int Name(int result)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class KretprobeAttribute(string function) : Attribute
{
    public string Function { get; } = function;
}

/// <summary>
/// An fentry program (section <c>fentry/function</c>), run on entry to a kernel function with its arguments (Linux 5.5 and later). Signature: <c>int Name(...)</c>, returning 0, whose
/// parameters are an optional <see cref="FentryContext"/> and then the function's arguments in order, or the first of them: a pointer to a structure as <c>KPtr&lt;T&gt;</c>, read with plain loads,
/// and an integer as the C# integer of its size. The compiler checks them against the function's prototype in the kernel BTF it was built with.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_TRACING/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FentryAttribute(string function) : Attribute
{
    public string Function { get; } = function;

    /// <summary>The program may sleep (<c>fentry.s</c>, Linux 5.10): it may then call <c>Bpf.CopyFromUser</c>. The kernel allows it on system calls and a few other functions.</summary>
    public bool Sleepable { get; init; }
}

/// <summary>
/// Takes a parameter of a program on a kernel function as declared, where the compiler would refuse its structure: the compiler checks against the prototypes of the
/// kernel BTF it was built with, and the kernel a program is loaded on may have another type there (<c>tcp_v4_connect</c> took a <c>struct sockaddr *</c> before it
/// took a <c>struct sockaddr_unsized *</c>). It applies to what a <c>KPtr</c> points to; sizes and the number of parameters are still checked.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class UncheckedAttribute : Attribute;

/// <summary>
/// An fexit program (section <c>fexit/function</c>), run when a kernel function returns, with its arguments and what it returned (Linux 5.5 and later). Signature: <c>int Name(...)</c>, returning 0,
/// whose parameters are an optional <see cref="FexitContext"/>, then the function's arguments in order (see <see cref="FentryAttribute"/>) and, after all of them, the return value.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_TRACING/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FexitAttribute(string function) : Attribute
{
    public string Function { get; } = function;

    /// <summary>The program may sleep (<c>fentry.s</c>, Linux 5.10): it may then call <c>Bpf.CopyFromUser</c>. The kernel allows it on system calls and a few other functions.</summary>
    public bool Sleepable { get; init; }
}

/// <summary>
/// On a generated stub of a helper that takes memory or a kernel object: the helper's name, and what fills each of its registers, in order: the number of a C#
/// parameter, or <c>s</c> and the number of a <c>ref</c> or <c>in</c> parameter for the size of what it refers to.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class HelperStubAttribute(string helper, string registers) : Attribute
{
    public string Helper { get; } = helper;
    public string Registers { get; } = registers;
}

/// <summary>
/// On a generated stub of a kernel function (a kfunc): its name, and what fills each argument, in the form of <see cref="HelperStubAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class KfuncStubAttribute(string function, string registers) : Attribute
{
    public string Function { get; } = function;
    public string Registers { get; } = registers;

    /// <summary>The kernel's name of the node type of a list or a tree: an "N" register points at it in the object, and a result at it is given as the object.</summary>
    public string? Node { get; init; }
}
