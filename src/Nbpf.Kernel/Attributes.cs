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
public sealed class XdpAttribute : Attribute
{
    /// <summary>
    /// The program handles packets that are not in one piece (section <c>xdp.frags</c>, Linux 5.18), so it may be attached to an interface with jumbo
    /// frames or large receive offload. The packet the program reads directly is then only the first part: <c>Bpf.XdpGetBuffLen</c> is the whole length,
    /// and <c>Bpf.XdpLoadBytes</c> and <c>Bpf.XdpStoreBytes</c> reach the rest.
    /// </summary>
    public bool Frags { get; init; }
}

/// <summary>
/// A traffic control classifier program (section <c>tc</c>, <c>BPF_PROG_TYPE_SCHED_CLS</c>), attached to the ingress or egress of an interface.
/// Signature: <c>TcAction Name(SkBuffContext ctx)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SCHED_CLS/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class TcAttribute : Attribute;

/// <summary>
/// A program on a netkit device (<c>BPF_PROG_TYPE_SCHED_CLS</c>, section <c>netkit/primary</c>, or <c>netkit/peer</c> with <see cref="Peer"/>;
/// Linux 6.7). Signature: <c>NetkitAction Name(SkBuffContext ctx)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SCHED_CLS/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class NetkitAttribute : Attribute
{
    /// <summary>The program is for the peer end of the pair, the one usually in a container: it runs on what the peer sends. Without it, for the primary's.</summary>
    public bool Peer { get; init; }
}

/// <summary>
/// Where a field of a program context lives, and the kernel release that added it (written by <c>eng/gen-helpers.cs</c> from the kernel's UAPI headers, which is where
/// a context's layout is defined: the kernel rewrites accesses at these offsets for each kernel).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class ContextFieldAttribute(int offset, int size, int sinceMajor, int sinceMinor) : Attribute
{
    /// <summary>The number of elements, of <see cref="Size"/> bytes each, of a field that is an array: its accessor takes an index.</summary>
    public int Count { get; init; } = 1;

    public int Offset { get; } = offset;
    public int Size { get; } = size;
    public int SinceMajor { get; } = sinceMajor;
    public int SinceMinor { get; } = sinceMinor;
}

/// <summary>Marks a type as the context of a kind of program, a kernel structure the program is handed a pointer to: the structure's name (<c>bpf_sock_addr</c>).</summary>
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class ProgramContextAttribute(string structure) : Attribute
{
    public string Structure { get; } = structure;
}

/// <summary>What a member of a context makes of a pair of pointers in it: a cursor over the bytes between them, the first pointer, or the one past the end.</summary>
public enum ContextPacketPart
{
    Cursor,
    Start,
    End,
}

