# Loading an object

- **Object loader** (`Nbpf.Core.ObjectFile.BpfObject`) — loads a clang-compiled `.bpf.o` end to end: creates the
  BTF-defined `.maps` maps, materializes `.rodata`, `.data`, `.bss` and every `.rodata.*`, `.data.*` and `.bss.*`
  section (string literals, `SEC(".data.foo")`) as single-entry array maps named after their section, sized from the ELF
  (freezing the read-only ones, `.data.rel.ro` among them, so the verifier treats them as constant), a per-CPU array for
  each `.percpu` section (7.3), applies map, global-data, and subprogram-call relocations, gives a program that uses
  `callx` (7.4) its own copy of read-only data with pointers to functions in it, and loads every program.

  The relocation engine itself is pure and tested instruction-by-instruction on any host; the end-to-end load — real
  clang output accepted by the verifier, the phase 1 exit criterion — runs in the container tests. As libbpf, it
  refuses, before anything is made in the kernel, a big-endian object and a static function in a program section.

  An object with no `license` section is loaded with an empty license, as libbpf does, so the kernel refuses it GPL-only
  helpers; compiled C# objects always carry one (`[BpfObject(License = …)]`, `"GPL"` unless set).

- **The object's BTF in the kernel.** `BpfObject.Load` loads it (`BPF_BTF_LOAD`),
  once per object, and the object keeps the fd (`BpfObject.BtfHandle`).
  - First it fills in what clang leaves out: each `DATASEC`'s size, from the ELF
    section, and each global's offset, from its symbol. The same pass gives
    `Global<T>`, `BpfLoadOptions.Constants` and the skeleton generator the right
    offsets for a clang object with several globals in a section.
  - For an older kernel it rewrites records in place, as libbpf does: global
    functions become static (before 5.6), `FLOAT` an empty struct (5.13),
    `DECL_TAG` an integer (5.16), `TYPE_TAG` a `const` (5.17), and `ENUM64` a
    union, with enums losing their signedness flag (6.0). Each feature is probed
    once (`KernelFeatures.HasBtfFeature`), and only if the BTF uses it.
  - Programs are loaded with `func_info` and `line_info` from `.BTF.ext`, moved
    to the instructions of the linked program, so the verifier's log and
    `bpftool` show source lines. The kernel verifies a program's global
    functions on their own.
  - Maps are created with the BTF types of their keys and values (a global-data
    map's value is its `DATASEC`). Map types that take none (queue, stack, ring
    buffer and others) are created without.
  - Every other map type of the libbpf idiom loads too: `values` (the inner maps
    of a map of maps and a program array's programs, put in place at load),
    `map_extra`, an arena and its `__arena` variables, and `xdp/devmap` and
    `xdp/cpumap` programs (and their `xdp.frags/…` forms). A perf event array
    with no `max_entries` gets one for each possible CPU, as libbpf does; other
    sizes are the object's. A map or map feature the kernel is too old for says
    which release it needs.
  - `__arena` variables go where libbpf puts them: at the end of the arena, or,
    before Linux 7.0, at its start, since the verifier there takes no offset of
    512 MiB or more into a map's memory. The loader asks the kernel which.
  - **Typed views** (`BpfObjectMap.As…`): perf event array (`AsPerfEventArray`
    for counters, `AsPerfBuffer<T>` to consume events), stack traces, cgroup
    array, device, CPU and XSK maps, sockmap, sockhash and reuseport array,
    storage maps (by a descriptor of the socket, file, task or cgroup), maps of
    maps (with `CreateInner`), bloom filter, user ring buffer (a producer) and
    arena.
  - **Batch operations** on `BpfMap`, `BpfPerCpuMap` and `BpfMapOfMaps`: batched
    lookup, lookup-and-delete, update and delete into the caller's spans, and
    `ReadAll`, `ReadAndClear`, `UpdateMany` and `DeleteMany`. They are the
    kernel's batch commands where it has them for the map type, and the same one
    key at a time where it does not ([Maps from the application](maps.md)).
  - Most views are of the object's map and hold nothing. The ring buffer
    consumer (`AsRingBuf<T>`), the perf buffer consumer (`AsPerfBuffer<T>`) and
    the user ring buffer producer (`AsUserRingBuf`) hold mappings and
    descriptors: the caller disposes them, and a map gives one at a time (a
    second call before the first is disposed throws). Disposing a consumer stops
    it, also while it is blocked. A record whose handler throws is consumed by a
    perf buffer, and the next read goes on after it.
  - If the kernel refuses the BTF, the object loads without it, and
    `BpfObject.BtfError` says why.
