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

Validate `sizeof(TValue)` against the map's actual `value_size` on construction.

**Per-CPU maps get their own type.** The value is really an array of `nr_cpus` entries,
each padded to 8 bytes, and every eBPF binding that papers over this produces confused
users:

```csharp
public sealed class PerCpuMap<TKey, TValue> // returns ReadOnlySpan<TValue>
{
    public ReadOnlySpan<TValue> this[in TKey key] { get; }
    public TValue Sum(in TKey key);
    public TAcc Aggregate<TAcc>(in TKey key, TAcc seed, Func<TAcc, TValue, TAcc> f);
}
```

**The other map types** each have their own view (`BpfObjectMap.As…`), with the operations the kernel gives that
type from user space and nothing else: a device map takes an interface and a program, a storage map a descriptor of
what the value belongs to, a map of maps another map. **Built.**

**Batch ops matter more than they look.** Iterating a 100k-entry map one `GET_NEXT_KEY`
at a time is two syscalls per entry. **Built** for `BpfMap`, `BpfPerCpuMap` (the copies of
all elements in one span, `CpuCount` for each) and `BpfMapOfMaps` (ids out, maps in); the
other map types have no batch commands in any supported kernel. The contract is the
kernel's, with these choices:
- A read's position is an opaque `BpfBatchCursor`. A hash map's is a bucket number (4
  bytes, whatever the keys are), any other map's a key, and `ENOENT` ends the read with a
  last partial count.
- A hash bucket with more elements than the buffer is `ENOSPC`: the span forms say so and
  lose nothing, and `ReadAll` and `ReadAndClear` grow the buffer and go on.
- A failed update or delete says how many elements were done before the one refused
  (`BpfException.ElementsDone`). Deleting skips keys that are not there.
- The batch update takes no `BPF_NOEXIST` or `BPF_EXIST`, so those go one at a time.
- Older kernels end an array-of-maps lookup with `EINTR` at an empty slot; the rest is
  then read key by key.
- Nothing is atomic. On the per-key path, lookup-and-delete is a lookup and then a delete.
