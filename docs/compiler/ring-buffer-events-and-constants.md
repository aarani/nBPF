# Ring buffer events and host-set constants

- **What was already there.** `.rodata`, `.data` and `.bss` (static fields of the object, not `const`s, `static readonly` going to
  `.rodata`) were written by the object writer in M5 and checked in the kernel in M6 (`Globals`). What M11 adds is the
  ring buffer, and a way for the host to set the constants.
- **Typed ring buffer and shared types** (after M13).

  `RingBuffer<TEvent>` is the same map with the event type in the field's type: its members take no type argument
  (`Output(in e)`, `Reserve()`, `Submit`, `Discard`), the intrinsics normalize to the untyped ones with the size from
  the buffer's type argument, and the result is the same instructions and the same map (a test compiles `Events` and
  `TypedEvents`, which differ only in the field's type, and compares them; changing the size computation fails it).

  The map's `Value` records the event type in the compiler, and the object says it too, by a decl tag: a ring buffer's
  BTF definition has only `type` and `max_entries`, and a `value` member would make libbpf create the map with a value
  size the kernel refuses, so the event struct itself is tagged (`BTF_KIND_DECL_TAG`, text `nbpf:ringbuf:<map name>`,
  `component_idx` -1) and a host skeleton reads it to type the buffer. libbpf and bpftool read the tag and load the
  object (checked with bpftool 6.8); for a kernel before 5.16 the loader rewrites it, as libbpf does.

  Layouts of types in other assemblies were already followed when the assembly sits beside the program's (a project
  reference); a package's assemblies do not, in a library, so `Nbpf.Compiler.targets` now passes every reference that is
  not the framework's to the compiler (it passed `Nbpf.*` only), and a changed shared assembly is an input of the
  target.

  **Struct keys of hash maps** were refused (`Lookup(TKey key)` by value hits NBPF2011) while the trie took `in TKey`;
  the hash, per-CPU hash and LRU maps now take `in TKey` for `Lookup`, `Update` and `Delete`.

  Nothing in the compiler changed: the backend already treated a key that arrives as an address (a pointer-shaped
  operand) as the helper's argument, and a scalar `Lookup(0)` becomes a temporary whose address is taken, so scalar keys
  take the same route (the compiled-versus-clang oracle comparisons all still agree). The array maps keep a by-value
  key, which is always a `uint`.
- **Ring buffer.** `RingBuffer` is a map type (`[MaxEntries(1 << 16)] static RingBuffer events;`, BPF type 27, no key or
  value, written to BTF the way libbpf does).

  `events.Output(value)` copies a local into the buffer (`bpf_ringbuf_output`); `events.Reserve<T>()` reserves a record
  in the buffer itself (`bpf_ringbuf_reserve`) and returns a `MapValue<T>`, so the existing null check applies
  unchanged, and `Submit(record)` and `Discard(record)` release it. The record is written through `ref var e = ref
  record.Value`. A new IR operation, `RingbufReserve`, carries the reservation, and the backend lowers it to the helper
  with the size as an immediate.
- **Unreleased records are a compile error** (NBPF1002, `RecordReferences`). The kernel holds a reference to a reserved
  record until it is submitted or discarded and refuses a program that returns with one open ("Unreleased reference", at
  an instruction). This follows each reservation along every path of a function, and reports a return reached with it
  open at the `Reserve` call.

  A record is not open on the edge where it is known to be null, which says nothing of the other edges into the same
  block: paths that differ are not merged, so `if (x == 3 || record.IsNull) return ...;` leaves the record open when `x`
  is 3. Where two records meet in one variable (`c ? a : b`), each path keeps which of them it stands for, so releasing
  or testing it says nothing of the other.

  Before 6.4 the verifier forgets that a record it has seen tested is not null, and walks the null side of a second test
  with the record held, so for such a target that is NBPF1002 too; from 6.4 the second test goes one way. A record
  submitted before its null check is NBPF1001. It stays inside one function: a record cannot be passed to another.
- **Host side** (new in `Nbpf.Core`). `BpfLoadOptions.Constants` writes values for read-only globals, by name, into
  `.rodata` before the map is frozen and before any program is verified, so the verifier sees constants and
  prunes what they decide; an unknown name, or a value that does not fit the global (1, 2, 4 or 8 bytes), throws.
  `BpfObjectMap.AsRingBuf<T>()` wraps an object's ring buffer map in the loader's existing consumer, which shares
  the map's fd and must not outlive the object.
- **How it is checked.**

  On **6.8.12 and 6.18.64**, with the host's own consumer reading what the programs wrote: a copied and a reserved event
  come out in order with the compiled-in tag; with constants set, a frame below the threshold makes no event (discarded
  in one program, skipped in the other), the tag is the host's, and `.bss` shows that every frame was seen; `.rodata` is
  frozen after load; a name that is not a read-only global, a writable global, and values that do not fit are refused.

  On the host, the misuse fixture (`RingBufferMisuse`) marks a record that is never released, one released on only one
  path, one submitted before its check, and the correct patterns (both release paths, a record per loop iteration, a
  copy) that must pass.

  Mutations that make a test fail: a record on the null edge counted as open, `Submit` not releasing, returns not
  checked, and a reservation smaller than the record (the verifier refuses the write). The loader's own suite passes on
  6.18 except two sysctl tests that need a writable `/proc/sys`, which the container does not give; they fail the same
  way before this change.
- **A full buffer.** `Output` returns whether the event fit, so a program can count what it drops.
- **Not done.** `Reserve` takes no flags. The size
  of a record is a compile-time constant. Constants are integers; a `.data` initial value cannot be set from the host,
  and nothing can change `.rodata` after load. The fixtures that use a ring buffer are XDP programs (ring buffers need 5.8, so the 5.15 floor has them and ran them).
