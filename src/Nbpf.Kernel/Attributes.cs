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

/// <summary>The <c>max_entries</c> of the map the attributed static field declares.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class MaxEntriesAttribute(int maxEntries) : Attribute
{
    public int MaxEntries { get; } = maxEntries;
}

/// <summary>An XDP program (section <c>xdp</c>). Signature: <c>XdpAction Name(XdpContext ctx)</c>.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class XdpAttribute : Attribute;

/// <summary>
/// A traffic control classifier program (section <c>tc</c>, <c>BPF_PROG_TYPE_SCHED_CLS</c>), attached to the ingress or egress of an interface.
/// Signature: <c>TcAction Name(SkBuffContext ctx)</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class TcAttribute : Attribute;

/// <summary>A tracepoint program (section <c>tracepoint/group/name</c>).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class TracepointAttribute(string group, string name) : Attribute
{
    public string Group { get; } = group;
    public string Name { get; } = name;
}

/// <summary>A kprobe program (section <c>kprobe/function</c>).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class KprobeAttribute(string function) : Attribute
{
    public string Function { get; } = function;
}

/// <summary>An fentry program (section <c>fentry/function</c>). Its parameters are kernel BTF pointers.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FentryAttribute(string function) : Attribute
{
    public string Function { get; } = function;
}

/// <summary>An fexit program (section <c>fexit/function</c>). Its parameters are kernel BTF pointers.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FexitAttribute(string function) : Attribute
{
    public string Function { get; } = function;
}
