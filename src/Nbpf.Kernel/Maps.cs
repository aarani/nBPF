using System.Runtime.CompilerServices;

namespace Nbpf.Kernel;

/// <summary>
/// The result of a map lookup. A lookup can miss, so the compiler refuses to let
/// <see cref="Value"/> be read on a path where <see cref="IsNull"/> has not been
/// checked: "possible null dereference, add a null check after Lookup".
/// </summary>
public readonly ref struct MapValue<TValue> where TValue : unmanaged
{
    private readonly ref TValue _value;

    internal MapValue(ref TValue value) => _value = ref value;

    /// <summary>True when the key was not in the map.</summary>
    public bool IsNull => Unsafe.IsNullRef(ref _value);

    /// <summary>The value stored in the map. Check <see cref="IsNull"/> first.</summary>
    public ref TValue Value => ref _value;
}

/// <summary>
/// An array map (<c>BPF_MAP_TYPE_ARRAY</c>). Declare it as an attributed static field
/// with no initializer: <c>[MaxEntries(1)] static ArrayMap&lt;uint, ulong&gt; drops;</c>.
/// These types exist only for the compiler to recognize; their bodies are stubs.
/// </summary>
public sealed class ArrayMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private ArrayMap() { }

    public MapValue<TValue> Lookup(TKey key) => throw KernelOnly.Exception();

    /// <summary>Stores <paramref name="value"/> at <paramref name="key"/> (<c>bpf_map_update_elem</c>). An array has every key from the start, so <see cref="MapUpdateFlags.NoExist"/> always fails.</summary>
    public void Update(TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();
}

/// <summary>A hash map (<c>BPF_MAP_TYPE_HASH</c>), declared like <see cref="ArrayMap{TKey,TValue}"/>.</summary>
public sealed class HashMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private HashMap() { }

    public MapValue<TValue> Lookup(TKey key) => throw KernelOnly.Exception();

    /// <summary>
    /// Stores <paramref name="value"/> at <paramref name="key"/> (<c>bpf_map_update_elem</c>): by default it creates or replaces the entry, <see cref="MapUpdateFlags.NoExist"/>
    /// only creates it and <see cref="MapUpdateFlags.Exist"/> only replaces it. When the map is full a new key is not stored.
    /// </summary>
    public void Update(TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    public void Delete(TKey key) => throw KernelOnly.Exception();
}

/// <summary>
/// A program array (<c>BPF_MAP_TYPE_PROG_ARRAY</c>): slots that hold programs, filled in by the host after
/// load. Declared like <see cref="ArrayMap{TKey,TValue}"/>, with a size and no initializer:
/// <c>[MaxEntries(4)] static ProgramArray next;</c>. <see cref="TailCall"/> jumps to the program in a slot.
/// </summary>
public sealed class ProgramArray
{
    private ProgramArray() { }

    /// <summary>
    /// Replaces this program with the one in slot <paramref name="index"/> of the array, keeping the context
    /// (<c>bpf_tail_call</c>). It does not return when it succeeds, and the stack and registers are the new
    /// program's. When the slot is empty or out of range, or the kernel's limit of 33 chained calls is reached,
    /// it returns and the program carries on, so the code after it is the fallback.
    /// </summary>
    public void TailCall(XdpContext ctx, uint index) => throw KernelOnly.Exception();
}

/// <summary>
/// A ring buffer (<c>BPF_MAP_TYPE_RINGBUF</c>, Linux 5.8): events from the program to the host, in order, through
/// one buffer shared by every CPU. Declared like <see cref="ArrayMap{TKey,TValue}"/>, with its size in bytes (a
/// power of two, a multiple of the page size) and no initializer: <c>[MaxEntries(1 &lt;&lt; 16)] static RingBuffer events;</c>.
/// The host reads it with <c>BpfObjectMap.AsRingBuf&lt;T&gt;()</c>.
/// </summary>
public sealed class RingBuffer
{
    private RingBuffer() { }

    /// <summary>
    /// Copies <paramref name="value"/> into the buffer as one event (<c>bpf_ringbuf_output</c>). When the buffer is full the event is lost. The flags say whether to wake
    /// the host that is waiting on the buffer: by default the kernel decides, <see cref="RingbufFlags.NoWakeup"/> never does and <see cref="RingbufFlags.ForceWakeup"/> always does.
    /// </summary>
    public void Output<T>(in T value, RingbufFlags flags = 0) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>
    /// Reserves room for one event in the buffer (<c>bpf_ringbuf_reserve</c>), to be filled in place and then
    /// <see cref="Submit{T}"/>ted or <see cref="Discard{T}"/>ed, on every path. A full buffer gives a record
    /// with <see cref="MapValue{T}.IsNull"/> true, which must be checked before it is written.
    /// </summary>
    public MapValue<T> Reserve<T>() where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Makes a reserved record visible to the host (<c>bpf_ringbuf_submit</c>); the flags are those of <see cref="Output{T}"/>.</summary>
    public void Submit<T>(MapValue<T> record, RingbufFlags flags = 0) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Gives a reserved record back without sending it (<c>bpf_ringbuf_discard</c>); the flags are those of <see cref="Output{T}"/>.</summary>
    public void Discard<T>(MapValue<T> record, RingbufFlags flags = 0) where T : unmanaged => throw KernelOnly.Exception();
}