/// <summary>
/// A member of a context that reads a pair of pointers to the start and the end of some bytes (a packet, a socket option's value): the offset of the first in the context,
/// and the width of the load, 4 where the context holds 32-bit fields the kernel rewrites into pointers and 8 where it holds pointers. The second follows the first,
/// unless <see cref="EndOffset"/> says where it is.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public sealed class ContextPacketAttribute(ContextPacketPart part, int offset, int width) : Attribute
{
    public ContextPacketPart Part { get; } = part;
    public int Offset { get; } = offset;
    public int Width { get; } = width;

    /// <summary>
    /// Set for the metadata before a packet, which ends where the packet starts: the offset of the packet's first pointer (<c>data</c>). Such bytes are a region of
    /// their own: a check of a pointer into them says nothing of the packet, nor the other way round.
    /// </summary>
    public int EndOffset { get; init; } = -1;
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
/// A kprobe program for many functions, attached with one <c>kprobe_multi</c> link (section <c>kprobe.multi/pattern</c>, Linux 5.18; on older kernels
/// the loader attaches one kprobe for each function). <paramref name="pattern"/> is a function's name or a pattern with <c>*</c> and <c>?</c>; without
/// one, the functions are given when the program is attached. Signature: as for <see cref="KprobeAttribute"/>; with a pattern or no name, the
/// parameters are read as declared, without a prototype to check them against.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class KprobeMultiAttribute(string pattern = "") : Attribute
{
    public string Pattern { get; } = pattern;
}

/// <summary>
/// The <see cref="KprobeMultiAttribute"/> of function returns (section <c>kretprobe.multi/pattern</c>): the parameters are an optional
/// <see cref="KprobeContext"/> and then, optionally, the return value.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class KretprobeMultiAttribute(string pattern = "") : Attribute
{
    public string Pattern { get; } = pattern;
}

/// <summary>
/// A kprobe program run on entry to functions and again on their return (section <c>kprobe.session/pattern</c>, Linux 6.12).
/// <c>Kfuncs.BpfSessionIsReturn(ctx)</c> says which run this is and <c>Kfuncs.BpfSessionCookie(ctx)</c> is what the entry run leaves for the return run.
/// Signature: as for <see cref="KprobeMultiAttribute"/>, taking the <see cref="KprobeContext"/>, and returning 0, or 1 on entry to skip the return run.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class KprobeSessionAttribute(string pattern = "") : Attribute
{
    public string Pattern { get; } = pattern;
}

/// <summary>The <see cref="KprobeSessionAttribute"/> of user-space code (section <c>uprobe.session/path:pattern</c>, Linux 6.13).</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class UprobeSessionAttribute : Attribute
{
    public UprobeSessionAttribute()
    {
    }

    public UprobeSessionAttribute(string path, string function) => (Path, Function) = (path, function);

    public string? Path { get; }
    public string? Function { get; }
}

/// <summary>
/// A uprobe program (section <c>uprobe/path:function</c>): it runs when a function of an executable or a library is entered. The path and the function
/// may be left to the attach; the function may carry an offset (<c>function+4</c>). Signature: <c>int Name(...)</c>, whose parameters are an optional
/// <see cref="KprobeContext"/> and then at most six arguments, read from the registers they are passed in: integers, bools and enums. A pointer is a
/// <c>ulong</c>, read with <c>Bpf.ProbeReadUser</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class UprobeAttribute : Attribute
{
    public UprobeAttribute()
    {
    }

    public UprobeAttribute(string path, string function) => (Path, Function) = (path, function);

    public string? Path { get; }
    public string? Function { get; }
}

/// <summary>
/// The <see cref="UprobeAttribute"/> of function returns (section <c>uretprobe/path:function</c>): the parameters are an optional
/// <see cref="KprobeContext"/> and then, optionally, the return value.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class UretprobeAttribute : Attribute
{
    public UretprobeAttribute()
    {
    }

    public UretprobeAttribute(string path, string function) => (Path, Function) = (path, function);

    public string? Path { get; }
    public string? Function { get; }
}

/// <summary>
/// A uprobe program for many functions of one binary, attached with one <c>uprobe_multi</c> link (section <c>uprobe.multi/path:pattern</c>, Linux 6.6;
/// on older kernels the loader attaches one uprobe for each function). Signature: as for <see cref="UprobeAttribute"/>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class UprobeMultiAttribute : Attribute
{
    public UprobeMultiAttribute()
    {
    }

    public UprobeMultiAttribute(string path, string pattern) => (Path, Pattern) = (path, pattern);

    public string? Path { get; }
    public string? Pattern { get; }
}

/// <summary>The <see cref="UprobeMultiAttribute"/> of function returns (section <c>uretprobe.multi/path:pattern</c>).</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_KPROBE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class UretprobeMultiAttribute : Attribute
{
    public UretprobeMultiAttribute()
    {
    }

    public UretprobeMultiAttribute(string path, string pattern) => (Path, Pattern) = (path, pattern);

    public string? Path { get; }
    public string? Pattern { get; }
}

/// <summary>
/// A program on a USDT probe, a marker compiled into an executable or a library (section <c>usdt/path:provider:name</c>); the three may be left to
/// the attach. Signature: <c>int Name(...)</c>, whose parameters are an optional <see cref="UsdtContext"/> and then the probe's first arguments, at
/// most twelve, as integers, bools and enums; an argument the probe lacks, or that cannot be read, is 0.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/concepts/usdt/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class UsdtAttribute : Attribute
{
    public UsdtAttribute()
    {
    }

    public UsdtAttribute(string path, string provider, string name) => (Path, Provider, Name) = (path, provider, name);

    public string? Path { get; }
    public string? Provider { get; }
    public string? Name { get; }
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

    /// <summary>
    /// The function is one of a BPF program, not of the kernel: the program is named when the object is loaded (<c>BpfLoadOptions.AttachTargets</c>). The
    /// parameters are then those of that function, declared as it has them (the compiler cannot check them; the loader does, against the target's BTF).
    /// </summary>
    public bool BpfProgram { get; init; }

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

    /// <summary>
    /// The function is one of a BPF program, not of the kernel, as for <see cref="FentryAttribute.BpfProgram"/>. All the function's parameters are declared and
    /// then what it returns; <see cref="FexitContext.ReturnValue"/> is not there, since where it is depends on how many the function has.
    /// </summary>
    public bool BpfProgram { get; init; }

    /// <summary>The program may sleep (<c>fentry.s</c>, Linux 5.10): it may then call <c>Bpf.CopyFromUser</c>. The kernel allows it on system calls and a few other functions.</summary>
    public bool Sleepable { get; init; }
}

/// <summary>
/// On a generated stub of a helper that takes memory or a kernel object: the helper's name, and what fills each of its registers, in order: the number of a C#
/// parameter, or <c>s</c> and the number of a <c>ref</c> or <c>in</c> parameter for the size of what it refers to, or <c>o</c> and the number of a parameter
/// the helper takes a literal null pointer for.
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
