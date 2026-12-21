namespace Nbpf.Kernel;

/// <summary>
/// On a delegate type that stands for a function the kernel calls back: the register its first parameter arrives in, counting from 0. What comes before it in the
/// kernel's own signature (the map, for a map's elements) is not passed on.
/// </summary>
[AttributeUsage(AttributeTargets.Delegate)]
public sealed class BpfCallbackAttribute(int firstRegister) : Attribute
{
    public int FirstRegister { get; } = firstRegister;

    /// <summary>The kernel's name of the node type (<c>bpf_rb_node</c>) the parameters point at inside their objects: each is given the object.</summary>
    public string? Node { get; init; }
}

/// <summary>
/// The body of <c>Bpf.Loop</c>, run once for each <paramref name="index"/> from 0. It returns 0 to go on to the next, or 1 to end the loop. Give a static method by
/// name; it is compiled as a function of its own, and what it needs from the program comes in <paramref name="context"/>.
/// </summary>
[BpfCallback(0)]
public delegate long LoopCallback<TContext>(uint index, ref TContext context) where TContext : unmanaged;

/// <summary>Run for each element of a map by <c>ForEach</c>. It returns 0 to go on to the next, or 1 to stop. Give a static method by name.</summary>
[BpfCallback(1)]
public delegate long MapElementCallback<TKey, TValue, TContext>(ref TKey key, ref TValue value, ref TContext context)
    where TKey : unmanaged
    where TValue : unmanaged
    where TContext : unmanaged;

/// <summary>Run when a timer expires, with the element it is in. It returns 0. Give a static method by name.</summary>
[BpfCallback(1)]
public delegate long TimerCallback<TKey, TValue>(ref TKey key, ref TValue value)
    where TKey : unmanaged
    where TValue : unmanaged;

/// <summary>Whether object <paramref name="a"/> goes before <paramref name="b"/> in a tree (<c>bpf_rbtree_add</c>). Give a static method by name.</summary>
[BpfCallback(0, Node = "bpf_rb_node")]
public delegate bool RbLess<T>(ref T a, ref T b) where T : unmanaged;
