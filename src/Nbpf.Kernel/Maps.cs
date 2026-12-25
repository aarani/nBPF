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
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_ARRAY/"/>
public sealed class ArrayMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private ArrayMap() { }

    /// <summary>Sets up <paramref name="timer"/>, a field of one of this map's values, to use the clock <paramref name="clockId"/> (<c>bpf_timer_init</c>; 1 is <c>CLOCK_MONOTONIC</c>).</summary>
    [HelperStub("timer_init", "1,0,2")]
    public long InitTimer(ref BpfTimer timer, ulong clockId) => throw KernelOnly.Exception();

    /// <summary>What <paramref name="timer"/>, set up on this map, runs when it expires (<c>bpf_timer_set_callback</c>).</summary>
    [HelperStub("timer_set_callback", "1,2")]
    public long SetTimerCallback(ref BpfTimer timer, TimerCallback<TKey, TValue> callback) => throw KernelOnly.Exception();

    /// <summary>
    /// Calls <paramref name="callback"/> for each element, until it returns 1 (<c>bpf_for_each_map_elem</c>, Linux 5.13; a per-CPU map's are the running CPU's). The
    /// result is how many elements it was called for.
    /// </summary>
    [HelperStub("for_each_map_elem", "0,1,2,#0")]
    public long ForEach<TContext>(MapElementCallback<TKey, TValue, TContext> callback, ref TContext context) where TContext : unmanaged => throw KernelOnly.Exception();

    public MapValue<TValue> Lookup(TKey key) => throw KernelOnly.Exception();

    /// <summary>Stores <paramref name="value"/> at <paramref name="key"/> (<c>bpf_map_update_elem</c>). An array has every key from the start, so <see cref="MapUpdateFlags.NoExist"/> always fails. True when the value was stored.</summary>
    public bool Update(TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();
}

/// <summary>A hash map (<c>BPF_MAP_TYPE_HASH</c>), declared like <see cref="ArrayMap{TKey,TValue}"/>.</summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_HASH/"/>
public sealed class HashMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private HashMap() { }

    /// <summary>Sets up <paramref name="timer"/>, a field of one of this map's values, to use the clock <paramref name="clockId"/> (<c>bpf_timer_init</c>; 1 is <c>CLOCK_MONOTONIC</c>).</summary>
    [HelperStub("timer_init", "1,0,2")]
    public long InitTimer(ref BpfTimer timer, ulong clockId) => throw KernelOnly.Exception();

    /// <summary>What <paramref name="timer"/>, set up on this map, runs when it expires (<c>bpf_timer_set_callback</c>).</summary>
    [HelperStub("timer_set_callback", "1,2")]
    public long SetTimerCallback(ref BpfTimer timer, TimerCallback<TKey, TValue> callback) => throw KernelOnly.Exception();

    /// <summary>
    /// Calls <paramref name="callback"/> for each element, until it returns 1 (<c>bpf_for_each_map_elem</c>, Linux 5.13; a per-CPU map's are the running CPU's). The
    /// result is how many elements it was called for.
    /// </summary>
    [HelperStub("for_each_map_elem", "0,1,2,#0")]
    public long ForEach<TContext>(MapElementCallback<TKey, TValue, TContext> callback, ref TContext context) where TContext : unmanaged => throw KernelOnly.Exception();

    public MapValue<TValue> Lookup(scoped in TKey key) => throw KernelOnly.Exception();

    /// <summary>
    /// Stores <paramref name="value"/> at <paramref name="key"/> (<c>bpf_map_update_elem</c>): by default it creates or replaces the entry, <see cref="MapUpdateFlags.NoExist"/>
    /// only creates it and <see cref="MapUpdateFlags.Exist"/> only replaces it. When the map is full a new key is not stored. True when the value was stored.
    /// </summary>
    public bool Update(in TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    /// <summary>Removes <paramref name="key"/> (<c>bpf_map_delete_elem</c>). True when it was in the map.</summary>
    public bool Delete(in TKey key) => throw KernelOnly.Exception();
}

