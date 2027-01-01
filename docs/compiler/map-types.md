# Map types

Every kernel map type has a declaration, a static field of the object.

## Tables and sequences

- `ArrayMap`, `HashMap`, `PerCpuArrayMap`, `PerCpuHashMap`, `LruHashMap` and `LruPerCpuHashMap` share `Lookup`, `Update`
  and `Delete` (one table, `KernelSurface.KeyedMaps`, gives each its kernel type). `Update` and `Delete` (and the socket
  maps' `Delete`) say with a `bool` whether the helper returned 0; a program that ignores it gets no instruction for it.
  The hash-style maps take a struct key by `in` (`HashMap<FlowKey, ulong>`), as the trie does.
- A per-CPU map's `Lookup` is the running CPU's copy. The host reads all of them with
  `BpfObjectMap.AsPerCpu<TKey, TValue>()` (each value is an array, one copy per possible CPU), and `AsTyped` refuses a
  per-CPU map, because the kernel would write a copy for every CPU into a one-value buffer.
- `LpmTrieMap<TKey, TValue>` is longest-prefix match: the key is the kernel's `bpf_lpm_trie_key`, a `uint` prefix length
  and the data at byte 4, like `Ipv4LpmKey` and `Ipv6LpmKey`. The object asks for `BPF_F_NO_PREALLOC`, which the kernel
  requires, and a key whose first field is not 32 bits or whose data is not at byte 4 is a compile error.
- `QueueMap<T>` and `StackMap<T>` hold values in an order, with no keys: `Push(in value, flags)`, `Pop(out value)` and
  `Peek(out value)` (the helpers `bpf_map_push_elem`, `bpf_map_pop_elem` and `bpf_map_peek_elem`) each say with a `bool`
  whether they worked, and the compiler zeroes the `out` value on a `false` (from
  6.6 a call that cannot have the lock, `-EBUSY`, writes nothing). `MapUpdateFlags.Exist` makes a push to a full map drop
  the oldest. The host gets a `BpfSequenceMap<T>` from `AsSequence<T>()` (`Push`, `TryPeek`, `TryPop`, the last with `BPF_MAP_LOOKUP_AND_DELETE_ELEM`), and `AsTyped`
  refuses these maps.
- `[PinByName]` is libbpf's `__uint(pinning, LIBBPF_PIN_BY_NAME)`: the compiler writes the `pinning` member into the
  map's BTF definition and nothing into the program's code. Where the pin goes is the
  [host's choice](../attach/pinning-and-privileges.md). On a field that is not a map it is a compile error.

All of these are tested in real kernels.

## Other maps One table (`Frontend/MapSurface.cs`)

gives each type its kernel number and its BTF definition, and the object model, the restriction checker and the IR builder read it.

| Declaration | Kernel map | What a program does with it |
|---|---|---|
| `PerfEventArray` | `PERF_EVENT_ARRAY` | `Output`, `SkbOutput`, `XdpOutput`, `Read`, `ReadValue` |
| `StackTraceMap` | `STACK_TRACE` | `GetStackId` |
| `CgroupArray` | `CGROUP_ARRAY` | `CurrentTaskUnderCgroup`, `SkbUnderCgroup` |
| `DevMap<T>`, `DevMapHash<T>`, `CpuMap<T>`, `XskMap` | the redirect maps | `Redirect` (`bpf_redirect_map`, which gives the program's `XdpAction`), `Lookup` |
| `SockMap`, `SockHash<TKey>` | socket maps | `Lookup` (a `BpfSocket` to release), `Delete`, `Redirect` (an `sk_skb` program's verdict) |
| `ReusePortSockArray` | `REUSEPORT_SOCKARRAY` | what a reuseport program chooses a socket from |
| `SkStorage<T>`, `InodeStorage<T>`, `TaskStorage<T>`, `CgrpStorage<T>` | storage maps | `Get`, `GetOrCreate`, `Delete` |
| `CgroupStorage<T>`, `PerCpuCgroupStorage<T>` | the legacy cgroup storage | `Get` |
| `ArrayOfMaps<TMap>`, `HashOfMaps<TKey, TMap>` | maps of maps | `Lookup`, then `Map` of the checked result |
| `BloomFilter<T>` | `BLOOM_FILTER` | `Add`, `MayContain` |
| `UserRingBuffer` | `USER_RINGBUF` | `Drain` (a `[BpfCallback]` over each record) |
| `Arena` | `ARENA` | `[ArenaGlobal]` fields and `Ref<T>(address)` |

- **The definition is what the kernel accepts for the type.** A map whose key or value the kernel takes no BTF for has
  `key_size` and `value_size`; a storage map has the BTF types (which the kernel requires), no `max_entries` and
  `BPF_F_NO_PREALLOC`; an arena has `BPF_F_MMAPABLE`.

  What a type needs beyond `[MaxEntries]` is an attribute: `[StackDepth]`, `[BloomHashes]` (`map_extra`),
  `[InnerMaxEntries]`, `[InnerMapFlags]` and `[ArenaAddress]` (an arena's `map_extra`, which a pinned arena needs to be
  mapped by another load). An attribute is refused where it would say nothing: a map's on a field that is not a map, or
  one kind's on a map of another kind (a map of maps takes its inner maps'). So is `[ThreadStatic]`: BPF has no
  thread-local storage, and a global is one for all CPUs.
- **What the compiler refuses and what the kernel does.**

  A declaration that every kernel would refuse is a compile error where the compiler checks it: a size of no entries, an
  array or per-CPU array whose key is not 4 bytes, a ring buffer (either way round) whose size is not a power of two of
  at least 4096 bytes, `[StackDepth]` outside 1 to 655360, more than 15 `[BloomHashes]`, an arena over 4 GB, an
  `[ArenaAddress]` that is not 4096-byte aligned or puts the arena across a 4 GB boundary, and the value and inner map
  types a map cannot have.

  So are keys and values larger than the kernel creates the map with (`Analysis/MapLimits`, from each type's
  `map_alloc_check`): a hash map's key and value of 4 MiB less 48 bytes together, a per-CPU value over 32768 bytes, a
  queue's, stack's or bloom filter's value over 4 MiB (and an array's on a target before 6.0), a trie's key over 260
  bytes or value over 4 MiB less 296 bytes (less 280 from 6.13), a sockhash key over 512 bytes and a storage map's value
  over 65407 bytes.

  Where such a limit follows the page size it is x86_64's, the architecture the kernels are tested on.

  A limit of the machine the object is loaded on is not guessed at, and the kernel refuses the map as the object loads:
  where pages are larger than 4096 bytes (some arm64 and others), a ring's size and an arena's address are multiples of
  that page and an arena's `max_entries` counts it; and `[StackDepth]` is at most `kernel.perf_event_max_stack`, 127
  unless it was raised.
- **Maps of maps.** The definition has a `values` member that points at the inner map's definition, as libbpf's idiom does. `Lookup` gives an `InnerMap<TMap>`,
  checked for null like a value; its `Map` is a map of the type argument's shape, so it has the operations a map field of that type has. The host puts maps in.
- **Programs of device and CPU maps** are `[XdpDevMap]` and `[XdpCpuMap]` methods (sections `xdp/devmap` and `xdp/cpumap`, or with `Frags = true` their `xdp.frags/…` forms, whose expected attach type the loader
  sets). They are not attached: the host puts them in a map's entry.
- **Arena pointers.** The arena is in BPF address space 1. `[ArenaGlobal]` fields go in the `.addr_space.1` section, and
  the loader [places them in the arena](../loader/object-loading.md#maps), where libbpf does.

  An access to one, and `Ref<T>` of an address (an arena pointer as the host or the arena holds it), are
  `addr_space_cast`s to address space 0, which the verifier and the JIT turn into the kernel's view. A program must
  reference the arena to cast, so the backend loads the map once in such a function.
- **Arena pages** are kfuncs, generated with the rest: `Kfuncs.BpfArenaAllocPages`, `BpfArenaFreePages` and `BpfArenaReservePages` take the arena (an `Arena`, no
  other map) and addresses in it as `ulong`, which `Ref<T>` reaches. Which program types may call them, and whether the program has to be sleepable, is the kernel's to say.
- **Socket maps.** The helpers that redirect to their sockets, fill them and pick from them are members: `SockMap.Redirect` and `SockHash.Redirect` (for `sk_skb`
  and `sk_msg` programs), their `Update` (`sockops`) and `ReusePortSockArray.Select` (`sk_reuseport`). Newer kernels take `Delete` from fewer program types, which the compiler
  [warns about or refuses](helpers.md#the-helper-table); the host's `Remove` is as before.
- **Release.** A map type newer than the default target (5.15) is refused by the loader on an older kernel with the release it needs; helpers newer than the target
  are compile errors, so user ring buffers and cgroup storage want `--target-kernel`.
