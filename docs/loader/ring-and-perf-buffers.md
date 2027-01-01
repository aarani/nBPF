# Ring and perf buffers

Consuming `BPF_MAP_TYPE_RINGBUF` means mmapping the consumer page RW and the producer
page + data area RO, with **the data area mapped twice** to make wraparound contiguous,
then `epoll` on the map fd.

Expose two APIs over the same machinery:

```csharp
// Ergonomic: copies out, takes a record from the ring only as the caller pulls it, cancellable
IAsyncEnumerable<TEvent> ReadAllAsync(CancellationToken ct);

// Zero-copy: ref points directly into mapped memory
delegate void RingBufferHandler<T>(scoped ref readonly T record) where T : unmanaged;
void Consume(RingBufferHandler<TEvent> handler, CancellationToken ct);
```

The `scoped` keyword is doing real work in the second signature — it makes it a
*compile error* for a handler to stash the ref beyond the callback, which is exactly the
lifetime bug this API would otherwise invite.

**Run the epoll loop on a dedicated thread**, not a thread-pool thread. A pool thread
blocked in `epoll_wait` is a pool thread you have stolen. `ReadAllAsync` takes records on the
caller's thread while there are any and uses such a thread only to wait. Add an `eventfd` to the epoll
set for prompt cancellation. `Dispose` never blocks: whoever is inside the ring releases it on leaving.

Ship a **perf-buffer implementation** too (per-CPU mmap'd rings) for pre-5.8 kernels,
behind the same interface. **Built** as `BpfPerfBuffer<TEvent>` (`Poll`, `Consume`, `ReadAllAsync`, and a count of
what was lost); its records say which CPU wrote them and may be longer than `TEvent`, so its handler has those two
extra arguments.

## Who disposes them

The ring buffer consumer (`AsRingBuf<T>`), the perf buffer consumer (`AsPerfBuffer<T>`) and the user ring buffer
producer (`AsUserRingBuf`) hold mappings and descriptors. The caller disposes them, and a map gives one at a time: a
second call before the first is disposed throws. Disposing a consumer stops it, also while it is blocked. A record whose
handler throws is consumed by a perf buffer, and the next read goes on after it.