/// <summary>
/// A per-CPU array map (<c>BPF_MAP_TYPE_PERCPU_ARRAY</c>): an array that has one copy of every value for each CPU, so a program on one CPU never races with a program on another.
/// <see cref="Lookup"/> is the running CPU's copy, which only that CPU's programs write; the host reads all the copies with <c>BpfObjectMap.AsPerCpu&lt;TKey, TValue&gt;()</c>
/// and adds them up. Declared like <see cref="ArrayMap{TKey,TValue}"/>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_PERCPU_ARRAY/"/>
public sealed class PerCpuArrayMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private PerCpuArrayMap() { }

    /// <summary>
    /// Calls <paramref name="callback"/> for each element, until it returns 1 (<c>bpf_for_each_map_elem</c>, Linux 5.13; a per-CPU map's are the running CPU's). The
    /// result is how many elements it was called for.
    /// </summary>
    [HelperStub("for_each_map_elem", "0,1,2,#0")]
    public long ForEach<TContext>(MapElementCallback<TKey, TValue, TContext> callback, ref TContext context) where TContext : unmanaged => throw KernelOnly.Exception();

    /// <summary>The running CPU's copy of the value at <paramref name="key"/>.</summary>
    public MapValue<TValue> Lookup(TKey key) => throw KernelOnly.Exception();

    /// <summary>The copy of the value that belongs to CPU <paramref name="cpu"/> (<c>bpf_map_lookup_percpu_elem</c>, Linux 5.19).</summary>
    [HelperStub("map_lookup_percpu_elem", "0,1,2")]
    public MapValue<TValue> LookupOnCpu(scoped in TKey key, uint cpu) => throw KernelOnly.Exception();

    /// <summary>Stores <paramref name="value"/> as the running CPU's copy (<c>bpf_map_update_elem</c>); the other CPUs' copies are not touched. True when it was stored.</summary>
    public bool Update(TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();
}

/// <summary>
/// A per-CPU hash map (<c>BPF_MAP_TYPE_PERCPU_HASH</c>): a hash map whose every value has one copy for each CPU, so counting needs no atomic operation. See
/// <see cref="PerCpuArrayMap{TKey,TValue}"/> for what <see cref="Lookup"/> and <see cref="Update"/> do with the copies.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_PERCPU_HASH/"/>
public sealed class PerCpuHashMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private PerCpuHashMap() { }

    /// <summary>
    /// Calls <paramref name="callback"/> for each element, until it returns 1 (<c>bpf_for_each_map_elem</c>, Linux 5.13; a per-CPU map's are the running CPU's). The
    /// result is how many elements it was called for.
    /// </summary>
    [HelperStub("for_each_map_elem", "0,1,2,#0")]
    public long ForEach<TContext>(MapElementCallback<TKey, TValue, TContext> callback, ref TContext context) where TContext : unmanaged => throw KernelOnly.Exception();

    /// <summary>The running CPU's copy of the value at <paramref name="key"/>, or a missing one.</summary>
    public MapValue<TValue> Lookup(scoped in TKey key) => throw KernelOnly.Exception();

    /// <summary>The copy of the value that belongs to CPU <paramref name="cpu"/> (<c>bpf_map_lookup_percpu_elem</c>, Linux 5.19).</summary>
    [HelperStub("map_lookup_percpu_elem", "0,1,2")]
    public MapValue<TValue> LookupOnCpu(scoped in TKey key, uint cpu) => throw KernelOnly.Exception();

    /// <summary>Stores <paramref name="value"/> as the running CPU's copy; a new key gets it on every CPU's copy that has not been written, which are zero. True when the value was stored.</summary>
    public bool Update(in TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    /// <summary>Removes <paramref name="key"/> (<c>bpf_map_delete_elem</c>). True when it was in the map.</summary>
    public bool Delete(in TKey key) => throw KernelOnly.Exception();
}

