# Maps from the application

```csharp
public sealed class BpfMap<TKey, TValue>
    where TKey : unmanaged where TValue : unmanaged
{
    public bool TryGetValue(in TKey key, out TValue value);
    public TValue this[in TKey key] { get; set; }
    public void Update(in TKey key, in TValue value, MapUpdateFlags flags);
    public bool Delete(in TKey key);
    public IEnumerable<KeyValuePair<TKey, TValue>> Enumerate();   // GET_NEXT_KEY

    // BPF_MAP_*_BATCH, or the same one key at a time
    public int LookupBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values);
    public int LookupAndDeleteBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values);
    public void UpdateBatch(ReadOnlySpan<TKey> keys, ReadOnlySpan<TValue> values, MapUpdateFlags flags);
    public int DeleteBatch(ReadOnlySpan<TKey> keys);
    public List<KeyValuePair<TKey, TValue>> ReadAll();
    public List<KeyValuePair<TKey, TValue>> ReadAndClear();
    public void UpdateMany(IEnumerable<KeyValuePair<TKey, TValue>> entries, MapUpdateFlags flags);
    public int DeleteMany(IEnumerable<TKey> keys);
}
```

`sizeof(TValue)` is validated against the map's actual `value_size` on construction.

## Per-CPU maps

They get their own type. The value is really an array of `nr_cpus` entries, each padded to 8 bytes, and every eBPF
binding that papers over this produces confused users:

```csharp
public sealed class PerCpuMap<TKey, TValue> // returns ReadOnlySpan<TValue>
{
    public ReadOnlySpan<TValue> this[in TKey key] { get; }
    public TValue Sum(in TKey key);
    public TAcc Aggregate<TAcc>(in TKey key, TAcc seed, Func<TAcc, TValue, TAcc> f);
}
```

## Other map types

Each has its own view (`BpfObjectMap.As…`), with the operations the kernel gives that type from user space and nothing
else:

- perf event array (`AsPerfEventArray` for counters, `AsPerfBuffer<T>` to [consume events](ring-and-perf-buffers.md))
- stack traces and cgroup arrays
- device, CPU and XSK maps (a device map takes an interface and a program)
- sockmap, sockhash and reuseport array
- storage maps, by a descriptor of the socket, file, task or cgroup the value belongs to
- maps of maps, which hold other maps (`CreateInner`)
- bloom filter, user ring buffer (a producer) and arena

Most views are of the object's map and hold nothing. Those that hold mappings and descriptors are described with the
[event buffers](ring-and-perf-buffers.md#who-disposes-them).

## Batch operations

Iterating a 100k-entry map one `GET_NEXT_KEY` at a time is two syscalls per entry. `BpfMap`, `BpfPerCpuMap` (the copies
of all elements in one span, `CpuCount` for each) and `BpfMapOfMaps` (ids out, maps in) have batched lookup,
lookup-and-delete, update and delete into the caller's spans, and `ReadAll`, `ReadAndClear`, `UpdateMany` and
`DeleteMany`. They are the kernel's batch commands where it has them for the map type, and the same one key at a time
where it does not. The other map types have no batch commands in any supported kernel.

The contract is the kernel's, with these choices:

- A read's position is an opaque `BpfBatchCursor`. A hash map's is a bucket number (4 bytes, whatever the keys are), any
  other map's a key, and `ENOENT` ends the read with a last partial count.
- A hash bucket with more elements than the buffer is `ENOSPC`: the span forms say so and lose nothing, and `ReadAll`
  and `ReadAndClear` grow the buffer and go on.
- A failed update or delete says how many elements were done before the one refused (`BpfException.ElementsDone`).
  Deleting skips keys that are not there.
- The batch update takes no `BPF_NOEXIST` or `BPF_EXIST`, so those go one at a time.
- Older kernels end an array-of-maps lookup with `EINTR` at an empty slot; the rest is then read key by key.
- Nothing is atomic. On the per-key path, lookup-and-delete is a lookup and then a delete.
