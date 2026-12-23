namespace Nbpf.Kernel;

/// <summary>
/// How many frames a <see cref="StackTraceMap"/> keeps of each stack; 127, the kernel's default limit, without it. A kernel whose
/// <c>kernel.perf_event_max_stack</c> is lower than the number refuses the map as the object loads.
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class StackDepthAttribute(int frames) : Attribute
{
    public int Frames { get; } = frames;
}

/// <summary>How many hash functions a <see cref="BloomFilter{T}"/> uses, 1 to 15 (the map's <c>map_extra</c>); 5 without it.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class BloomHashesAttribute(int hashes) : Attribute
{
    public int Hashes { get; } = hashes;
}

/// <summary>
/// The <c>max_entries</c> of the inner maps of an <see cref="ArrayOfMaps{TInner}"/> or <see cref="HashOfMaps{TKey,TInner}"/>. Inner arrays must have exactly
/// that size unless their flags have <see cref="MapCreateFlags.InnerMap"/> (Linux 5.10).
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class InnerMaxEntriesAttribute(int maxEntries) : Attribute
{
    public int MaxEntries { get; } = maxEntries;
}

/// <summary>The creation flags of the inner maps of a map of maps, which every inner map must share.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class InnerMapFlagsAttribute(MapCreateFlags flags) : Attribute
{
    public MapCreateFlags Flags { get; } = flags;
}

/// <summary>
/// A static field that lives in the object's <see cref="Arena"/> (C's <c>__arena</c> globals): programs use it like any global, and the host reads and writes
/// it through the loaded object's globals. The object needs exactly one <see cref="Arena"/> (Linux 6.9).
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class ArenaGlobalAttribute : Attribute;

/// <summary>
/// An XDP program that a <see cref="DevMap{TValue}"/> or <see cref="DevMapHash{TValue}"/> entry runs on each frame before it goes out (section
/// <c>xdp/devmap</c>, Linux 5.8). The host names it when it sets the entry. Signature: <c>XdpAction Name(XdpContext ctx)</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class XdpDevMapAttribute : Attribute
{
    /// <inheritdoc cref="XdpAttribute.Frags"/>
    public bool Frags { get; init; }
}

/// <summary>
/// An XDP program that a <see cref="CpuMap{TValue}"/> entry runs on each frame on its CPU (section <c>xdp/cpumap</c>, Linux 5.9). The host names it when it
/// sets the entry. Signature: <c>XdpAction Name(XdpContext ctx)</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class XdpCpuMapAttribute : Attribute
{
    /// <inheritdoc cref="XdpAttribute.Frags"/>
    public bool Frags { get; init; }
}

/// <summary>
/// The address an <see cref="Arena"/> is mapped at, in every process that maps it (the kernel's <c>map_extra</c>): the start of a page, with the whole arena
/// inside one 4 GB range. Without it the kernel chooses when the object loads. A process that takes a pinned arena (<see cref="PinByNameAttribute"/>) can only
/// map one that was made with an address.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class ArenaAddressAttribute(ulong address) : Attribute
{
    public ulong Address { get; } = address;
}