/// <summary>
/// A hash map that evicts the entry used least recently when it is full (<c>BPF_MAP_TYPE_LRU_HASH</c>): <see cref="Update"/> of a new key always succeeds, where a
/// <see cref="HashMap{TKey,TValue}"/> that is full refuses it. Declared like <see cref="HashMap{TKey,TValue}"/>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_LRU_HASH/"/>
public sealed class LruHashMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private LruHashMap() { }

    /// <summary>Sets up <paramref name="timer"/>, a field of one of this map's values, to use the clock <paramref name="clockId"/> (<c>bpf_timer_init</c>; 1 is <c>CLOCK_MONOTONIC</c>).</summary>
    [HelperStub("timer_init", "1,0,2")]
    public long InitTimer(ref BpfTimer timer, ulong clockId) => throw KernelOnly.Exception();

    /// <summary>What <paramref name="timer"/>, set up on this map, runs when it expires (<c>bpf_timer_set_callback</c>).</summary>
    [HelperStub("timer_set_callback", "1,2")]
    public long SetTimerCallback(ref BpfTimer timer, TimerCallback<TKey, TValue> callback) => throw KernelOnly.Exception();

    /// <summary>
    /// Calls <paramref name="callback"/> for each element, until it returns 1 (<c>bpf_for_each_map_elem</c>, Linux 5.13; a per-CPU map's are the running CPU's). The
    /// result is how many elements it was called for.
    /// </summary>
    [HelperStub("for_each_map_elem", "0,1,2,#0")]
    public long ForEach<TContext>(MapElementCallback<TKey, TValue, TContext> callback, ref TContext context) where TContext : unmanaged => throw KernelOnly.Exception();

    public MapValue<TValue> Lookup(scoped in TKey key) => throw KernelOnly.Exception();

    /// <summary>Stores <paramref name="value"/> at <paramref name="key"/> (<c>bpf_map_update_elem</c>). True when it was stored.</summary>
    public bool Update(in TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    /// <summary>Removes <paramref name="key"/> (<c>bpf_map_delete_elem</c>). True when it was in the map.</summary>
    public bool Delete(in TKey key) => throw KernelOnly.Exception();
}

/// <summary>A per-CPU hash map that evicts the entry used least recently (<c>BPF_MAP_TYPE_LRU_PERCPU_HASH</c>): <see cref="LruHashMap{TKey,TValue}"/> with <see cref="PerCpuHashMap{TKey,TValue}"/>'s copies.</summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_LRU_PERCPU_HASH/"/>
public sealed class LruPerCpuHashMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private LruPerCpuHashMap() { }

    /// <summary>
    /// Calls <paramref name="callback"/> for each element, until it returns 1 (<c>bpf_for_each_map_elem</c>, Linux 5.13; a per-CPU map's are the running CPU's). The
    /// result is how many elements it was called for.
    /// </summary>
    [HelperStub("for_each_map_elem", "0,1,2,#0")]
    public long ForEach<TContext>(MapElementCallback<TKey, TValue, TContext> callback, ref TContext context) where TContext : unmanaged => throw KernelOnly.Exception();

    public MapValue<TValue> Lookup(scoped in TKey key) => throw KernelOnly.Exception();

    /// <summary>The copy of the value that belongs to CPU <paramref name="cpu"/> (<c>bpf_map_lookup_percpu_elem</c>, Linux 5.19).</summary>
    [HelperStub("map_lookup_percpu_elem", "0,1,2")]
    public MapValue<TValue> LookupOnCpu(scoped in TKey key, uint cpu) => throw KernelOnly.Exception();

    /// <summary>Stores <paramref name="value"/> at <paramref name="key"/> (<c>bpf_map_update_elem</c>). True when it was stored.</summary>
    public bool Update(in TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    /// <summary>Removes <paramref name="key"/> (<c>bpf_map_delete_elem</c>). True when it was in the map.</summary>
    public bool Delete(in TKey key) => throw KernelOnly.Exception();
}

/// <summary>
/// A longest-prefix-match trie (<c>BPF_MAP_TYPE_LPM_TRIE</c>, Linux 4.11): the keys are prefixes, and <see cref="Lookup"/> of an address finds the entry of the longest prefix that
/// contains it, which is what a routing table or an allow list of networks does. <typeparamref name="TKey"/> is the kernel's <c>struct bpf_lpm_trie_key</c>: a 32-bit prefix length
/// as its first field, then the data, with no padding between them (<c>[StructLayout(LayoutKind.Sequential, Pack = 1)]</c>), like <see cref="Ipv4LpmKey"/> and <see cref="Ipv6LpmKey"/>.
/// Declared like <see cref="HashMap{TKey,TValue}"/>; the object asks for <c>BPF_F_NO_PREALLOC</c>, which the kernel requires of a trie.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_LPM_TRIE/"/>
public sealed class LpmTrieMap<TKey, TValue>
    where TKey : unmanaged
    where TValue : unmanaged
{
    private LpmTrieMap() { }

    /// <summary>The value of the longest prefix in the map that matches the first <c>PrefixLength</c> bits of the key's data, or a missing one when none does. The key is taken by reference (<c>in</c>): it has more than a register's worth of bytes.</summary>
    public MapValue<TValue> Lookup(scoped in TKey key) => throw KernelOnly.Exception();

    /// <summary>Stores <paramref name="value"/> for exactly the prefix <paramref name="key"/> names. True when it was stored.</summary>
    public bool Update(in TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    /// <summary>Removes exactly the prefix <paramref name="key"/> names. True when it was in the map.</summary>
    public bool Delete(in TKey key) => throw KernelOnly.Exception();
}

/// <summary>
/// A queue (<c>BPF_MAP_TYPE_QUEUE</c>, Linux 4.20): values in first-in, first-out order, with no keys. A program <see cref="Push"/>es values and <see cref="Pop"/>s the oldest
/// (or <see cref="Peek"/>s at it); the host can do the same, with <c>BpfObjectMap.AsSequence&lt;T&gt;()</c>. Declared with a size and no initializer:
/// <c>[MaxEntries(64)] static QueueMap&lt;uint&gt; work;</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_QUEUE/"/>
public sealed class QueueMap<TValue> where TValue : unmanaged
{
    private QueueMap() { }

    /// <summary>
    /// Adds <paramref name="value"/> at the back (<c>bpf_map_push_elem</c>). False when the queue is full, unless <paramref name="flags"/> is <see cref="MapUpdateFlags.Exist"/>,
    /// which makes room by dropping the oldest value.
    /// </summary>
    public bool Push(in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    /// <summary>Takes the oldest value out of the queue (<c>bpf_map_pop_elem</c>). False, and <paramref name="value"/> zero, when the queue is empty or the kernel could not take its lock.</summary>
    public bool Pop(out TValue value) => throw KernelOnly.Exception();

    /// <summary>Copies the oldest value without taking it out (<c>bpf_map_peek_elem</c>). False, and <paramref name="value"/> zero, when the queue is empty or the kernel could not take its lock.</summary>
    public bool Peek(out TValue value) => throw KernelOnly.Exception();
}

/// <summary>
/// A stack (<c>BPF_MAP_TYPE_STACK</c>, Linux 4.20): values in last-in, first-out order, with no keys. <see cref="QueueMap{TValue}"/> with the newest value coming out first.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_STACK/"/>
public sealed class StackMap<TValue> where TValue : unmanaged
{
    private StackMap() { }

    /// <summary>Adds <paramref name="value"/> on top (<c>bpf_map_push_elem</c>). False when the stack is full, unless <paramref name="flags"/> is <see cref="MapUpdateFlags.Exist"/>, which drops the bottom value.</summary>
    public bool Push(in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();

    /// <summary>Takes the newest value off the stack (<c>bpf_map_pop_elem</c>). False, and <paramref name="value"/> zero, when the stack is empty or the kernel could not take its lock.</summary>
    public bool Pop(out TValue value) => throw KernelOnly.Exception();

    /// <summary>Copies the newest value without taking it off (<c>bpf_map_peek_elem</c>). False, and <paramref name="value"/> zero, when the stack is empty or the kernel could not take its lock.</summary>
    public bool Peek(out TValue value) => throw KernelOnly.Exception();
}

/// <summary>
/// A program array (<c>BPF_MAP_TYPE_PROG_ARRAY</c>): slots that hold programs, filled in by the host after
/// load. Declared like <see cref="ArrayMap{TKey,TValue}"/>, with a size and no initializer:
/// <c>[MaxEntries(4)] static ProgramArray next;</c>. <see cref="TailCall"/> jumps to the program in a slot.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_PROG_ARRAY/"/>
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
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_RINGBUF/"/>
public sealed class RingBuffer
{
    private RingBuffer() { }

    /// <summary>How much of the buffer is in use, its size or where the reader and writer are (<c>bpf_ringbuf_query</c>, Linux 5.8).</summary>
    [HelperStub("ringbuf_query", "0,1")]
    public ulong Query(RingbufQueryFlags what) => throw KernelOnly.Exception();

    /// <summary>
    /// Copies <paramref name="value"/> into the buffer as one event (<c>bpf_ringbuf_output</c>). False when the buffer is full and the event is lost. The flags say whether to wake
    /// the host that is waiting on the buffer: by default the kernel decides, <see cref="RingbufFlags.NoWakeup"/> never does and <see cref="RingbufFlags.ForceWakeup"/> always does.
    /// </summary>
    public bool Output<T>(in T value, RingbufFlags flags = 0) where T : unmanaged => throw KernelOnly.Exception();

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

/// <summary>
/// A ring buffer that carries one kind of event, <typeparamref name="TEvent"/> (<c>BPF_MAP_TYPE_RINGBUF</c>, Linux 5.8): the same buffer as <see cref="RingBuffer"/>, with the event's type
/// in the field's own type, so a program cannot send anything else into it and a host can be handed the buffer already typed. Declared the same way:
/// <c>[MaxEntries(1 &lt;&lt; 16)] static RingBuffer&lt;PacketEvent&gt; events;</c>. The untyped <see cref="RingBuffer"/> stays for a buffer that carries records of more than one type.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_RINGBUF/"/>
public sealed class RingBuffer<TEvent> where TEvent : unmanaged
{
    private RingBuffer() { }

    /// <summary>Copies <paramref name="value"/> into the buffer as one event (<c>bpf_ringbuf_output</c>); see <see cref="RingBuffer.Output{T}"/>.</summary>
    public bool Output(in TEvent value, RingbufFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>Reserves room for one event (<c>bpf_ringbuf_reserve</c>), to be filled in place and then <see cref="Submit"/>ted or <see cref="Discard"/>ed, on every path; see <see cref="RingBuffer.Reserve{T}"/>.</summary>
    public MapValue<TEvent> Reserve() => throw KernelOnly.Exception();

    /// <summary>Makes a reserved record visible to the host (<c>bpf_ringbuf_submit</c>).</summary>
    public void Submit(MapValue<TEvent> record, RingbufFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>Gives a reserved record back without sending it (<c>bpf_ringbuf_discard</c>).</summary>
    public void Discard(MapValue<TEvent> record, RingbufFlags flags = 0) => throw KernelOnly.Exception();
}

/// <summary>
/// A dynamic pointer (<c>struct bpf_dynptr</c>): memory whose bounds the kernel keeps and checks, made by <c>Bpf.DynptrFromMem</c> or
/// <c>Bpf.RingbufReserveDynptr</c>. It lives on the program's stack and only helpers look inside it.
/// </summary>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct BpfDynptr
{
    private ulong _opaque0, _opaque1;
}

/// <summary>
/// A spin lock in a map value (<c>struct bpf_spin_lock</c>, Linux 5.1), taken with <c>Bpf.SpinLock</c> and released with <c>Bpf.SpinUnlock</c>. While it is held
/// the program calls nothing else. Network programs have it; tracing programs do not.
/// </summary>
[KernelType("bpf_spin_lock")]
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct BpfSpinLock
{
    private uint _value;
}

/// <summary>
/// A timer in a map value (<c>struct bpf_timer</c>, Linux 5.15): set up with the map's <c>InitTimer</c> and <c>SetTimerCallback</c>, started with
/// <c>Bpf.TimerStart</c>. It lives as long as its element does.
/// </summary>
[KernelType("bpf_timer")]
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct BpfTimer
{
    private ulong _opaque0, _opaque1;
}
