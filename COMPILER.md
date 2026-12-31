# Plan: C# → BPF compiler (direct backend)

**Status:** M0 (the authoring surface, a skeleton compiler project, the first
fixture and its oracle), M1 (the IL reader and `dump`) and M2 (the CFG, SSA IR and
pointer-kind analysis, with the `ir` command) and M3 (the restriction checker and stack
accounting) and M4 (the backend: instruction selection, register allocation, frame layout, with the
`asm` command) and M5 (the object writer: ELF, BTF and BTF.ext, with the `obj` command) and M6 (loading and running the
objects on 6.8 and 5.15) are done; M7 (the helper table) is mostly done: a program-return range check is
not (kfuncs are done); M8 (subprograms and tail calls), M9 (bounded loops), M11 (events and host-set constants) and M12 (verifier refusals
at the C# line) are done on 5.15, 6.8 and 6.18 (the first 5.15 run found three differences, see "What the 5.15 run settled"); M10
(CO-RE and the generated kernel types) is done; M13 (MSBuild integration) is done on the host and on 6.8 and 6.18, its verify step not yet
run on 5.15; M14 (hardening) is done (see "What M14 settled"). Programs can be written for XDP, TC, tracepoints, kprobes, fentry and fexit, with typed maps, flags, generated kernel types,
parameters typed from the kernel function's prototype and a context type for each tracepoint; packet
headers generated for every structure, raw packet pointers and a packet bounds analysis came after M13 ("Packet headers, raw pointers and packet bounds"); [Everything that remains](#everything-that-remains) at the end of §14 lists what is not done. Written after phase 3 of the
nBPF runtime loader was completed. [DESIGN.md §11.1](DESIGN.md#111-parallel-track-compiling-c-to-bpf)
summarizes it as a parallel track (replacing the old §13 entry "Writing the BPF
program itself in C#"), and STATUS.md says what exists. This file holds
the detail. Per AGENTS.md, every milestone updates all three.

## 1. Goal

Write BPF programs in a restricted subset of C#. Compile the IL of the
resulting assembly straight to a BPF ELF object, with **no clang in the build
or runtime path**. The object loads through the existing `Nbpf.Core` loader.

Success looks like: `dotnet build` on a project containing a C# XDP program
produces an object that loads, attaches, and passes the verifier on the
supported kernels, with verifier errors reported against the C# source line.

## 2. Scope

**In**
- Common program types: XDP, tracepoint, kprobe, cgroup, TC/TCX, fentry/fexit.
- Maps (BTF-defined), global data (`.data`, `.rodata`, `.bss`), ringbuf output.
- Helpers and kfuncs, with version and program-type checks.
- Subprograms and tail calls.
- Bounded loops.
- CO-RE field access on kernel types.
- `func_info` and `line_info` in BTF.ext, so verifier logs map to C# lines.
- Real register allocation with spills; stack-size accounting.
- Compile-time diagnostics for every restricted construct, at the C# line.
- MSBuild integration.
- Differential testing against clang-built oracles, using the existing CI.

**Out, by decision**
- Optimization passes.
- Heap abstractions (`Dictionary`, `new`, arenas, `bpf_obj_new` lowering).

The design must not preclude either. In practice: keep the IR clean and the
pass pipeline shaped so passes can be added later.

**Non-goals:** Windows eBPF backend, an IDE analyzer (that stays DESIGN phase 6, P4),
a generic .NET-to-BPF translator (this is a restricted subset, by design).

## 3. Decisions made

| # | Decision | Choice |
|---|---|---|
| 1 | Assemblies | `Nbpf.Kernel` (authoring surface), `Nbpf.Compiler` (build-time), and since M10 the generated kernel structures, separate so `Nbpf.Kernel` holds nothing derived from the kernel's internals: `Nbpf.Kernel.Types` (every structure's marker type and the curated accessors) and packages named for what is in them, `Nbpf.Kernel.Types.Net`, `.Fs`, `.Mm` and so on, for the rest (the compiler treats all of them as the surface) |
| 2 | Placement | Parallel track alongside phase 4 and later; does not block them |
| 3 | Authoring names | Idiomatic C#: `[Xdp]`, `[Tracepoint("sched", "sched_switch")]`, typed map classes (`ArrayMap<K,V>`) |
| 4 | Minimum kernel for compiled programs | **5.15** (the runtime loader still supports 5.4) |
| 5 | Target frameworks | **net10.0** for both `Nbpf.Kernel` and `Nbpf.Compiler`, so the compiler can reference `Nbpf.Core` directly |
| 6 | Build host | **`dotnet build` only.** Visual Studio's .NET Framework MSBuild is not supported, so nothing needs netstandard2.0. The build target runs the compiler as its own process rather than as an in-process task, because MSBuild's reused nodes keep task assemblies loaded and locked while the compiler itself is being developed (settled at M13: it stays a process) |
| 7 | Kernel verify | The optional verify step runs **locally too**, through the existing container/QEMU harness (`eng/test-linux.sh`, `CONTAINER_KERNEL`), not only in CI |
| 8 | Kernel types | All of them, generated from the repository's pinned BTF by DESIGN.md's P3 generator (`Vmlinux.*`), not hand-declared. P3 moves up to DESIGN phase 5 so it lands before M10 |
| 9 | Kernel pointers | **`KPtr<T>`, a read-only handle that is followed through generated accessors, never dereferenced.** `T` is a marker that names the structure (its layout, where code holds the bytes, is `Nbpf.Kernel.Structs.T`); the compiler turns accessor calls into CO-RE loads. See "Kernel pointers (decision 9)" |
| 10 | Nothing is copied by hand | Every struct, enum, flag, helper, kfunc, program type, map type and context a program needs is **generated from pinned kernel headers and BTF**, with the headers' documentation and an SPDX license line, and is **trimmed from outputs**: an object holds only the BTF its program touched. A partly-there surface is a gap to close, listed in §14 "Surface completeness" |
| 11 | PascalCase everywhere | Every generated name is PascalCase, kernel types and fields included (`task_struct` is `TaskStruct`, `skc_dport` is `SkcDport`, `__sk_common` is `SkCommon`). The rule is mechanical and written in DESIGN.md §6.3; where it cannot tell two kernel names apart (or gives none) the generator stops and asks for a line in `eng/vmlinux/names.txt`, never a number; attributes keep the real kernel names |

Consequence of decision 4: the compiled-program tests are not run on the 5.4 and
5.10 QEMU jobs, since nothing promises that those kernels take what the compiler
writes. CI needs a 5.15 kernel built the same way as the 5.4 one. The older jobs
run the loader suite, and two classes of the compiled-program tests whose objects
they do load, the checksum rewrites and the tunnel keys (DESIGN §8.4). STATUS and
DESIGN must state that the two floors differ.

## 4. Assemblies

- **`Nbpf.Kernel`**: attributes, helper stubs, map types, kernel context types.
  No logic. Referenced by user programs. Compiles as ordinary C# for host-side
  use too.
- **`Nbpf.Compiler`**: IL reader, IR, restriction checker, backend, ELF writer,
  BTF writer. Build-time only, so it may be heavy.
- `Nbpf.Core` is untouched; the compiler consumes its instruction model, BTF
  reader and loader.

### Authoring surface (decided)

- **One `[BpfObject]` static class is one `.o`.** Its maps and global data are
  shared by its programs; an assembly may hold several objects. A class that is not
  static is refused (NBPF3008), so every program and callback is a static method, with
  its context in R1, and every map and global a static field.
- **Maps are attributed fields, with no initializer:**
  `[MaxEntries(1)] static ArrayMap<uint, ulong> drops;`. No static-constructor IL
  to recognize.
- **Lookups return a ref struct.** Check `IsNull`, then use `ref v.Value`.
  Reading `Value` without the check is a compile error (§6's null-check
  refinement). Ringbuf reservations work the same way, and a path that neither
  submits nor discards one is a compile error.
- **Packets are read through a bounds-checked cursor** (`ctx.Packet.TryRead`,
  `RefAt`). Raw `Data`/`DataEnd` pointers are available in `unsafe` code as an
  escape hatch; both lower to the same code, and the compiler proves both inside the packet
  (see "Packet headers, raw pointers and packet bounds").
- **Headers are generated, not written:** every structure of the pinned BTF has a value type in
  `Nbpf.Kernel.Structs` (`Ethhdr`, `Iphdr`, `Tcphdr`, ...) with the kernel's layout.
- **The context is passed by value:** `Filter(XdpContext ctx)`, a struct
  wrapping the R1 pointer.
- **`.rodata` config is a `static readonly` field with an initializer,** set by
  the host before load (M11). This is the one static-constructor shape the
  compiler recognizes, and only for constants stored in the class's own fields. A map or global is found by which field
  it is, never by the field's name alone.
- **Kernel types are generated, not hand-written, and all of them are there:** `Vmlinux.Sock` and the like,
  from the pinned BTF by P3 (decisions 8, 10 and 11). Each field access emits a CO-RE
  relocation (M10), so the offsets in the generated struct are only defaults.
- **Helpers are `Bpf.*`** (`Bpf.KtimeGetNs()`, `Bpf.GetCurrentPidTgid()`),
  PascalCase versions of the kernel names, generated (M7) from the kernel's own headers, with the release
  that added each one. Every helper is accounted for by the generator: a `Bpf.*` stub, a `Vmlinux.*` one in
  `Nbpf.Kernel.Types`, or a member of a map
  ("Helpers that take more than integers" below).
- **Atomics are `Atomic.*`,** not `Interlocked`. `Atomic.Add` returns nothing, so
  it emits a plain atomic add; `Atomic.FetchAdd` returns the old value.

The XDP drop counter, the M0/M6 fixture, in this surface:

```csharp
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class XdpDrop
{
    static readonly ushort BlockedPort = 13132;        // .rodata
    [MaxEntries(1)] static ArrayMap<uint, ulong> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip) return XdpAction.Pass;
        if (!p.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp) return XdpAction.Pass;
        if (!p.TryRead(14 + ip.Ihl * 4, out Udphdr udp)) return XdpAction.Pass;
        if (udp.Dest != BlockedPort) return XdpAction.Pass;

        var n = drops.Lookup(0);
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return XdpAction.Drop;
    }
}
```

And fentry with generated kernel types:

```csharp
[Fentry("tcp_v4_connect")]
static int OnConnect(KPtr<Vmlinux.Sock> sk)         // kernel BTF pointer
{
    ushort port = sk.SkCommon.SkcDport;             // CO-RE relocation
    return 0;
}
```

M0 fixed the names in the first sample (it is now `tests/Nbpf.Compiler.Fixtures/XdpDrop.cs`,
unchanged from above). The second sample shows how a kernel pointer is spelled, which decision 9 settled.

### Kernel pointers (decision 9)

**The problem.** A BPF program has to follow kernel pointers, while DESIGN.md §6.3 made `KPtr<T>`
deliberately not dereferenceable and noted that a `ref struct` cannot be pointed to. One generated
type has to serve host code (a struct copied out of `PROG_TEST_RUN` input or a ring buffer event) and
BPF code (a field read through a live kernel address). Unsafe pointers (`Vmlinux.Sock*`) were rejected:
they allow arithmetic and casts, they need `unsafe` everywhere, and nothing then marks a read as a
kernel read.

**The decision.** Three pieces, none needing a new language feature:

1. **`KPtr<T>` is a `readonly struct` over a `ulong`**, in `Nbpf.Kernel`. It has `IsNull` and equality.
   It has no arithmetic, no casts and no write access. The compiler lowers it to a scalar tagged as a
   kernel pointer of a known BTF type.
2. **Fields are read through generated accessors on `KPtr<T>`**, C# 14 extension members, so the
   metadata cost is one accessor per field the program touches (every field has one, and the compiler emits only the ones a program uses):
   `sk.SkCommon.SkcDport`, `task.Pid`. A scalar field's accessor returns the value. A pointer field's returns
   a `KPtr<U>`. An embedded struct's returns a `KPtr<U>` at the member's address, which is how
   `&sk->__sk_common` works in C, so chains compose (`sk.SkCommon.SkcDport`). Each accessor carries
   `[KernelField("sock", "__sk_common.skc_dport")]`, naming the struct and the member path by the kernel's own
   names. The C# names are PascalCase (decision 11); the attribute keeps the kernel's spelling because that is what
   BTF and the relocation use.
3. **The generated `T` is a marker.** A BPF program never holds a `T`, only a `KPtr<T>`, so `Vmlinux.TaskStruct`
   names the structure and holds nothing. The layout is a second type of the same name,
   `Nbpf.Kernel.Structs.TaskStruct`, for code that holds the bytes: a header read from a packet, or a copy on the
   host (see "Packet headers, raw pointers and packet bounds"). (The plan had one `T` that is a value struct on demand; the layouts
   could not be the markers themselves, since the markers are in the core and the layouts in the packages.)

**How the compiler lowers an accessor.** It recognizes the call by its attribute and emits:

- the read of the field at its default offset, with a **CO-RE relocation record** in `.BTF.ext` (field
  byte offset; bitfield accessors will use the left/right-shift forms), so the loader's existing resolver
  (`Nbpf.Btf.CoreReloResolver`) rewrites the offset for the running kernel;
- a local BTF type for the struct, holding only the members the program touches, as clang does with
  `preserve_access_index`. A relocation's access string is a member's index in *that* struct.

**What the compiler reads of the kernel's BTF.** For a field read it needs nothing but the attribute: the struct name, the
member name and the default offset, and the accessor's C# type gives the member's size and sign, which is all the local type
needs; the loader resolves the relocation against the running kernel's BTF at load time. Programs on kernel functions need more,
and the compiler carries the BTF the repository pins (`eng/vmlinux`) as a resource for them: the prototype of the probed
function, which a program's parameters are checked against, and the shape of structures, which says where a plain load is
allowed (below). It is never the running kernel's, so a build gives the same result on every machine (DESIGN §6.5).

**Finding the attribute.** For a C# 14 extension property, the compiler puts `[KernelField]` on the property inside
the extension block's group type, not on the `get_Pid` method a call site names. The compiler pairs them by property
name and receiver type (the group's marker type has one method, `<Extension>$(receiver)`). A plain method carrying the
attribute works too. The accessor itself never runs and has no body that matters; it throws on the host.

**Trusted or raw.** The compiler decides per pointer how a load is made (`PtrKind.KernelBtf` in the IR):

- A pointer is one the verifier knows the kernel type of (`PTR_TO_BTF_ID`) when it is a pointer argument of an `[Fentry]`
  or `[Fexit]` program; when it is read from such a pointer and the kernel's member is a pointer to a structure or union;
  when it is an address inside such a structure (an embedded struct, an array element at a constant index); and when every
  source of it is such (a loop's variable, a parameter of a function every caller of which passes such pointers). A read
  through it is a plain load, which the verifier checks against the type and which gives 0 for a bad address.
- Anything else is a raw address, read with `bpf_probe_read_kernel` into a stack slot: everything a `[Kprobe]` or
  `[Tracepoint]` program has, `Vmlinux.CurrentTask()`, a value that is one or the other, bit-fields, an array element at a
  run-time index, and a parameter declared `[Unchecked]` as another structure than the kernel's.
- Before a plain load the compiler walks the pinned structure as the verifier does (`btf_struct_walk`: in a union the first
  member that covers the offset decides) and probe reads where the walk would refuse it, or would not give a pointer.

A probe read is valid wherever a plain load is, so falling back is never an error. The IR carries a field read as
`KernelLoad` until the pointer kinds are known, and `Analysis/KernelLoads` then makes it one or the other.

**Programs on kernel functions.** `[Fentry]`, `[Fexit]`, `[Kprobe]` and `[Kretprobe]` programs declare what they take:

```csharp
[Fexit("tcp_v4_connect")]
public static int OnConnected(FexitContext ctx, KPtr<Vmlinux.Sock> sk, ulong uaddr, int addrLen, int ret)
```

- An optional `FentryContext`, `FexitContext` or `KprobeContext` first; then the function's arguments in order, or the first
  of them; then, for an fexit, after all of them, what it returned. A kretprobe can take only the return value.
- The compiler checks each against the function's prototype (NBPF2007): a pointer is a `KPtr<T>` of the kernel's structure,
  `KPtr<Vmlinux.Void>` or a 64-bit integer; an integer or enum the C# integer of its size and sign (`bool` for `_Bool`); a
  structure passed by value an integer of its size. A kernel whose function has another type there than the pinned one is what
  `[Unchecked]` on the parameter is for.
- A function of a module is named as libbpf names it, `[Fentry("nf_conntrack:nf_conntrack_in")]`, or by its name alone where the kernel has none of that name,
  and its parameters are checked against the module's prototype where the pinned modules have it (`eng/vmlinux`).
- A function neither the pinned kernel nor its pinned modules have (another module's, a point inside a function) leaves the parameters unchecked, read in
  order as declared, with a warning (NBPF3006).
- The program compiles to a function of one argument, the context, as the kernel calls it; the parameters are read from it at
  the start: context slots for fentry and fexit, registers of `struct pt_regs` (x86_64's or arm64's, by CO-RE) for a kprobe,
  which can therefore take the first six arguments at most.
- An fentry or fexit program returns 0, which the verifier requires (NBPF2007 for a return that may be another value).

**Uprobes, multi probes and USDT.** `[KprobeMulti]`, `[Uprobe]`, `[UprobeMulti]`, their return forms and `[Usdt]` are all
kprobe programs; the section is what tells them apart, and it is libbpf's.

- A kprobe_multi program that names one function is checked against its prototype like a kprobe; with a pattern or no name
  there is no one prototype, and the parameters are read as declared. A user-space function has no prototype to read at all,
  so a uprobe's parameters are integers, and a pointer is refused as a `KPtr<T>`: it is an address in another address space,
  read with `Bpf.ProbeReadUser`.
- **USDT arguments are read by C# in `Nbpf.Kernel`** (`UsdtRuntime`, the counterpart of libbpf's `usdt.bpf.h`), inlined into
  the program, with libbpf's map name and the layout of libbpf 1.7 (a 304-byte `struct __bpf_usdt_spec`, which has the index
  register and scale of an indexed argument) so one loader serves C and C# objects. The object gets the map only if it has a
  `[Usdt]` program. The spec id is the attach cookie, which the compiled programs' floor of 5.15 has, so there is no address map.
  An argument index is a constant: the offset into the map value is then fixed, and the verifier needs no bound proved.
- A parameter of a `[Usdt]` program is the argument at its position; one the probe lacks or that cannot be read is 0, as
  libbpf's `BPF_USDT` leaves it unchecked. `TryArg` is for telling them apart.
- **`[Xdp(Frags = true)]`** is `xdp.frags`. The kernel loads it only from 5.18, so its helpers are checked against 5.18
  when the target is older.

**Tracepoint context types.** A `[Tracepoint]` program takes `TracepointContext`, which has no fields, or the event's own type,
`Tracepoints.<Group>.<Event>` from `Nbpf.Kernel.Types.Tracepoints`, which must be the event the attribute names.
`eng/gen-tracepoints.cs` generates one for each event of a pinned list of tracefs formats (`eng/tracefs`, written by
`eng/dump-tracefs.sh`), with the kernel structure of the record (`trace_event_raw_*`) from the pinned BTF:

- A number is a property, read with one load of the context (a probe read where it is not aligned); a pointer to a structure is
  a `KPtr<T>`, any other pointer a `ulong`. An array is a method that takes an index, and a `Read` method that copies it; a
  field of variable length (`__data_loc`) a `Read` method and a `Length` property. The `common_` fields, which the verifier does
  not let a program read, are left out.
- Where the record's structure has the field, the offset is a CO-RE relocation on the load. The syscall events and events of
  modules have no structure in the kernel's BTF, and read at the format's offsets.
- An event of a class on the pinned kernel may have been declared on its own by an older one, with a structure named after it (the
  `mmap_lock` events on 5.15). A read then asks the loader whether that structure is there (FIELD_EXISTS) and relocates against
  it if so, against the class's if not. A structure renamed any other way is not found, and the program does not load there.

**What it deliberately does not do.**

- No null-dereference diagnostic. A direct load through a bad BTF pointer yields 0, and a failed probe
  read zero-fills, so `IsNull` is a convenience, not a safety rule. This is documented, not hidden.
- No writes through a `KPtr`. Writes go through helpers and kfuncs.
- No type-existence or field-existence queries (`bpf_core_field_exists`) in M10. They come after the tracer
  bullet, as `KPtr` members with the same attribute.

**First step: a tracer bullet** (built). `Vmlinux.TaskStruct` has two hand-written accessors, `Pid` and `Tgid`;
`Vmlinux.CurrentTask()` is `bpf_get_current_task` typed as a `KPtr`; a `[Tracepoint]` program (`TracepointContext`, a
`void *` in BTF as clang writes it) reads both. The fixture `TaskPid` compares what it reads with
`bpf_get_current_pid_tgid`, so it needs no host-side expected id and works inside a PID namespace. The host tests
resolve its relocations against the 5.4 and 6.8 BTF fixtures and against clang's `core-kernels.bpf.o`; the kernel
test needs the program to agree with the kernel on whichever kernel runs it. The tracer bullet had only raw pointers (the
probe-read path). The generator (P3) followed; it is a file-based script, like `eng/gen-helpers.cs`, and generates all the
types, not only the fixtures' (decision 10). How the internal types ship (subsystem assemblies, or demand-driven
generation as the fallback) was decided from a measured package size, per DESIGN.md §6.3.

### What M0 settled

- **Where things are.** Types are in the `Nbpf.Kernel` namespace, one file per concept
  in `src/Nbpf.Kernel`. Attributes: `BpfObject`, `MaxEntries`, `Xdp`, `Tracepoint`,
  `Kprobe`, `Fentry`, `Fexit`; cgroup and TC attributes wait for the fixture that needs
  them. Maps: `ArrayMap<K,V>` and `HashMap<K,V>`, sealed classes whose lookups return
  `MapValue<V>` (`IsNull`, `ref Value`); `ProgramArray` (M8), a program array whose
  `TailCall(ctx, index)` jumps to the program in a slot; `RingBuffer` (M11), whose `Output`, `Reserve`, `Submit` and
  `Discard` send events to the host; and the map types of "Map types beyond tables", below. Fixtures disable CS0649 and CS8618, since a
  map field has no initializer by design.
- **Packet.** `XdpContext` and `Packet` are `ref struct`s. `Packet` has `TryRead<T>(out)`,
  `TryRead<T>(offset, out)`, `Has<T>(offset)` and `RefAt<T>(offset)`; on the host
  `RefAt` throws out of range. `ctx.Data` and `ctx.DataEnd` are `byte*`, for `unsafe` code.
- **Headers** were three hand-written `readonly struct`s (`EthHdr`, `Ipv4Hdr`, `UdpHdr`) until they were replaced by generated
  ones (see "Packet headers, raw pointers and packet bounds"). The shape carried over: private wire-order fields and
  properties that return host-order values, which the compiler inlines from their IL (M2), with `NetworkOrder.ToHost`/`ToNetwork`
  as intrinsics, one byte swap each, so `BitConverter.IsLittleEndian` never reaches it.
- **What runs on the host.** The packet cursor, headers and `Atomic.*` run; map and
  `Bpf.*` stubs throw `NotSupportedException`. That keeps the layouts unit-testable
  without a compiler.
- **Oracles.** Each fixture's C twin lives in `Oracles/<Name>.bpf.c`, with identical
  names (map `drops`, .rodata `BlockedPort`, program `Filter`), built with
  `-mcpu=v3` by `eng/gen-oracles.sh`, checked in, and rebuilt by CI before the tests.
  Fixtures compile with `Optimize` on in every configuration, so the IL the compiler
  reads is Release IL (§12).
- **One known difference.** For an unused result, clang v3 emits `atomic_fetch_add`
  where `Atomic.Add` emits a plain atomic add. Both load on 5.15; the M5/M6
  comparison must tolerate it.

## 5. Pipeline

```
C# source → Roslyn → IL assembly (+ portable PDB)
  → IL reader (System.Reflection.Metadata)
  → CFG + stack-to-SSA IR with pointer-kind types
  → restriction and verifier-shape checks (diagnostics at C# lines)
  → SSA destruction + register allocation + instruction selection
  → ELF + BTF + BTF.ext writer
  → .o  → Nbpf.Core loader
```

## 6. IR design (decided up front)

With no optimizer, the IR serves correctness and diagnostics, not speed.

- **SSA via Braun et al. on-the-fly construction.** Cheap, and it makes
  pointer-kind tracking, null-check refinement and loop-bound analysis clean.
- Typed values: integer widths, and pointer kinds: context, packet, map value,
  maybe-null map value, stack, ringbuf reservation, kernel BTF pointer.
- Null-check refinement: on the non-null edge, a new name carries the refined
  type. Dereferencing an unrefined maybe-null value is a compile error:
  "possible null dereference, add a null check after Lookup".
- Source location on every op, from the PDB.
- Address-taken locals (`ldloca`, passing `&key` to a helper) stay in stack
  slots, not SSA values.
- Phi elimination before allocation, with correct parallel-copy sequencing
  (lost-copy and swap cases).

## 7. Milestones

| # | Milestone | Done when |
|---|---|---|
| **M0** | Assemblies, authoring surface, fixtures: target programs in C# plus clang-built C oracles | Oracles build in CI; surface compiles. **Done** |
| **M1** | IL reader: decode, resolve tokens across assemblies, signatures, PDB sequence points, `dump` command | Decoded bodies, signatures and tokens agree with the runtime's reflection over the fixtures and four larger assemblies. **Done**; see "What M1 settled" |
| **M2** | CFG, stack-to-SSA, locals split, type and pointer-kind tracking | IR dumps are readable; unchecked map-value dereference is a compile error at the C# line. **Done**; see "What M2 settled" |
| **M3** | Restriction checker: forbidden IL (allocation, virtual/indirect calls, floats, exceptions), allowlisted calls, parameter limits, recursion, stack accounting | One negative test per rule, with the right diagnostic and location. **Done**; see "What M3 settled" |
| **M4** | Backend core: instruction selection, SSA destruction, linear-scan allocation with spills, call-site argument sequencing, frame layout and zero-init | Output matches the oracle's behavior on straight-line fixtures. **Done**; see "What M4 settled" |
| **M5** | Object output: ELF writer, BTF writer, BTF.ext (`func_info`, `line_info`), map and global-data relocations, section naming | Round-trips through the phase 1 reader; matches clang's structure. **Done**; see "What M5 settled" |
| **M6** | Load and attach on 6.8 and the new 5.15 CI kernel; differential `PROG_TEST_RUN` against oracles | Counter and a few more programs pass on both. **Done**; see "What M6 settled" |
| **M7** | Helper and kfunc tables generated from kernel BTF and `bpf_helper_defs.h` (min version, allowed program types), return-range checks | Misusing a helper is a compile error naming the kernel version needed. **Mostly done**: helpers, versions, program types on 5.15, 6.8 and 6.18, the diagnostics and `--target-kernel`; not done: a program return-range check (kfuncs: "Kernel functions", below). See "What M7 settled" |
| **M8** | Subprograms and tail calls | A multi-function program verifies on both kernels. **Done on 5.15, 6.8 and 6.18**. See "What M8 settled" |
| **M9** | Bounded loops: natural-loop detection, canonical-shape emission, bound analysis (native loops are available at the 5.15 floor, so no unrolling needed) | A counted loop passes on both kernels; an unbounded loop is a compile error. **Done on 5.15, 6.8 and 6.18**; canonical emission (a constant exit on a loop bounded by a range) turned out to be needed for 5.15. See "What M9 settled" |
| **M10** | CO-RE: relocation records and access strings on the generated kernel types (P3, DESIGN phase 5), bitfields | The same binary passes against 5.15 and 6.8 BTF using the existing resolver. **Done**: one compiled object, built once, reads the same `task_struct` fields correctly on 5.15, 6.1, 6.6, 6.12, 6.18 and 7.0 (each kernel's own BTF, through the loader's resolver), and its relocations resolve to what clang's twin gets; the field kinds the generator emits are listed in §14. Not done: BTF-pointer direct loads (fentry) and context field reads |
| **M11** | Global data and event output: `.data`, `.rodata`, `.bss`, `static readonly` to `.rodata`, ringbuf | A program with config constants and ringbuf events works end to end. **Done on 5.15, 6.8 and 6.18**. See "What M11 settled" |
| **M12** | Verifier diagnostics: process logs through `line_info`, translate common rejections into advice | A deliberately broken program yields an actionable C#-line error. **Done on 5.15, 6.8 and 6.18**. See "What M12 settled" |
| **M13** | MSBuild integration: target runs after `csc`, incremental, emits the object next to the assembly, optional kernel verify (locally through the container/QEMU harness, and in CI) | `dotnet build` produces a loadable object; unchanged builds skip work. **Done**; the verify step runs on 6.8 and 6.18, and the build tests are not in the 5.15 job. See "What M13 settled" |
| **M14** | Hardening: negative suite, golden outputs, an IR interpreter for fuzzing allocator and encoder, kernel-selftest programs as shape tests | Suite runs in existing CI without new infrastructure. **Done:** golden outputs, fuzzing, selftest shapes and the review of the negative suite. See "What M14 settled" |

M0 to M6 is the first usable slice. Pause and review the plan at M6: by then
the real shape of the verifier problems is known.

### What M1 settled

- **The oracle changed.** The plan said "dump matches ILSpy". ILSpy isn't installed
  here and wasn't downloaded for this. The oracle is the CLR's own reflection
  instead, which decodes the same metadata with the runtime's code, and is a
  stronger check on the parts that matter to a compiler (signatures and token
  resolution) than reading a dump by eye. `IlReaderOracleTests` runs it over every
  method of the fixtures, `Nbpf.Kernel`, `Nbpf.Compiler`, `Nbpf.Core` and the test
  assembly (about 22,000 instructions: generics, switches, try regions,
  constrained calls). It compares IL size, max stack, init-locals, handler
  regions, every parameter, return and local type, and the member, type and string
  behind every token. Operand arithmetic that reflection can't check (branch
  targets, constants, `switch`) has hand-written IL tests, and malformed IL has
  negative ones. Comparing the dump with ILSpy's output is still possible later and
  would not change the reader.
- **Where it is.** `src/Nbpf.Compiler/IL`: `LoadedAssembly` and `AssemblySet`
  (assemblies read from files, never loaded into the process), `SignatureProvider`
  (signatures and handles to `TypeSig`, `FieldRef`, `MethodRef`), `InstructionDecoder`,
  the `ClrType`/`ClrField`/`ClrMethod` definitions with decoded custom attributes, and
  `IlDumper`. The opcode table comes from `System.Reflection.Emit.OpCodes`, so no
  hand-typed list. `Cli` holds the commands; `dump` is the only one.
- **Cross-assembly resolution.** A reference scoped to an assembly found next to the
  input (or in a `--ref` directory) is chased to its definition: a `TypeSig` carries
  `NamedSig.Definition`, a `MethodRef` or `FieldRef` its `Definition`. A reference
  into an assembly that isn't found, the framework in practice, stays symbolic with
  `Definition = null`. The compiler never needs framework bodies; it recognizes
  those calls by name. Facade assemblies with type forwards are not followed.
- **What the IL of the fixture looks like** (`dotnet run --project src/Nbpf.Compiler -- dump
  <Nbpf.Compiler.Fixtures.dll>`), which M2 onward must handle:
  `TryRead<T>` is a generic *method* instantiation (a method spec); `drops.Lookup(0)`
  is a `callvirt` on `ArrayMap<uint, ulong>` returning `MapValue<!1>` into a local; the
  header getters are instance calls on `ldloca` locals, so the compiler has to inline
  them; `Atomic.Add(ref n.Value, 1)` widens the constant with `ldc.i4.1; conv.i8`;
  `BlockedPort` is `ldsfld` of a field that the `.cctor` fills with `ldc.i4; stsfld`;
  and a `&&`/`||` chain compiles to several branches into one shared `return`, which
  Roslyn duplicates into separate blocks with their own sequence points.
- **Sequence points** are attached per method (`SourceAt(offset)` gives the visible
  point at or before an offset; hidden ones return null). Every instruction of the
  fixture's `Filter` has a source line, which is what M12's `line_info` needs. Both
  embedded and side-by-side portable PDBs are found; Windows PDBs are not supported.
- **Known limits.** An enum custom-attribute argument whose enum lives in an
  assembly that isn't loaded is read as `int`, which is right for `AttributeTargets`
  and nearly every enum; it would be wrong for a `byte`-based enum from such an
  assembly. `calli` signatures decode but no corpus assembly exercises one.

### What M2 settled

- **Where it is.** `Frontend/` (`IlCfg`, `FunctionBuilder` with `Translate` and
  `Intrinsics`, `TypeLayouts`, `ObjectModel`), `Ir/` (model, printer, verifier) and
  `Analysis/KindAnalysis`, under `src/Nbpf.Compiler`; `Diagnostics.cs` beside them. `nbpf-compiler
  ir <assembly>` compiles every `[BpfObject]` and prints the IR.
- **SSA by Braun et al.** The evaluation stack is variables too, one per stack position, so a
  value left on the stack across a branch (`n = c ? x : y`) needs no special case. Blocks are
  sealed when their last predecessor is translated, so loop headers get their phis late, and
  trivial phis are removed as they are found. Afterward, unreachable blocks go and blocks
  joined only by a `jmp` are merged (inlining leaves chains of them); that changes no value.
- **What lives where.** Locals and arguments are SSA values, except: a struct with a memory
  layout (a header) lives in a stack slot; and a primitive whose address is taken (`ldloca`,
  `ref x`) gets a slot too (§6). The three kernel-surface structs that are really one value
  (`XdpContext`, `Packet`, `MapValue<T>`) are *scalar-replaced*: a local of that type is an SSA
  variable, and `ldloca` of it is only legal as the receiver of one of its own methods, which
  reads that variable. A `Packet` is its own IR shape (a `(data, data_end)` pair, two registers at
  lowering); a map is a compile-time handle, with no value in a register: comparing one, or testing it for null (`?.` too), is NBPF2006. A field of a
  struct cannot hold a context or a `Packet` either (NBPF2006). `BpfSocket` and `BpfTcpSocket` are the exception, being pointers the verifier follows
  through memory: a field of a `ref struct` keeps one, and a member asked of the field loads the pointer from it. The compiler's own null check
  (NBPF1001) follows variables, so for a socket read from a field it is the verifier that refuses an unchecked use.
- **Kernel surface.** Calls into `Nbpf.Kernel` are of two kinds. Intrinsics become IR operations:
  `get_Packet`, `Packet.TryRead/Has/RefAt`, `MapValue.IsNull/Value`, `ArrayMap/HashMap.Lookup/
  Update/Delete`, `Atomic.Add/FetchAdd`, `NetworkOrder.*`, and any `Bpf.X`, which becomes a
  helper call to the table's `bpf_x` (M7). Members with a body, the header
  getters, are *inlined* from their IL, with the call site's line on every instruction. A call to
  a method in the object's own assembly is a `call` to a separately built function (M8 lowers
  it); recursion, and anything else, is a diagnostic.
- **Null refinement.** A branch on `x.IsNull`, `x == null`, `!x.IsNull`, `x != 0`, or their
  negations records what is known about the pointer on each edge. In a block entered along
  one edge, every `MapValue` variable holding that pointer is rewritten to a `refine.nonnull`
  copy. A checked edge into a join, and any into a loop header, gets such a block of its own. Dominated code sees the copy,
  a join reached only through checks is non-null, and one with an unchecked path merges back to "maybe null". `MapValue.Value` on a maybe-null pointer is NBPF1001, at the statement's line; the
  message names the map. *Limit:* only variables holding the pointer at the branch are
  refined, so `var b = a; if (!a.IsNull) use(b)` is rejected. The error says to check the
  value used.
- **Pointer kinds.** `PtrKind` is computed by a fixed-point pass: `Ctx`, `Packet`, `Stack`,
  `Global`, `MapValue`, `MapValueOrNull`, `Null`, `Mixed`. Nothing consumes packet kinds yet;
  M3/M4 will, for the bounds-check rule.
- **Diagnostics.** `file(line,col): error NBPFnnnn: message`, the MSBuild format. Line and
  column are the statement's, from the PDB. NBPF1001 is the null dereference. The builder's
  own "unsupported" errors (an abort of one function) are now a backstop behind M3's checker,
  which finds every violation first and has a code per rule.
- **Layouts** (`TypeLayouts`) follow `StructLayout` packing (a `LayoutKind.Auto` struct is refused, since the runtime picks its layout), and equal `Unsafe.SizeOf` and
  `Marshal.OffsetOf` for the header types and for test structs with natural, `Pack = 1` and
  `Pack = 2` layout, nesting and enums. (Explicit field offsets and inline arrays, which the generated structures need, came later.)
- **How it is checked.** `IrVerifier` (phi arity, edges, dominance of every use) runs on
  every function the builder returns, and a failure is an internal compiler error. An IR
  interpreter in the tests runs the compiled IR of 18 integer functions with loops, switches,
  ternaries, narrowing, widening, signed and unsigned division and address-taken locals
  against the real C# methods on 400 inputs each; breaking `conv.u8` or the refinement edge
  makes it fail. The negative fixtures (`tests/Nbpf.Compiler.NegativeFixtures`) mark the
  expected error lines in a comment, so the tests compare reported against marked lines and a
  false positive fails as surely as a miss. A torture test builds every method of five
  assemblies: nothing may crash, and what is accepted must verify. That found one bug, a
  `void` return behind a `modreq` (`init` setters) read as a value.
- **Known limits, on purpose.** No floating point, strings (literals for helpers came with #40), exceptions, arrays or
  allocation (rejected); no struct copy by value; the lookup key and `Update` value are IR operands, and M4 puts them in stack
  memory. (Raw packet pointers, the `Has` a `RefAt` needs and the packet bounds analysis came later, with the headers.)

### What M3 settled

- **Where it is.** `Analysis/RestrictionChecker` (the rules on code), `Analysis/StackAccounting`
  (NBPF2009, on the IR), `Frontend/KernelSurface` (the table the checker and the builder
  share), and the declaration rules in `Frontend/ObjectModel`.
- **It runs first, over everything a program can reach.** The checker reads the IL of each program
  and of every method it calls, so a program with three problems gets three diagnostics, and a
  problem in a callee is reported at the callee's line. A program with any problem in its
  reachable code is not compiled further (its null-check diagnostics appear once the
  restrictions are fixed); other programs in the object, and the whole object's declarations, are
  unaffected. One report per rule per source line.
- **The rules.** Each has a code, a message that says what to do instead, and a negative
  fixture that marks the line it must be reported on (`Restrictions.cs`, `StackUse.cs`,
  `BadDeclarations.cs`):

  | Code | Rule | Examples |
  |---|---|---|
  | NBPF1001 | possible null dereference (M2) | `Value` on an unchecked lookup, or a ring buffer record submitted before its check |
  | NBPF1002 | unreleased ring buffer record (M11) | a `Reserve` not submitted or discarded on every path |
  | NBPF2001 | allocation | `new object()`, `new int[4]`, boxing |
  | NBPF2002 | floating point | `double`, `float`, `conv.r8` |
  | NBPF2003 | exceptions | `throw`, `try`/`finally`/`using`/`lock`, `checked` arithmetic |
  | NBPF2004 | indirect calls | function pointers and delegates (but a static method given to a helper that calls it back), virtual and interface methods |
  | NBPF2005 | disallowed call | the framework, generic methods, instance methods of classes, a program called or given as a callback |
  | NBPF2006 | unsupported type | strings (but a literal given to a helper), objects, arrays, a `LayoutKind.Auto` struct, a map's attribute on a map of another kind, a map or `MapValue` passed or returned, a map chosen at run time (but the one a map of maps holds), a pointer of `Nbpf.Kernel`'s given to a kfunc as the memory of a structure |
  | NBPF2007 | signature | more than 5 register arguments (a `Packet` is two); an `[Xdp]` program that is not `(XdpContext) -> XdpAction`; a parameter that is not what the probed function has; an fentry program that may not return 0; an attribute given a hook its enum does not have |
  | NBPF2008 | recursion | a function that reaches itself, with the cycle named |
  | NBPF2009 | stack | a call chain needing more than 512 bytes, with where they go |
  | NBPF2010 | static state | a static field outside the object, a map assigned, a readonly global written |
  | NBPF2011 | struct copy | `var copy = header`, a struct passed or returned by value |
  | NBPF2012 | other | `stackalloc`, `typeof`, `is`/`as` on objects |
  | NBPF3001 to 3003 | declarations | a map without `[MaxEntries]`; a static constructor that is not constants; a global of an unfit type, a `[ThreadStatic]` one, or a map's attribute on a field that is not a map |
  | NBPF3005 | declarations | an assembly with BPF objects built without optimizations |
  | NBPF3006 | declarations (a warning) | parameters declared for a kernel function the pinned BTF does not have |
  | NBPF3007 | declarations | two `[BpfObject]` classes with one name (ignoring case), which would be written to one object file |
  | NBPF3008 | declarations | a `[BpfObject]` class that is not static (an instance program would take `this` first, and read its context from R2) |
  | NBPF3009 | declarations | two programs of one name (overloads), a method with two program attributes, or a program, map or global named as a kernel function the object calls: each is found by its name |
  | NBPF3010 | declarations | a static auto-property in a `[BpfObject]` class (a map or global is a field, not the compiler-named one behind a property) |

- **What may be called.** Intrinsics (`KernelSurface.Intrinsics`, plus `Bpf.*`); members of
  `Nbpf.Kernel` that have a body (inlined); static methods of the user's own code, which are
  then checked themselves; and methods of the user's structs (inlined with `this` as a
  pointer). A program method is never called, directly or as a callback: it is an entry point with
  its own section, and shared code goes in an ordinary static method. The framework is never compiled, even when its assemblies are on the search path.
  Two tests keep the table honest: every entry must be a real member of the surface, and
  every stub in the surface must be an entry, so a new stub that the compiler cannot lower
  fails a test instead of confusing a user.
- **Struct fields read in place.** The C# compiler reads `s.Field` of a struct local as
  `ldloc; ldfld`, which looks like a copy and is not. Found by the stack fixture, now handled:
  a struct local or field consumed at once by `ldfld` is the same as its address (nested
  `a.b.c` too). Any other use of a struct value is NBPF2011.
- **Stack accounting.** Each function's frame is its slots, each rounded up to 8, plus the
  scratch a map call stores a key in when the key is not already in memory (8 bytes, reused); a program's
  need is its frame plus the deepest chain of callees below it. Over 512 is NBPF2009, naming the
  functions on the worst chain and the biggest slot. Register spills are not counted, so
  this is a lower bound; M4 adds them (see "What M4 settled"). The `ir` command prints each function's frame.
- **Program signatures.** An `[Xdp]` program takes exactly one `XdpContext` and returns an
  `XdpAction` (or an `int`). The other attributes' context types came later: every attribute of the surface has one now (decision 9
  says what programs on kernel functions and tracepoints take).
- **Known limits.** The virtual-call half of NBPF2004 can only be provoked through function
  pointers in a fixture, since a virtual call to user code needs an object, which NBPF2001
  already forbids; `castclass`/`isinst`/`ldtoken` have no dedicated fixture line (`stackalloc`
  stands for NBPF2012). Division by zero is not flagged: the CLR throws, BPF yields zero.
  Mutable statics of the object are allowed; they become `.data`/`.bss` in M11. Unbounded
  loops are NBPF6001 and oversized ones NBPF6002 (M9).

### What M4 settled

- **Where it is.** `src/Nbpf.Compiler/Backend`: `Selector` (IR to machine instructions on virtual
  registers), `SlotInitialization` and `DeadCode`, `RegisterAllocator` (which also expands calls, entry
  and return), `Emitter` (jump tidying, offsets, encoding), `BackendCompiler`, and `Disassembler`.
  `nbpf-compiler asm <assembly> [--lines]` compiles an object to instructions and prints them in
  `llvm-objdump` style, with the relocations and, with `--lines`, the C# line of each.
- **Value conventions.** A 32-bit value lives in the low half of a register and is operated on by the
  32-bit ALU (which zeroes the upper half) and compared by `JMP32`, so its upper half is never trusted:
  the tests pass 32-bit arguments with garbage above them. Sign extension is `lsh`/`arsh` (v3 has no
  `movsx`). A `Packet` is two registers. Byte swaps are `be16`/`be32`.
- **ISA v3.** Signed division and remainder have no v3 encoding, as in clang, and are NBPF4001 with the fix
  (divide unsigned values, or use v4, which the compiler does not offer yet). A division by a constant power of two is shifts instead, which covers
  a pointer difference, that C# divides by the element size (by 1 for `ctx.DataEnd - ctx.Data`). Atomics use the
  `BPF_ATOMIC` encoding; `Atomic.Add` is a plain `lock ... +=` and `FetchAdd` the fetching form. A helper call's id
  comes from the generated helper table by name; the map operations use 1 to 3. A name that is not in the
  table is NBPF4002, which no C# program can reach now that every stub is a table entry.
- **Registers.** R1 to R4 for values that do not live across a call, R6 to R9 for those that do, R0 and
  R5 never allocated: they are the scratch that spilled values are reloaded into and where a parallel
  move parks a value. Linear scan over one live range per value (from block liveness, so loops extend
  it); a value that does not get a register is spilled for its whole life, to an 8-byte slot below the
  rest of the frame. Call arguments, entry parameters and phi copies are *parallel moves*, sequenced
  with a temporary only for a cycle (`ParallelCopy`, tested on 5,000 random permutations).
  *Assumed, not yet checked on a kernel:* the kernel preserves R6 to R9 across a BPF-to-BPF call
  (clang's code relies on it). Confirmed on 6.8.12 and 5.15.227 by M6 (`Subprograms`).
- **Frame.** From R10 downward: struct slots, each rounded up to 8 bytes (the verifier needs aligned stack
  accesses); then the scratch a map call stores its key in; then spills. A slot that something reads
  before anything wrote all of it is zeroed at entry (`SlotInitialization`; an address that is not a constant
  offset into the slot counts as a read); one filled whole by a
  packet read costs nothing. A struct field at an odd offset is read as smaller aligned pieces, and zeroing or a packet read into
  the stack is split the same way.
- **Packet reads** compile to the shape the verifier proves: `ptr = data + off`, `if ptr + size > data_end
  goto fail`, then the copy in aligned 8/4/2/1-byte chunks. A variable offset is first checked
  `<= 0xFFFF` (unsigned, so a negative one fails), because the verifier rejects packet arithmetic with an
  unbounded register. A read whose result only feeds the next branch jumps straight to the branch's
  targets. A failed `TryRead` zeroes its destination on the way to `fail`, as `value = default` does on
  the host. The 6.8.12 and 5.15.227 verifiers accept the variable-offset sequence as written (M6).
- **Moving a stack pointer back** (`p - n`) is compiled to an addition of the negated value, an immediate or
  `0 - n` in a register: the verifier refuses a subtraction from a stack pointer ("subtraction from stack
  pointer prohibited"). The same goes for a pointer of mixed kinds, which a callee's parameter is.
- **Patterns the selector applies** (selection, not optimization): compare feeding a branch becomes one
  jump; packet check feeding a branch becomes direct jumps; constant conversions and returns become
  immediates; constants and stack addresses fold into immediates and `r10 + offset`; self-moves and jumps
  to the next block go; instructions whose result nothing needs go (`DeadCode`).
- **Stack, exactly.** After lowering, NBPF2009 is checked again with spills included, and with the
  verifier's own rule: each frame counts rounded up to 32 bytes, and at least 32.
- **Output.** `CompiledFunction`: the instructions (`BpfInsn`), relocations (`MapFd`, `GlobalData`, `Call`,
  by target), a C# line for every slot, and the frame size. M5 turns these into an ELF object (see "What M5 settled").
- **How it is checked.** There is no kernel here, so the tests carry an eBPF interpreter written from the
  specification, as strict as the verifier on what a register allocator can get wrong: a register must
  be written before it is read, R1 to R5 are gone after a call, stack accesses must be aligned and read
  bytes that were written, packets may be read only inside their bounds, and the context only through
  its 32-bit fields. On it:
  the C# `Filter` and clang's `Filter` agree on 12 hand-built frames, on every truncation of three frames,
  and on 4,000 random ones (and the oracle itself is checked first, so the interpreter is trusted);
  23 integer functions run against the CLR (loops, switches, calls, phi swaps, five arguments, values
  live across calls that spill); a program with odd-offset fields, 32- and 64-bit fetch-add, and a struct
  assembled field by field runs against a C# model. The disassembler is checked against `llvm-objdump`'s
  text for 231 real encodings. Mutations that make a test fail: a loose bounds check, call-crossing values
  in volatile registers, no parallel-copy sequencing, no alignment handling, a 64-bit 32-bit atomic, no
  zeroing.
- **Not claimed.** The interpreter is not the verifier: the 6.8.12 and 5.15.227 kernels accept this code (M6). The code is
  not as tight as clang's (it copies a header into the stack and reads fields from there, where clang
  reads the packet in place; `w1 = w1`-style moves are rare but not gone).

### What M5 settled

- **Where it is.** `src/Nbpf.Compiler/Object`: `ElfBuilder` (sections, a symbol table with the locals first,
  `SHT_REL` sections), `BtfBuilder` and `BtfExtBuilder` (the BTF and BTF.ext encodings), `BtfTypes` (C# types
  to BTF), and `ObjectWriter`, which lays an object out from a `CompiledModule` and its `BpfObjectModel`.
  `nbpf-compiler obj <assembly> [--out <dir>]` writes `<Type>.bpf.o` for every `[BpfObject]` that compiles.
- **Layout, as clang's.** One `AX` section per program section name (`xdp`), holding every program that
  names it, each with its own `GLOBAL FUNC` symbol; `.text` for the functions they call (`LOCAL FUNC`, named
  `Type_Method`); `.rodata`, `.data` and `.bss` (`NOBITS`) for the object's globals, in declaration order,
  each aligned to its size, with a `GLOBAL OBJECT` symbol at its offset; `.maps` with one 32-byte slot per
  map and a symbol on each; `license`; `.BTF`, `.BTF.ext`; and a `.rel<section>` for each section with
  relocations. A map or a global is an `R_BPF_64_64` on its `LD_IMM64` against the symbol, and a call is an
  `R_BPF_64_32` against the callee's symbol with the instruction's imm left at -1: what the loader's linker
  and libbpf both expect. A readonly field is `.rodata`, a mutable one with a nonzero initial value `.data`,
  anything else `.bss`. Section and function names that clang writes differently from us are ours to
  choose; none matters to a loader.
- **BTF.** Maps use libbpf's idiom: a struct of `type`, `key`, `value`, `max_entries` pointers whose types carry
  the attributes (`type` and `max_entries` as pointer to array, the length being the value), a `VAR`, and a
  `.maps` `DATASEC`. Globals are `VAR`s in a `DATASEC` per section, readonly ones `const`. C# integers map to
  the matching C integers, enums to their underlying integer (an enum's constants are not in the model),
  structs to `STRUCT`s by layout. Every function gets a `FUNC_PROTO` and a `FUNC`; an XDP program's `ctx` is
  a pointer to a real `struct xdp_md`. Offsets and sizes are written final, not left for a linker, so
  there is no `.rel.BTF`.
- **BTF.ext.** `func_info` has one record per function at its offset in its section. `line_info` has a
  record wherever the C# line changes, with the file, the line's text read from the source file (or
  "&lt;source not available&gt;"), and `line << 10 | column`; the first record is at the function's first
  instruction, as the kernel insists. No CO-RE records (M10).
  Since [#42](https://github.com/aarani/nBPF/issues/42), type, member, function and parameter names are made C identifiers
  (C# writes `<Entry>g__Twice|0_0` for a local function), which the kernel requires.
- **A bug the tests found.** `.BTF.ext` names its strings in `.BTF`'s string table, and they were added after
  `.BTF` had been written out, so every offset ran off the end. `.BTF.ext` is now built first.
- **How it is checked.** The object is read back by `Nbpf.Elf`, `Nbpf.Btf` and `BtfExtReader`, and then goes
  through the loader's own pure stages (`BpfMapPlanner`, `BpfLinker`, made visible to the compiler's tests):
  - for the XDP fixture, the planner gives the same map specs as for the clang oracle (name, type, sizes,
    flags, initial bytes, freeze), `BtfMapDefReader` decodes the same map, and the linker patches the same
    `(src, fd)` pairs; the linked programs, ours and clang's, then agree on 12 frames and 400 random ones;
  - for a fixture with all three data sections, the sections, symbols, sizes, alignments, initial bytes,
    datasecs, planner specs and the linker's `(fd, offset)` for each of the seven globals are as expected;
  - several programs in one section link as separate programs; a program with a callee gets `.text`, a
    relocation the linker resolves, and, for five functions of `ControlFlow`, the one linked instruction
    stream gives the CLR's answers on 200 inputs each;
  - the builders have their own tests (alignment, symbol order, `NOBITS`, every BTF kind, empty inputs);
    LLVM's `llvm-readelf` and `llvm-objdump` read the files (checked by hand: the repository's
    tests do not need LLVM). Mutations that make a test fail: the wrong relocation type for calls, globals before
    locals in the symbol table, a different map-definition member order.
- **Not claimed.** No kernel and no libbpf has read these files: `bpftool` and `pahole` are not installed
  here, so the BTF is checked only against this repository's strict reader. The kernel's BTF validator
  and verifier read the programs in M6. The loader passed no BTF to the kernel then; it does since
  [#42](https://github.com/aarani/nBPF/issues/42), and every fixture loads with its BTF.

### What M6 settled

- **Where the tests live.** `tests/Nbpf.Compiler.Tests`, in `KernelXdpTests` and `KernelProgramTests`, with
  `[KernelFact]` and `[KernelTheory]` (skipped, not failed, off Linux, without BPF privileges or without the
  program type). It already compiles the fixtures and sees `Nbpf.Core`'s internals, so no second project was
  needed. `eng/test-linux.sh` takes `TEST_PROJECT` to run them in the container, and `eng/qemu-test.sh` the
  same, so one script serves both kernels.
- **What is compared.** Every fixture object is compiled, loaded by `BpfObject.Load` (so the verifier reads
  it) and run with `BPF_PROG_TEST_RUN`. The XDP counter is compared with clang's object of the same program
  on 11 frames and on every truncation from 14 bytes of three frames (the kernel's floor for test-run input),
  with the same action and the same drop count. The other fixtures have no clang twin, so a C# model is the
  oracle: odd-offset struct reads on 200 random frames, 64- and 32-bit fetch-add with wraparound, a struct
  filled field by field and passed by reference, three `.data`/`.bss`/`.rodata` globals patched and updated
  through 91 runs, and a new `Subprograms` fixture whose values (a map-value pointer among them) are held
  across three BPF-to-BPF calls.
- **Result on 6.8.12** (Apple `container` with the repository's kernel): all 26 kernel tests pass, and the
  whole compiler suite passes in the container (274 tests, none skipped). The two M4 assumptions hold there:
  the verifier accepts the variable-offset packet read, and R6 to R9 survive a BPF-to-BPF call.
- **Result on 5.15.227** (QEMU on a GitHub runner, Live kernels run of 2026-12-20): the kernel built
  first time from the pinned tarball and config; the same 26 kernel tests pass (34 tests with the host-side
  `KernelSurface` ones the filter also matches), none skipped, and so does the loader suite (339 of 339). The
  5.4.302 job in the same run passes its loader suite unchanged (327 passed, 12 skipped, as before). Nothing
  that 6.8 accepts was rejected by 5.15, so no verifier-difference regression test was needed.
- **The harness can fail.** Loosening the packet bounds check by one byte (`size - 1`) makes the real
  verifier reject the XDP object (`invalid access to packet, off=12 size=2`), so the tests are not passing
  vacuously.
- **CI.** The `linux-tests` job of `ci.yml` runs the kernel tests on the runner's own kernel.
  `live-kernels.yml` gains a 5.15.227 job (QEMU, x86_64) that also runs them; 5.4 still runs the loader
  suite only. `eng/build-kernel.sh` has the 5.15.227 pin (bullseye toolchain, like 5.4).
- **Not claimed.** The 5.15.227 tarball's sha256 was read from the cdn.kernel.org mirror without checking the
  PGP signature of `sha256sums.asc`; the build verified the download against it, which is the check that
  ran. The 5.15 run is of the QEMU x86_64 kernel and the 6.8 run of an arm64 one, so the two differ in
  architecture as well as version. CI's clang oracle step has still not run. Programs were loaded without BTF, so the kernel had not
  read our BTF or `.BTF.ext` (it does since [#42](https://github.com/aarani/nBPF/issues/42)). Only `PROG_TEST_RUN` is used: nothing is attached to an interface. At M6 only XDP
  programs existed in the surface, so no other program type was covered (TC, tracepoints and kprobes came later).

### What M7 settled

- **The data, and where each part comes from.** `eng/gen-helpers.cs` (a .NET 10 file-based app,
  `dotnet run eng/gen-helpers.cs`) generates `src/Nbpf.Compiler/Helpers/HelperTable.g.cs`: all 211 helpers
  through Linux 6.18, each with its id, name, C prototype and the **first release whose `bpf.h` lists it**.
  `eng/fetch-uapi.sh` downloads that header at every release from 3.19 to 6.18 (61 files, 9 MB, from
  git.kernel.org into the git-ignored `artifacts/kernel-uapi`; the tags are not verified against any hash). The
  ids and names are read from `enum bpf_func_id`, which has three shapes over those years (a plain enum, a
  `FN(name)` macro, `FN(name, id)`); the generator fails if a name changes id, if a release loses a helper, or if
  an id is missing. Prototypes are the doc comments of the 6.18 header. This replaces "from kernel BTF and
  `bpf_helper_defs.h`": the header is the source of the helper list, and neither the pinned BTF fixtures
  (minimized, no `bpf_func_id` enum) nor libbpf's `bpf_helper_defs.h` (the copy in the Go module cache stops at
  helper 180, and carries no versions) could give the versions.
- **Which program types may call a helper is not in any header.** It is kernel code (`*_func_proto`), so it is
  measured: `eng/gen-helper-probes.sh` loads a program that only calls each helper as each program type, through
  the loader's own `KernelFeatures.HasHelper`, and records the ids that load into `eng/helper-probes/<release>.txt`.
  A load the verifier gave no verdict on (interrupted by signals, out of memory) stops the measurement with an error
  instead of being recorded as either answer.
  The generator folds those into `HelperPrograms.g.cs`. Where the hooks of a type may call different helpers (`cgroup_sockopt`: only
  setsockopt may set options; `cgroup_sock_addr`: only connect may bind), the type's line is one hook (getsockopt, connect4) and every
  other hook has a line of its own (`CgroupSockopt/setsockopt`). A hook a recording has no line for (the one of 6.8.12 is from before the hooks were measured apart) is not measured there, and the compiler
  refuses nothing on it: what another hook may call says nothing of it. Recorded: **5.15.227, 6.8.12, 6.18.64, 7.3.11 and 7.4**, as a process with
  every capability (an unprivileged one is refused more). They differ in ways that matter: XDP may call
  `bpf_get_current_pid_tgid` on 6.18 but not on 6.8, `bpf_ktime_get_coarse_ns` is refused to tracepoint and kprobe
  programs on both, `bpf_redirect_peer` to XDP on both. Tracing programs (fentry, fexit) cannot be probed, since
  loading one needs a real attach target, so only their release is checked.
- **The kernel the object targets** is an input: `CompilerOptions.TargetKernel`, `--target-kernel <x.y>` on `ir`,
  `asm` and `obj`, default **5.15**. `HelperChecker` runs after the IR is built, for every program and
  everything it calls, at the C# line of the call:
  - **NBPF5001**: the helper was added after the target. The message names the release.
  - **NBPF5002**: every measured kernel at or below the target refuses this program type the helper. Also what the verifier of the target refuses and an
    older one took (below).
  - **NBPF5003**: refused on the measured kernel at or below the target and allowed on a newer one: it names that
    release.
  - **NBPF5004** (a warning): the helper is given a structure's size, as a constant, that is larger than the structure was on the
    target kernel. That kernel loads the program and the helper returns an error when it
    runs: `bpf_tunnel_key` is 44 bytes from Linux 5.19 and at most 28 before, and the plain overload passes the whole type. The
    message names the constant for the older size. It is a warning since a program may try the larger size and fall back to the
    older one; a size the compiler does not see is left alone. The sizes are generated (`HelperStructureSizes.g.cs`),
    so a structure that grows in a later header is warned about after the generator has run. MSBuild treats it as it does any
    warning: `NoWarn` silences it, `MSBuildTreatWarningsAsErrors` makes it an error.
  - **NBPF5005** (a warning): the program does what the verifier of a release newer than the target refuses, so it loads on the target and not there.

  Where no measured kernel is at or below the target, **the compiler makes no claim about program types** and
  allows the call: a wrong error blocks a valid program, while the verifier is the last line of defense for a
  missed one. 5.15 is measured now, so that is only a target below 5.15. A measured kernel speaks only for a helper it already had:
  one older than the helper says nothing about which program types may call it, and the rule looks for the first kernel above the
  target that allows the helper, not just the next one up (both faults were found when the 5.15 data arrived).
  `--no-helper-check` (`NbpfCheckHelpers` in MSBuild) hands the decision to the verifier.

  **A target kernel is a floor**: the object is to load on that release and on every one after it. The rules above say what a release does not have yet; a
  verifier also stops taking things. Each of those is a line of a table in `HelperChecker` (`Removals`): the release, the kinds of program that lose it, the
  instructions that do it and what to do instead. For a target of that release or newer it is an error; for an older one it is the warning NBPF5005, at the
  same C# line. The table has two lines, both of the verifier's `may_update_sockmap`, and both an error as NBPF5002:
  - From Linux 7.3, XDP, tc, socket filter and flow dissector programs cannot `Delete` from a `SockMap` or `SockHash`.
  - From Linux 7.4, neither can an iterator on anything but `sockmap`.
  `sockops`, `sk_lookup` and `sk_reuseport` programs still can, as can an iterator on `sockmap` and the host.

  `--no-helper-check` turns these off too. The compiler cannot see that a delete is never reached: one behind a constant the host sets only for
  older kernels is warned about too.

- **`Bpf.*` stubs** are generated too (`src/Nbpf.Kernel/Bpf.g.cs`) for the helpers whose arguments and result
  are integers: 20 of 211, among them `KtimeGetNs`, `GetPrandomU32`, `GetSmpProcessorId`, `GetCurrentPidTgid`,
  `Redirect`, `Jiffies64`, `GetCurrentAncestorCgroupId`, `KtimeGetBootNs` and `KtimeGetCoarseNs`. A call lowers
  generically (arguments in R1 up, result from R0); a 32-bit result is never trusted above its low half.
- **How it is checked.** The table: ids dense, release order monotone, 18 helpers the loader's hand-written
  catalog already dated agree with it, every stub matches its prototype, every integer-only helper has a stub,
  and the checked-in probe files equal the generated table. **Against kernels:** no helper loads on a kernel older
  than the release the headers give it (`HelperProbeTests`, run on 6.8.12 and 6.18.64: no counterexample in about
  3,400 probes each), and the recorded probe file still describes the running kernel. The decisions have unit tests on
  the real data and on synthetic data, and the diagnostics have negative fixtures (`HelperUse` at target 6.8,
  `HelperTooNew` at the default). The backend is tested on the interpreter with modelled helpers, and a
  `HelperCalls` fixture runs in the kernel. Mutations that make a test fail: the wrong id in the call, the
  release comparison flipped, a helper dated after the kernel that has it, a probe table that differs from its file.
- **Not done, and why.**
  - **Helpers with pointers.** 161 of 211 helpers take a map, a buffer or a kernel object. They have their C# forms now ("Helpers that take more than integers", below;
    kfuncs have their own section after it).
  - **License gating.** Some helpers need a GPL-licensed program; the headers do not say which. The verifier
    reports it.
  - **5.4 program-type data.** Nothing older than 5.15 is measured; the loader's 5.4 floor is below the compiler's.

### Helpers that take more than integers

`eng/gen-helpers.cs` accounts for all 211 helpers: a stub, or a member of the surface (the maps' methods, `RingBuffer`, ...). It also
writes the UAPI structures the maps' members take and give (`MapStructs.g.cs`). It fails on a
helper it cannot account for.

- **What fills each register** is on the stub: `[HelperStub("probe_read", "0,s0,1")]` is the first C# argument, the size of what it refers to, then the second.
  A buffer and its size are so one `ref T` or `in T`, sized by its type. The compiler lowers every such stub the same way. Argument roles come from the prototypes,
  with a small table in the generator where the header only says `void *`.
  A buffer that is one of the kernel's structures has a second stub with a `size` of the program's choosing (`"0,1,c2,3"`: `c` is the argument as it is,
  refused when it is a constant beyond what the buffer's type holds).
- **A helper overloaded by program type** (`bpf_sk_assign`, `bpf_get_socket_cookie`) has a prototype in the header for each form, and each has its stub, told
  apart by the context or the socket it takes. What one form says of an argument is that form's alone: the `SkAssignFlags` of `linux/bpf.h` are the `sk_lookup`
  form's (the tc form's `flags` must be zero, and is a `ulong`), and only the `sk_lookup` form takes a null socket (`o` in `"0,o1,2"`): `default`, which
  gives up the selection made before. A socket that only may be null is checked first, as for every helper: up to Linux 7.0 the verifier takes what a
  sockmap lookup gave as a socket only after the check (7.3 takes it unchecked), and 5.15 takes no maybe-null socket at all. That program gets its socket
  from a `SockMap` or `SockHash`:
  `var sk = listeners.Lookup(0); if (!sk.IsNull) { Bpf.SkAssign(ctx, sk, default); Bpf.SkRelease(sk); }`.
- **Kernel pointers** are `KPtr<T>`; stubs that name kernel structures are in `Nbpf.Kernel.Types` (`Vmlinux.*`). The socket helpers give `BpfSocket` and
  `BpfTcpSocket`, the UAPI's structures, checked for null like a map value and then read with plain loads. A `ref struct` of the program's may keep them in fields.
- **Strings** are literals only, kept in `.rodata` (`__str<n>`, which the generated host classes leave out): `TracePrintk`, `Snprintf`, `Strncmp`.
- **Callbacks** are static methods named where a delegate with `[BpfCallback]` is wanted (`Bpf.Loop`, a map's `ForEach` and `SetTimerCallback`, `Vmlinux.FindVma`).
  The C# compiler's delegate cache is taken out of the IL; the method is compiled as a function, and its address is a `BPF_PSEUDO_FUNC` `ld_imm64` that the
  loader points at the appended function. The kernel wants the object's function info for that, so it needs the BTF (#42).
- **Spin locks and timers** are `BpfSpinLock` and `BpfTimer` fields of a map value, written to the BTF under the kernel's names.
- **Sleepable programs** (`[Fentry(..., Sleepable = true)]`, `fentry.s`) may call `CopyFromUser`. The kernel lets an fentry program sleep on a function that
  error injection allows (system calls, on a kernel built with it); from Linux 7.1, system calls need no error injection.

### Map types beyond tables

The maps that are not a table of keys and values, or a sequence, are declared as the others are: a static field of the object. One table (`Frontend/MapSurface.cs`)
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

- **The definition is what the kernel accepts for the type.** A map whose key or value the kernel takes no BTF for has `key_size` and `value_size`; a storage map
  has the BTF types (which the kernel requires), no `max_entries` and `BPF_F_NO_PREALLOC`; an arena has `BPF_F_MMAPABLE`. What a type needs beyond `[MaxEntries]` is an
  attribute: `[StackDepth]`, `[BloomHashes]` (`map_extra`), `[InnerMaxEntries]`, `[InnerMapFlags]` and `[ArenaAddress]` (an arena's `map_extra`, which a
  pinned arena needs to be mapped by another load). An attribute is refused where it would say nothing: a map's on a field that is not a map, or one kind's
  on a map of another kind (a map of maps takes its inner maps'). So is `[ThreadStatic]`: BPF has no thread-local storage, and a global is one for all CPUs.
- **What the compiler refuses and what the kernel does.** A declaration that every kernel would refuse is a compile error where the compiler checks it: a size of
  no entries, an array or per-CPU array whose key is not 4 bytes, a ring buffer (either way round) whose size is not a power of two of at least 4096 bytes, `[StackDepth]` outside 1 to 655360, more than 15
  `[BloomHashes]`, an arena over 4 GB, an `[ArenaAddress]` that is not 4096-byte aligned or puts the arena across a 4 GB boundary, and the value and inner map
  types a map cannot have. So are keys and values larger than the kernel creates the map with (`Analysis/MapLimits`, from each type's `map_alloc_check`): a hash
  map's key and value of 4 MiB less 48 bytes together, a per-CPU value over 32768 bytes, a queue's, stack's or bloom filter's value over 4 MiB (and an array's
  on a target before 6.0), a trie's key over 260 bytes or value over 4 MiB less 296 bytes (less 280 from 6.13), a sockhash key over 512 bytes and a storage map's
  value over 65407 bytes. Where such a limit follows the page size it is x86_64's, the architecture the kernels are tested on. A limit of the machine the object
  is loaded on is not guessed at, and the kernel refuses the map as the object loads: where pages are
  larger than 4096 bytes (some arm64 and others), a ring's size and an arena's address are multiples of that page and an arena's `max_entries` counts it; and
  `[StackDepth]` is at most `kernel.perf_event_max_stack`, 127 unless it was raised.
- **Maps of maps.** The definition has a `values` member that points at the inner map's definition, as libbpf's idiom does. `Lookup` gives an `InnerMap<TMap>`,
  checked for null like a value; its `Map` is a map of the type argument's shape, so it has the operations a map field of that type has. The host puts maps in.
- **Programs of device and CPU maps** are `[XdpDevMap]` and `[XdpCpuMap]` methods (sections `xdp/devmap` and `xdp/cpumap`, or with `Frags = true` their `xdp.frags/…` forms, whose expected attach type the loader
  sets). They are not attached: the host puts them in a map's entry.
- **Arena pointers.** The arena is in BPF address space 1. `[ArenaGlobal]` fields go in the `.addr_space.1` section, and the loader places them in the arena, where
  libbpf does: at its end from Linux 7.0, and at its start before, when the verifier takes no offset of 512 MiB or more into a map's memory. An
  access to one, and `Ref<T>` of an address (an arena pointer as the host or the arena holds it), are `addr_space_cast`s to address space 0, which the verifier
  and the JIT turn into the kernel's view. A program must reference the arena to cast, so the backend loads the map once in such a function.
- **Arena pages** are kfuncs, generated with the rest: `Kfuncs.BpfArenaAllocPages`, `BpfArenaFreePages` and `BpfArenaReservePages` take the arena (an `Arena`, no
  other map) and addresses in it as `ulong`, which `Ref<T>` reaches. Which program types may call them, and whether the program has to be sleepable, is the kernel's to say.
- **Socket maps.** The helpers that redirect to their sockets, fill them and pick from them are members: `SockMap.Redirect` and `SockHash.Redirect` (for `sk_skb`
  and `sk_msg` programs), their `Update` (`sockops`) and `ReusePortSockArray.Select` (`sk_reuseport`). From Linux 7.3 the verifier refuses a `Delete` in XDP,
  tc, socket filter and flow dissector programs, and from 7.4 in iterators on anything but `sockmap`; `sockops`, `sk_lookup` and `sk_reuseport` programs may,
  and the host's `Remove` as before. The compiler warns of such a delete (NBPF5005), and refuses it for a target that new.
- **Release.** A map type newer than the default target (5.15) is refused by the loader on an older kernel with the release it needs; helpers newer than the target
  are compile errors, so user ring buffers and cgroup storage want `--target-kernel`.
### Kernel functions (kfuncs)

`eng/gen-kfuncs.cs` writes a `[KfuncStub]` for each function of the pinned BTF tagged `bpf_kfunc`, the kernel's own and its modules', from its prototype: a struct pointer is a `KPtr<T>`, a
pointer before an `__sz`/`__szk` argument and it are one `ref T`, `__str` is a literal, `__map` a map, `__ign` an address, and the iterator and work structures are
opaque value types (of the structure's size and alignment in the BTF: the kernel finds a lock or a work queue in a map value by its name and exact size), and a `rdwr_buf_size` or `rdonly_buf_size` argument is the size of the type the caller asks for (`HidBpfGetData<T>`). It fails on a function
it cannot generate. Casts, callbacks, `vprintk`, sched_ext's message functions (`ScxBpfError`, `ScxBpfDump`, `ScxBpfExit`) and the two session functions are
written by hand (`KfuncsByHand.cs`), so every kfunc of the pinned kernel has a form. The message functions and `vprintk` take their arguments as an array on the
stack, which a kfunc takes no null pointer for: without arguments they are given an array of one zero, as scx's `scx_bpf_bstr_preamble` gives it (a helper such
as `bpf_snprintf` takes null).

The kfuncs of struct_ops interfaces (sched_ext, the congestion controls, HID-BPF, qdiscs) are called from the members of a `[StructOps]` class; which of them a
kernel has depends on its release and configuration. A qdisc's `enqueue` takes its drop list as `KPtr<Vmlinux.BpfSkBuffPtr>`, which is how the verifier types the
`struct sk_buff **` of the kernel's prototype.

**Structure pointers: a kernel object or the program's memory.** The verifier decides this from the register first (`get_kfunc_ptr_arg_type`): a pointer to a
kernel object is taken as that object, whatever the structure is, and anything else (the stack, a map value) is taken as memory, which it allows only for a
structure of scalars (`__btf_type_is_scalar_struct`: integers, 32-bit enums, arrays of them, and structures and unions of those, three deep). The generator
computes the same from the BTF, for every kfunc. A structure that is not scalars only is a `KPtr<Vmlinux.X>`. One that is has both, as overloads: the `KPtr`, and
`ref TX` (`ref readonly` where the kernel's parameter is `const`) of any unmanaged type laid out as the structure, so a `cpumask` kfunc takes `task.CpusPtr` or a
mask in a map value, and `BpfSkbSetFouEncap` takes a `bpf_fou_encap` on the stack. `TX` is whatever C# is given, so a `KPtr` of another structure (or one a
map value keeps) fits it too, with no more than a warning from C#, and none where the parameter is `in` (`BpfCryptoCtxCreate`): the compiler refuses it
(NBPF2006), since the kfunc would be given the address of the pointer for the address of the structure. A kfunc's flags are not in BTF, so the generator cannot leave out an
overload that they rule out: `BpfCpumaskRelease` has a memory overload, which the verifier refuses, since only a reference it handed out can be released.
(Dynptrs, iterators, `bpf_wq`, `bpf_res_spin_lock` and `bpf_task_work` have their own types, as the verifier has rules of their own for them.)

**Kfuncs of modules.** The kfuncs of the pinned release's modules (conntrack's and NAT's, flow tables', FOU's, XFRM interfaces', BBR's and DCTCP's) are generated
from their pinned split BTF, and each stub says its module, which has to be loaded. Which modules are pinned is computed, not listed:
`eng/fetch-ubuntu-btf.sh` reads the BTF of every module the release ships and keeps each with a kfunc, or with a struct_ops structure of its own (SMC's
`smc_hs_ctrl`, which a `[StructOps]` class can implement). Conntrack is the usual one, `nf_conntrack` being a module on common
distributions: a tc or XDP program looks a flow up and reads its `struct nf_conn` (`Nbpf.Kernel.Types.Net`), rather than keep an LRU map of its own.

```csharp
BpfSockTuple.Ipv4Struct flow = default;   // Nbpf.Kernel.Structs; filled from the packet
BpfCtOpts opts = default;                  // from the Nbpf.Kernel.Types.Bpf package
opts.NetnsId = -1;                        // the current network namespace
opts.L4proto = 17;                        // UDP
var ct = Kfuncs.BpfSkbCtLookup(skb, ref flow, ref opts);   // BpfXdpCtLookup in XDP
if (ct.IsNull)
    return TcAction.Ok;                   // opts.Error says why
var status = ct.Status;
Kfuncs.BpfCtRelease(ct);
```

The generated `bpf_ct_opts` is 16 bytes, which the kfuncs take from Linux 6.11; older kernels take only its first 12: declare a struct of those for them.

A call is a `call` with `BPF_PSEUDO_KFUNC_CALL` relocated against an undefined symbol; the object's BTF declares the function `extern` with the pinned
prototype, in `.ksyms`, which is what libbpf and nBPF's loader resolve by name against the running kernel and its modules. The verifier enforces the rest: trusted arguments,
references released, the program types and the release that have the function.

**Names with a suffix.** libbpf takes an extern's last `___flavour` suffix off before it looks the name up, and nBPF's loader does the same. Two sched_ext kfuncs
have such a suffix in their own names (`scx_bpf_dsq_insert___v2`, `scx_bpf_reenqueue_local___v2`), so the object declares each with one more
(`scx_bpf_dsq_insert___v2___compat`), as scx's `compat.bpf.h` does. That is the form for libbpf's releases up to 1.8, which compare the name that is left. libbpf's
development branch after 1.8 chooses among a name's flavours in the kernel by prototype instead: it would find these two declared with their one suffix, and does
not find them with two. No one name suits both, so the released libbpf is what the object is written for.

**The session kfuncs' prototype.** `bpf_session_is_return` and `bpf_session_cookie` take no argument in Linux 6.12 to 6.19 and the context from 7.0, and libbpf
refuses an extern whose parameters are not the kernel's in number. The object declares the pinned kernel's prototype, the one with the context, unless the target
kernel (`--target-kernel`, `NbpfTargetKernel`) is 6.12 or newer and older than 7.0. The call passes the context either way, and nBPF's loader resolves by name
alone:

| Built for | nBPF's loader | libbpf (bpftool) |
|---|---|---|
| the default target, or 7.0 and newer | 6.12 and newer (uprobe sessions 6.13) | 7.0 and newer |
| a target from 6.12 to 6.19 | 6.12 and newer (uprobe sessions 6.13) | 6.12 to 6.19 |

**Allocated objects** (6.2 and later). The C# types carry what C says with annotations, and the compiler writes it in BTF:

| C# | C | In the object |
|---|---|---|
| `Kfuncs.BpfObjNew<T>()` | `bpf_obj_new(T)` | `T`'s id in the program's own BTF (a `TYPE_ID_LOCAL` relocation) |
| `BpfListHead<T>`, `BpfRbRoot<T>` in a map value | `__contains(T, node)` | `bpf_list_head` / `bpf_rb_root`, and a decl tag on the member naming `T` and its one node field |
| `Kptr<T>`, `PercpuKptr<T>` | `__kptr`, `__percpu_kptr` | a pointer with a `kptr` or `percpu_kptr` type tag |
| `Bpf.KptrXchg`, `KptrTake`, `KptrTakeKernel`, `KptrRead` | `bpf_kptr_xchg`, a load of the field | `KptrTakeKernel` and `KptrXchg` of a `KPtr<T>` are for referenced kernel objects, a task for one |
| `PercpuPtr<T>`, `Bpf.ThisCpuPtr`, `PerCpuPtr` | `bpf_percpu_obj_new`, `bpf_this_cpu_ptr` | only an object a map value keeps can be reached |

Lists and trees link objects by a `BpfListNode` or `BpfRbNode` field, and the kernel takes and gives pointers to that field. The stubs take and give the whole
object: the compiler adds the field's offset going in, and subtracts it from a result it has checked for null (C's `container_of`). The same goes for the
comparison `BpfRbtreeAdd` calls (`RbLess<T>`), which is written over two objects. The spin lock that guards a list or a tree is in the same map value.

**Kernel variables.** A per-CPU variable of the running kernel is a static field of the object, `[Ksym] static PercpuPtr<Vmlinux.Rq> runqueues;`, named as
the variable is (C's `extern ... __ksym`). Its address is an `ld_imm64` against an undefined symbol, and the object's BTF declares the variable `extern` in
`.ksyms`; the loader finds it in the running kernel. `Bpf.ThisCpuPtr` and `PerCpuPtr` reach an integer one, `ThisCpuStruct` and `PerCpuStruct` a
structure. Kernel variables that are not per CPU, and `__kconfig` values, have no C# declaration yet.

### What M8 settled

- **Subprograms were already done.** Calls between functions of one object (a `static` method the program calls)
  became real BPF-to-BPF calls in M4 (a `.text` section, `R_BPF_64_32` relocations, R6 to R9 across calls, up to five
  register arguments), and M6 showed that 6.8.12 and 6.18.64 verify and run them (`Subprograms`) and 5.15.227
  verifies the same shape. M8 added nothing for them beyond the test below.
- **Tail calls.** `ProgramArray` is a map type (`[MaxEntries(n)] static ProgramArray next;`, BPF type 3, key and
  value `u32`, written to BTF like the other maps) with one member, `TailCall(XdpContext ctx, uint index)`. It
  lowers to `bpf_tail_call(ctx, map, index)`: the original context pointer in R1 (the verifier insists on it, and it
  is restored from its callee-saved register), the map as an `LD_IMM64` in R2, the slot in R3. It does not return when
  it succeeds, so the code after it is the fallback for an empty slot, an out-of-range index or the kernel's limit of
  33 chained calls. The host fills the slots after load with the programs' file descriptors
  (`obj.Maps["next"].AsTyped<uint, int>()[1] = program.Handle.Fd`); the loader already supported this.
- **How it is checked.** The interpreter runs the failure path: the call's three arguments (the context pointer, the
  map, the slot) and the fallback that follows it, and a swap of the first two arguments makes it fail. The kernel
  tests (`A_tail_call_hands_over_...`) chain `Entry` to `Second` to `Third` through the array on **6.8.12 and 6.18.64**
  and check each program's counter: an empty array runs the fallback, a filled one reaches the last program's verdict,
  starting in the middle works, and deleting a slot makes the call fail again. These programs also call a
  subprogram, so the same run is the check that a BPF-to-BPF call and a tail call mix in one program, which a kernel
  or architecture may refuse (the local 6.8 and 6.18 kernels are arm64).
- **On 5.15** the chain passes (the Live kernels job, QEMU x86_64). **Not done.** The compiler
  does not check the kernel's limits on mixing the two: a program that uses both has a smaller stack budget (256
  bytes in total on older kernels), and a JIT must support the combination. `ProgramArray.TailCall` takes an `XdpContext`, so
  a tail call is only from XDP to XDP; a tail call passes the context, so the target must be the same program type.
  The compiler does not check that the slots are filled or that the programs in them have the right type; the kernel
  refuses a slot of the wrong type when the host writes it.

### What M9 settled

- **The verifier first.** Before writing any analysis, 14 loop shapes were compiled as they already were and loaded
  on 6.8.12 and 6.18.64: constant, masked, checked-before, counting down, stepping by seven, 64-bit, nested, with a
  call in the body, a data-dependent `while` with a step cap, reading a packet byte per iteration, and one with more
  live values than registers (so the counter is spilled to the stack). **Every bounded one was accepted as
  emitted** on those two kernels, so "canonical-shape emission" looked unnecessary and was dropped. **That was wrong for 5.15**: see
  "What the 5.15 run settled", which brought it back as a constant exit on a loop bounded by a range. The three unbounded ones were
  refused: a counter bounded only by a 32-bit packet value and a constant two million both with E2BIG (the
  verifier's budget of a million processed instructions), and a `while (true)` that ends on packet data with E2BIG on
  6.18 but EFAULT on 6.8. The loader reports an E2BIG on load as "Program too large: N instructions", which is
  wrong for this case (it is the verifier's complexity budget, not the program's size); a note for M12.
- **What the compiler decides** (`LoopChecker`, after the IR is built, for every function). It finds the natural loops
  (a back edge into a block that dominates its source; a jump into the middle of a loop is refused), then proves
  a trip count for each or reports **NBPF6001** at the loop. A loop is bounded when an exit branch that runs on
  every iteration (it dominates every back edge) compares an induction variable, a header phi that moves by the
  same constant on every back edge from a start the analysis can range, with a value whose range is known. Counting
  up or down, strictly or not, signed or unsigned, 32 or 64 bits, bytes and shorts that wrap included, `!=` with a
  constant start and limit, and a `do`/`while` that tests the incremented counter (whose body runs once more, unless
  the first step wraps). A
  limit is known when it is a constant, masked (`n & 31`), a narrow load (a byte or a short), a value an earlier
  branch checked, or an outer loop's counter; a limit that is only as large as its type is no bound.
  In a signed comparison the far end may be negative: after `if (n > 64) return`, `i < n` and `for (i = n; i > 0; i--)`
  run at most 64 times, and a negative `n` not at all. The limit and the start must still both lie inside `int`, and the
  counter must not wrap. A counter that starts from such a value gets a constant exit on the start's range too. Compared
  as unsigned, a negative value is a huge one and bounds nothing.
- **Then the budget** (**NBPF6002**): the verifier walks the iterations one after another, with a budget of one
  million instructions. The cost of a program is its IR instructions weighted by how often each block runs (the
  product of the bounds of the loops around it), with each called function's cost added at its call sites. It counts
  fewer instructions than the verifier does, so a program it refuses is one the verifier would refuse; one it passes
  can still be too big.
- **Escape hatch.** `CompilerOptions.CheckLoopBounds` / `--no-loop-check` turns both checks off, to see what the
  verifier says: a loop the compiler cannot prove bounded can still be one the verifier takes.
- **How it is checked.** On **6.8.12 and 6.18.64**: each of the 11 bounded shapes runs in the kernel on 10 inputs
  against a C# model of the same loop (110 cases), and a packet loop on 6 frame lengths; the three refused shapes are
  compiled with the check off and refused by both kernels, so the errors are not spurious. On the host: negative
  fixtures with the expected lines marked (`LoopBounds` holds accepted and refused loops side by side, among them byte counters that wrap,
  `!=` a variable, a limit from a map value, a loop bounded by a parameter of its callee, and a counter whose test only
  runs on some iterations), and the exact trip count of each loop. Mutations that make a test fail: a bound off by one,
  the wrap check removed, a type-wide limit accepted as a bound, an exit that need not run every iteration.
- **Not done, and refused although the verifier would take them.** A counter that does not move by a constant
  (`i *= 2`), a loop bounded only by a parameter of its function (a callee is analysed alone, whatever its callers
  pass), a bound the analysis cannot range (the result of a call, an arithmetic mix it does not model), several
  conditions where each alone leaves the loop unbounded, and loops with no counter that end on data (a linked-list
  walk): each says so at the loop, and `--no-loop-check` is the way through. The budget estimate has only been compared with the verifier on the cases above.

### What M11 settled

- **What was already there.** `.rodata`, `.data` and `.bss` (static fields of the object, not `const`s, `static readonly` going to
  `.rodata`) were written by the object writer in M5 and checked in the kernel in M6 (`Globals`). What M11 adds is the
  ring buffer, and a way for the host to set the constants.
- **Typed ring buffer and shared types** (after M13). `RingBuffer<TEvent>` is the same map with the event type in the field's type: its members take no type argument (`Output(in e)`, `Reserve()`, `Submit`, `Discard`), the
  intrinsics normalize to the untyped ones with the size from the buffer's type argument, and the result is the same instructions and the same map (a test compiles `Events` and `TypedEvents`, which differ only in the field's type, and
  compares them; changing the size computation fails it). The map's `Value` records the event type in the compiler, and the object says it too, by a decl tag: a ring buffer's BTF definition has only `type` and `max_entries`, and a `value` member would make libbpf create the map with a value size the kernel refuses, so the event struct itself is tagged (`BTF_KIND_DECL_TAG`, text `nbpf:ringbuf:<map name>`, `component_idx` -1) and a host skeleton reads it to type the buffer. libbpf and bpftool read the tag and load the object (checked with bpftool 6.8); for a kernel before 5.16 the loader rewrites it, as libbpf does. Layouts of types in other assemblies were already followed when the
  assembly sits beside the program's (a project reference); a package's assemblies do not, in a library, so `Nbpf.Compiler.targets` now passes every reference that is not the framework's to the compiler (it passed `Nbpf.*` only), and a
  changed shared assembly is an input of the target. **Struct keys of hash maps** were refused (`Lookup(TKey key)` by value hits NBPF2011) while the trie took `in TKey`; the hash, per-CPU hash and LRU maps now take `in TKey` for `Lookup`, `Update` and `Delete`. Nothing in the compiler changed: the backend already treated a key that arrives as an address (a pointer-shaped operand) as the helper's argument, and a scalar `Lookup(0)` becomes a temporary whose address is taken, so scalar keys take the same route (the compiled-versus-clang oracle comparisons all still agree). The array maps keep a by-value key, which is always a `uint`.
- **Ring buffer.** `RingBuffer` is a map type (`[MaxEntries(1 << 16)] static RingBuffer events;`, BPF type 27, no key or
  value, written to BTF the way libbpf does). `events.Output(value)` copies a local into the buffer
  (`bpf_ringbuf_output`); `events.Reserve<T>()` reserves a record in the buffer itself (`bpf_ringbuf_reserve`) and
  returns a `MapValue<T>`, so the existing null check applies unchanged, and `Submit(record)` and `Discard(record)`
  release it. The record is written through `ref var e = ref record.Value`. A new IR operation, `RingbufReserve`,
  carries the reservation, and the backend lowers it to the helper with the size as an immediate.
- **Unreleased records are a compile error** (NBPF1002, `RecordReferences`). The kernel holds a reference to a reserved
  record until it is submitted or discarded and refuses a program that returns with one open ("Unreleased
  reference", at an instruction). This follows each reservation along every path of a function, and reports a return
  reached with it open at the `Reserve` call. A record is not open on the edge where it is known to be null, which says
  nothing of the other edges into the same block: paths that differ are not merged, so `if (x == 3 || record.IsNull)
  return ...;` leaves the record open when `x` is 3. Where two records meet in one variable (`c ? a : b`), each path keeps
  which of them it stands for, so releasing or testing it says nothing of the other. Before 6.4 the verifier forgets that a
  record it has seen tested is not null, and walks the null side of a second test with the record held, so for such a
  target that is NBPF1002 too; from 6.4 the second test goes one way. A record
  submitted before its null check is NBPF1001. It stays inside one function: a record cannot be passed to another.
- **Host side** (new in `Nbpf.Core`). `BpfLoadOptions.Constants` writes values for read-only globals, by name, into
  `.rodata` before the map is frozen and before any program is verified, so the verifier sees constants and
  prunes what they decide; an unknown name, or a value that does not fit the global (1, 2, 4 or 8 bytes), throws.
  `BpfObjectMap.AsRingBuf<T>()` wraps an object's ring buffer map in the loader's existing consumer, which shares
  the map's fd and must not outlive the object.
- **How it is checked.** On **6.8.12 and 6.18.64**, with the host's own consumer reading what the programs wrote: a
  copied and a reserved event come out in order with the compiled-in tag; with constants set, a frame below the
  threshold makes no event (discarded in one program, skipped in the other), the tag is the host's, and `.bss` shows
  that every frame was seen; `.rodata` is frozen after load; a name that is not a read-only global, a writable global,
  and values that do not fit are refused. On the host, the misuse fixture (`RingBufferMisuse`) marks a record that is
  never released, one released on only one path, one submitted before its check, and the correct patterns (both
  release paths, a record per loop iteration, a copy) that must pass. Mutations that make a test fail: a record on the
  null edge counted as open, `Submit` not releasing, returns not checked, and a reservation smaller than the record
  (the verifier refuses the write). The loader's own suite passes on 6.18 except two sysctl tests that need a writable
  `/proc/sys`, which the container does not give; they fail the same way before this change.
- **A full buffer.** `Output` returns whether the event fit, so a program can count what it drops.
- **Not done.** `Reserve` takes no flags. The size
  of a record is a compile-time constant. Constants are integers; a `.data` initial value cannot be set from the host,
  and nothing can change `.rodata` after load. The fixtures that use a ring buffer are XDP programs (ring buffers need 5.8, so the 5.15 floor has them and ran them).

### What M12 settled

- **The log, and what the compiler already wrote.** When a program is refused, the verifier's log names an instruction
  of the *linked* program (`6: (79) r0 = *(u64 *)(r0 +0)` then the reason). The object already carries `.BTF.ext` line
  info (M5), so the compiler maps the instruction itself, whatever the kernel was sent. The loader says how the
  program was put together (`BpfInsnSegment`: the program's own run, then each callee, with where each came from in
  the object), the line info says which source line each instruction of a section is, and the two together give the
  line. A test checks every instruction of six linked fixtures, subprogram callees included, against the line the
  compiler itself recorded.
- **Loader changes** (`Nbpf.Core`). `BpfVerifierException`, `BpfFeatureUnsupportedException` (a helper the kernel does
  not offer a program type) and `BpfProgramTooLargeException` now carry the verifier's log, the program's name and its
  segments when the program came from an object. An E2BIG load used to give no log and say "Program too large: N
  instructions" when it usually means the verifier gave up on a loop; it now retries with a log and says so. EFAULT is
  retried with a log too.
- **`verify` command** (`nbpf-compiler verify <assembly>`, Linux only): compiles each object, loads it into the running
  kernel, and prints a refusal as `file(line,col): error NBPF7nnn: advice (the kernel said: ...)`, exit 1; an accepted
  object prints `verified X: N program(s) accepted by kernel R`. It accepts `--target-kernel` and `--no-loop-check`.
  M13 builds on it for the optional verify step, and `verify` also takes `.bpf.o` files (what the build emits).
- **The advice** (`VerifierAdvice`, from wording read on real logs) has ten codes: NBPF7001 a refusal with no advice of
  its own, 7002 a helper this kernel or program type does not have (named, with its release, and the program types the
  measured kernels let call it), 7003 a loop the verifier could not finish (infinite, over the budget, or a long run
  of jumps), 7004 a GPL-only helper in a non-GPL object (naming the license), 7005 stack, 7006 a possibly-null
  dereference, 7007 something not given back, a ring buffer record or a looked-up socket (reported at the call that took it, from `alloc_insn`, which also says which of the two it is), 7008 a context
  access, 7009 a value used before it was set, 7010 a packet access that is not proved. The kernel's own words are kept
  at the end of each message.
- **What the real logs taught.** The kernels word things differently (`unknown func` on 6.8, `program of this type
  cannot use helper` on 6.18; 6.18 adds a "would lead to reference leak" line before "Unreleased reference"; the
  register state is `R1_w=` or `R1=`), so each rule matches both. A loop on packet data is refused on both with "The
  sequence of 8193 jumps is too complex", a limit I did not know of, and an uninitialized stack read is accepted for a
  privileged loader, so it is not a refusal to explain.
- **How it is checked.** On the host: the parser and each rule on logs captured from 6.8.12 and 6.18.64, both
  wordings of the helper refusal, and the exhaustive instruction-to-line check. On **6.8.12 and 6.18.64**: ten
  hand-assembled refusals (context, uninitialized, stack, null, unknown helper, a helper for another program type,
  an unreleased record, an endless loop, a GPL helper without GPL) are refused by the kernel the test runs on and
  translated to the right code and instruction; compiled C# the kernel refuses is reported at the marked line (a helper
  XDP may not call, a GPL-only helper in a `License = "Proprietary"` object) and the loops are reported inside
  the loop when the compiler's own check is off. Mutations that make a test fail: the line map ignoring the offset
  inside a segment, a callee segment starting one instruction late, the log read from its first instruction line, and
  a rule that never fires.
- **Not done.** The verifier's line is where it stopped, which is not always where the mistake is (it can notice a
  bad pointer where it is used, not where it was made); the message says what it saw. Only these ten kinds have advice;
  a refusal that is a compiler bug (packet bounds, uninitialized registers) says so rather than being fixed here.
  `verify` is Linux-only and loads for real, so it needs BPF privileges.

### What M13 settled

- **The compiler stays its own process** (decision 6, now final). The target runs `dotnet Nbpf.Compiler.dll obj ...` rather
  than loading the compiler into MSBuild: nothing is locked while the compiler is being rebuilt, and its diagnostics come back
  as text in MSBuild's own error format, which `Exec` turns into errors at the C# line, in `dotnet build` output and an IDE's
  error list. One consequence: a failure also gets MSBuild's own "command exited with code 1" line.
- **The targets** (`src/Nbpf.Compiler/build/Nbpf.Compiler.targets`, copied next to the compiler on build) are imported at the end
  of a project that references `Nbpf.Kernel`. `NbpfCompile` runs after the assembly is copied to the output directory and writes
  `<Type>.bpf.o` next to it (`NbpfObjectDirectory` to change that). Properties: `NbpfEnabled`, `NbpfCompilerPath`,
  `NbpfTargetKernel`, `NbpfCheckLoopBounds`, `NbpfVerify`, `NbpfVerifyCommand`.
- **Incremental.** The target's inputs are the assembly, its pdb when there is one, the compiler and a small file of the options;
  its output is a stamp. Because the objects it writes depend on the program (one per `[BpfObject]` class), `obj --list`
  writes their paths to a manifest, and a build first checks that every object named there still exists: a deleted one is a reason
  to build again. The objects, the stamp and the manifest are registered as build outputs on every build, skipped or not, so
  `dotnet clean` removes them and the incremental clean at the end of a build does not take them for leftovers.
- **Optional kernel verify.** `NbpfVerify=true` runs `verify` on the objects the build just wrote (`verify` takes `.bpf.o` files, so
  it checks exactly what is emitted). On Linux that is the compiler's own command and needs BPF privileges. Elsewhere it is an
  error that says to set `NbpfVerifyCommand`, and `eng/verify-linux.sh` is the command that uses the Linux container (honouring
  `CONTAINER_KERNEL`, so the kernel can be 5.15 or 6.8). A refusal fails the build at the C# line.
- **How it is checked.** Eight tests run real `dotnet build` invocations on a temporary project: the object appears next to the
  assembly and is a BPF ELF with the program, its map and line info; an unchanged build skips the compiler and leaves the object
  alone; a changed source, a changed option and a deleted object each build again; a project with no pdb skips when unchanged and
  builds again when its assembly changes; `clean` removes the objects and bookkeeping; an unbounded loop fails the build at
  its line; the target can be turned off and a missing compiler says so; and, in the kernel containers, `NbpfVerify` accepts a good
  program and fails the build at the line of a refusal. By hand on a Mac the same refusal came back through `eng/verify-linux.sh`.
  Mutations that make a test fail: the missing-object check removed, the options not an input, the objects not registered as
  outputs, and the assembly not an input.
- **Always optimized, and refused otherwise.** Debug IL is not compiled: measured on the fixtures, it compiled for 16 of 18
  objects and gave *false* errors for the other two (a null check and a loop bound hidden behind the temporaries that `||`, `&&`
  and `?:` leave in Debug IL), and none of the Debug-built objects was run in a kernel. So the compiler itself reads only optimized
  assemblies (**NBPF3005**: an assembly with a `[BpfObject]` that carries `DebuggableAttribute(DisableOptimizations)` is an
  error from every command, `verify` included). The MSBuild target used to stop a Debug build before the C# compiler ran
  (`NBPFBUILD4`, *Release only*); it now does the better thing, which the loading-by-type work made necessary: a host application builds as
  Debug and builds the program's project the same way, and asking every user to put `<Optimize>true</Optimize>` in the program's project, or
  `SetConfiguration="Configuration=Release"` on every reference, was a rule a library should not impose on its users' applications. `NbpfOptimize`
  sets `Optimize` to true when the build runs (a property in the targets file would lose to the SDK's Debug default, which is chosen from the
  configuration's name first; setting `Configuration` in the project does not help either, measured) for any project that has the targets, except an editor's background build, a project that loads programs
  and `NbpfEnabled=false`. It overrides `-p:Optimize=false` too: there is no usable program to get from it, and the compiler is the check that does not depend on the build.
  Not verified: how a particular IDE behaves.
- **Loading by type** (after M13; the first step of DESIGN's phase 4). A host does not look for `<Type>.bpf.o` by name: `NbpfGetObjects` (in `Nbpf.Compiler.targets`) returns the objects a build wrote, each with its assembly's name, and
  `Nbpf.Core.targets` (in the loader's package, `build` and `buildTransitive`, so it arrives through `Nbpf.Userspace.All`) calls it on every project reference (the SDK's own reference item, with the properties it builds
  each reference with, so the reference is not built a second time with other settings) and embeds the results in the host's assembly as `Nbpf/<AssemblyName>/<Type>.bpf.o`. The object cannot be embedded in the program's own assembly:
  it is made from the finished assembly, so putting it back would mean rewriting the assembly's metadata. `BpfObject.Load(Type)` is the reader. It takes a `Type` because a `[BpfObject]` class is static, and C# refuses a static class as a type
  argument (CS0718). The host gets `Nbpf.Compiler.targets` too (`buildTransitive`, through the program's project), so `Nbpf.Core.targets` sets `_NbpfHostProject`, which keeps `NbpfOptimize` off the host: an application stays a Debug application, and the compiler's own NBPF3005 still refuses a Debug assembly that has a `[BpfObject]`, so a project that is both host and program is stopped there, not let through. `eng/pack-smoke.sh` found the first form of this (the old guard stopping a Debug application over the packages), the build tests had not; a test now gives the host both targets.
- **The skeleton generator** (after M13, DESIGN's phase 4; `src/Nbpf.SourceGen`, see STATUS). The host does not read the program's assembly: the object has the names, types and defaults, and a reference assembly drops the program's private fields. The compiler loads an
  analyzer's dependencies only from the analyzers it is given, so the package ships the two parsers beside the generator in `analyzers/dotnet/cs` (NuGet passes every assembly there), and a project that uses the generator by project reference has to pass `Nbpf.Btf` and `Nbpf.Elf` as
  analyzers too (`OutputItemType="Analyzer"`). A build test found a trap in its own setup: files written by `EmitCompilerGeneratedFiles` inside the project are compiled again by the project's `**/*.cs` glob on the next build. Another, found in VS Code: the skeleton classes were missing in the editor, though `dotnet build` was fine. An editor's background build is a design-time build,
  which turns `NbpfEnabled` off (nothing is compiled for it), and `NbpfGetObjects` then returned nothing, so no object reached the generator as an additional file. Now a design-time build answers with the objects the last real build listed in `nbpf-objects.txt`
  (the ones still on disk); it compiles nothing. Before the first real build there are none. Checked by a build test (`An_editors_background_build_of_a_host_hands_the_generator_the_objects_the_last_build_wrote`, which fails without the change); not run in VS Code itself.
- **Packaging** (the command line is also `Nbpf.Compiler.Tool`, a `dotnet tool` giving `nbpf-compiler`; a tool package has its own package type, so it cannot also carry the build targets and is a second package over the same code) (built; published to nuget.org by a `v*` tag through `ci.yml` and trusted publishing, see STATUS.md): `Nbpf.Compiler` is a package whose `build/tools` holds the compiler (published, framework-dependent) and whose
  `build/` and `buildTransitive/` hold the targets, so a project that references it, directly or through `Nbpf.Kernel.All`, compiles on build with no path to set. The
  targets give the compiler the directories of the program's own Nbpf references (`--ref`), because a library project does not copy package assemblies next to itself
  and the compiler reads the bodies of what a program calls. `eng/pack-smoke.sh` is the check: a new project that references only the two meta packages, from the
  local feed into an empty package cache, builds its three objects, one reading fields from three type packages; the tool package is installed from that feed and compiles the same assembly. Only the project's own assembly is read, not its project references. Visual Studio's MSBuild is not supported (decision 6).

### What the 5.15 run settled

The compiler's floor is 5.15, and until now it had only run on 6.8 and 6.18 (arm64, in Apple's `container`). The first 5.15 run of M8 to
M13 (the Live kernels job, QEMU x86_64) failed 14 tests in three groups, and it took five runs to settle; the last, Live kernels run [50627166143](https://github.com/aarani/nBPF/actions/runs/50627166143), is green:
the loader suite 339 of 339, the compiled-program step 202 of 203 (one is the probe dump, skipped), and 5.4 too.

- **A verifier that cannot decide a branch against a range in a register.** `for (i = 0; i < (n & 31); i++)` compares the counter
  with a register holding the range 0 to 31. 6.8 and 6.18 decide that branch from the ranges; **5.15 decides a branch only when one
  side is a constant**, so it kept exploring "stay in the loop" as the counter climbed (12,203 in its log) until it gave up at 8,192
  jumps. The other loop shapes passed because they compare with constants. The fix is `LoopGuards`: when the analysis proves a bound but
  the limit is not a constant, the loop gets a second exit that compares the counter with the largest the limit can be, which any
  verifier can decide. It cannot change what the program does (the original test is already false there), and it is emitted whatever
  the target. Guarded `Clamped` and `Checked` programs are run in the interpreter for all 256 first bytes against the kernel
  tests' models, and a constant one too small is caught by four tests.
- **What XDP may call on 5.15 is less than on 6.8.** The 5.15 probe is in `eng/helper-probes`: XDP there has 58 helpers against 6.8's
  87, with no `bpf_get_current_cgroup_id` or `bpf_get_current_ancestor_cgroup_id`. `HelperCalls` called the latter and failed. The default
  target now refuses what its kernel refuses (`NBPF5002`/`NBPF5003`), `HelperCalls` uses `bpf_redirect`, which XDP may call on all
  three, and the tests that show the *kernel's* refusal (`RefusedHelper`) use `--no-helper-check`.
- **How 5.15 words a refusal.** A walk that runs out of budget leaves precision-backtracking lines and register-state dumps after its
  last instruction, not a reason; and a log that fills up makes the kernel return **ENOSPC in place of whatever it refused with**, the log
  holding the start of the walk. The translation ignores those lines, takes an E2BIG as "the verifier gave up", and takes an ENOSPC refusal as
  the likeliest case of the same (worded as such). `BpfProgramTooLargeException` now shows the end of the log and an 8 MB buffer is asked for
  on E2BIG.
- **A race in a loader test.** `Native_xdp_on_a_veth_drops_and_counts_until_detached` (the link variant) sent one frame right after the XDP
  link was closed and failed once on 5.15: closing a link is not synchronous, so that frame could still meet the program. It now resends until a
  frame gets through, then checks the count stops growing. That is a hypothesis about the race, not a reproduction; it has passed since.
- **Not covered by the 5.15 job.** `VerifierDiagnosticsTests` ran there, but `BuildIntegrationTests` (including the verify step of the build) did
  not.

### Packet headers, raw pointers and packet bounds

The generated headers, `ctx.Data`/`ctx.DataEnd` and a bounds analysis for packet memory (issue #41).

- **A value type for every structure of the pinned BTF**, in `Nbpf.Kernel.Structs`, written by `eng/gen-vmlinux.cs` next to the accessors (except those a
  helper takes on the stack, which `eng/gen-helpers.cs` writes from the UAPI header: [DESIGN.md §6.3](DESIGN.md)): the kernel's
  size and offsets as an explicit layout, unions as overlapping fields, anonymous members flattened, a member of an unnamed struct type as a nested type, an array
  as an `Array{n}<T>` (an `[InlineArray]`), a pointer as a `KPtr<T>`, a bit-field as a property over the bytes that hold it, and a `__be16`, `__be32` or `__be64`
  (which BTF keeps as typedefs) read and written in host order (in an array, its elements are `Be16`, `Be32` or `Be64` with a `Value`). A structure is in the
  package its accessors are in, except one that another package's structure embeds, which is in the core, so no package needs another. A top-level one carries `[KernelLayout(size)]`, by which the skeleton generator gives a map value of that name and size
  this very type on the host, when the object's members are at its offsets. A few names are the
  generator's to refuse: `eng/vmlinux/names.txt` spells them (`value tc_action TcActionObject`, since `Nbpf.Kernel.TcAction` is what a program returns).
  The `EtherType` and `IpProto` numbers are generated from the kernel's `if_ether.h`, `in.h` and `in6.h` by `eng/gen-helpers.cs`, as constants, so that a header
  field compares with one with no cast (`eth.HProto == EtherType.Ip`).
- **What it cost**, measured on the pinned BTF: the group packages grew from 15.8 to 17.8 MB of assemblies (12 packages; the core is 1.3 MB), and building them one
  after another from 54 s to 75 s. The alternative considered was to view a packet position as a `KPtr<Vmlinux.X>`; it needs no new types but is read-only,
  kernel-only and leaves byte order to the program.
- **What the compiler gained:** explicit layouts, inline arrays (C# writes a helper into the program's assembly to index one; a variable index makes a span and is
  refused), `KPtr` fields, `Unsafe.SizeOf<T>()` (the one framework call a program may make) and a 64-bit byte swap.
- **Raw pointers.** `ctx.Data` and `ctx.DataEnd` are one 32-bit load of the context each (`xdp_md` at 0 and 4, `__sk_buff` at 76 and 80), typed in the IR as
  a packet pointer and the packet's end, and pointer arithmetic, comparison and loads and stores are the ordinary ones. A packet pointer keeps its kind through a
  call when every caller passes one. `ctx.DataMeta` is the same kind of pointer, into the metadata before the packet (`xdp_md` at 8, `__sk_buff` at 140).
- **The bounds analysis** (`Analysis/PacketBounds`) keeps, at each point, what the verifier would know. The verifier gives a checked range to the registers that
  hold a packet pointer when the comparison runs, so a `ctx.Data` or `ctx.Packet` loaded afterwards is unchecked: the analysis keeps, for each load of the context
  and each cursor passed in, how many bytes from the start of the packet have been checked of it (every pointer made from it with constant offsets may use them),
  how many after each other checked pointer (a pointer moved by a value has its own
  identity, and so does a `Has` at a variable offset), and which pointers were taken before a helper that moves the packet (the kernel's
  `bpf_helper_changes_pkt_data`, generated into the helper table from the header comments that say so plus the four the generator lists whose comments do
  not, and the kfunc `bpf_xdp_pull_data`; a tail call is one of them, since the program it jumps to may move the packet). A successful `Has` or `TryRead`, or a comparison of a pointer with `DataEnd`, adds to it, along the edge where it is true; a
  `bool` made of several (`a && b`) adds what all the ways to it checked; callers give callees the least they checked of each pointer and cursor they pass, and
  nothing of what a callee loads itself. Reported: `NBPF1003` (a `RefAt` that
  no `Has` covers), `NBPF1004` (a raw read or write not proved inside the packet), `NBPF1005` (arithmetic on `DataEnd`, or by a value with no bound) and
  `NBPF1006` (a pointer or cursor used after a helper that moved the packet). `--no-packet-check` (`NbpfCheckPacketBounds`) turns them off. The metadata before the
  packet is kept apart: it ends at `Data`, which a raw pointer into it is compared with, and what is checked of the one region says nothing of the other.
- **A load after a check reuses the checked register.** Where the same field was loaded on every path to a later `ctx.Data`, `ctx.DataMeta` or `ctx.Packet`, and a
  check has run since, the later one is given the earlier load's register instead of reading the context again, as clang does with `ctx->data`, so
  `if (ctx.Data + 14 > ctx.DataEnd) return ...; var data = ctx.Data;` loads. Where there is no one earlier load (each branch checked a pointer of its own, or a
  called function reads the context itself), the access is `NBPF1003` or `NBPF1004`.
- **A `RefAt` at a variable offset** must be given the same value its `Has` was (`var at = ...; p.Has<T>(at); p.RefAt<T>(at)`): the backend computes the
  pointer the `Has` compared and uses it again, because the verifier knows the range of that pointer only. A `TryRead` or `Has` at a variable offset is guarded to
  `0xFFFF - size`, not `0xFFFF`: past the verifier's `MAX_PACKET_OFF` a comparison teaches it nothing.
- **Tested** on the host: every generated structure, in the core and in each built package, has the kernel's size at run time (`Unsafe.SizeOf`) and the same size
  and field offsets in the compiler's reading of it (`GeneratedStructTests`), and the headers' fields are read and written against real packet bytes. In the interpreter and on real kernels, XDP and TC
  programs parse Ethernet, VLAN, IPv4, IPv6, TCP, UDP, ICMP and ICMPv6 with the cursor and with raw pointers and agree with clang's build of the same parse on
  every frame and truncation; writes into the packet change what they say; and each program the analysis refuses is refused by the verifier when compiled with
  the check off, while each it accepts loads.
- **Not covered.** The analysis follows pointers it can trace: one read back from memory, or returned by a function, it says nothing about (the verifier still
  checks). A check of the packet's length by subtracting (`data_end - data >= 14`) teaches neither the verifier nor the analysis anything. A structure's array is
  indexed by constants only. The BTF's floats and a few unnamed or zero-length members have no field.

### Program contexts and program types

- **Contexts are generated.** `eng/gen-helpers.cs` reads each context structure of `linux/bpf.h` at every release (`xdp_md`, `__sk_buff`, `bpf_sock`, `bpf_sock_addr`,
  `bpf_sock_ops`, `sk_msg_md`, `sk_reuseport_md`, `bpf_sk_lookup`, `bpf_sockopt`, `bpf_sysctl`, `bpf_cgroup_dev_ctx`, and `bpf_flow_keys` which a context points to) and
  writes `Contexts.g.cs`: a member per field with its offset, size and the release that added it (`[ContextField]`), anonymous unions and structures flattened. The
  sockets a context holds and the lookup helpers give (`bpf_sock` and `bpf_tcp_sock`, `Sockets.g.cs`) come from the same writer, so each has every field, and a test
  checks that every member the pinned kernel's BTF has is there. A field is one load at its offset; an array is a method that takes a constant index (`ctx.Cb(2)`,
  `ctx.SetCb(2, value)`, `ctx.Sk.SrcIp6(3)`), since the verifier reads a context at fixed offsets only.
- **Pointers to bytes.** A pair of pointers is a packet cursor and raw pointers, named from the kernel's fields (`[ContextPacket]`, with the width of the load: 4
  bytes where `xdp_md` and `__sk_buff` hold 32-bit fields the kernel rewrites, 8 where the structure holds pointers): `data` and `data_end` (`ctx.Packet`, `Data`,
  `DataEnd`), `optval` and `optval_end` (`ctx.OptionValue`, `Optval`, `OptvalEnd`), `skb_data` and `skb_data_end` (`ctx.Headers`, `SkbData`, `SkbDataEnd`), and the
  metadata before the packet, `data_meta` up to `data` (`ctx.Metadata`, `DataMeta`; XDP and tc). `Bpf.XdpAdjustMeta` makes room for metadata, and the tc program
  behind the XDP one reads what was written there. The verifier types a pointer into it on its own and bounds it by `data`: a read needs `meta + n <= ctx.Data`.
- **Sockets.** A socket in a context is a `BpfSocket` that may be null and is checked like a map value's address; the flow dissector's keys are a pointer that is not
  null. The verifier knows the socket of `__sk_buff.sk` and `sk_reuseport_md.migrating_sk` as only the part every socket has, and refuses its type, protocol, mark and
  priority; `Bpf.SkFullsock` gives the whole socket.
- **Writes.** A field has a setter when some program type may write it. The headers do not say which in a form to generate from, so the generator lists them from the
  kernel's `*_is_valid_access` functions, and fails when a listed field does not exist or the headers' "no write" comments disagree. Which program and attach types
  may read or write each is still the verifier's to say, as for C (a tc program, for one, may not read the addresses and ports of `__sk_buff`, and reads them from
  `ctx.Sk`). A store to a context is always from a register.
- **BTF.** The object describes each program's context structure in full, from the same headers (`ContextLayouts.g.cs`). The kernel takes a context type only as a
  structure: with a forward declaration it would hold the program's prototype unreliable, and nothing could replace the program (`freplace`). A netfilter
  program's `bpf_nf_ctx` is no part of the UAPI header and is described from the pinned kernel BTF; an infrared decoder's context is a plain `unsigned int`.
- **A program type is an attribute** (`ProgramTypes` in `Nbpf.Kernel`), which names the libbpf section the loader reads, and a row in `Frontend/ProgramTypes.cs`: its
  context, what it may return besides an int (`SkAction`, `BpfRetCode`, `NfVerdict`, all generated from the headers) and the values the verifier takes. Where the
  verifier checks the return value (cgroup programs, sockops, sk_lookup, netfilter, fentry and fexit), a return the compiler cannot see is in the range is NBPF2007.
- **Netfilter** programs take the hook's two pointers as parameters (`KPtr<Vmlinux.NfHookState>`, `KPtr<Vmlinux.SkBuff>`), read from the two slots of `bpf_nf_ctx` as
  kernel pointers, so their fields are read directly.

### Tracing, hook and interface programs

- **Parameters are the kernel's prototype.** As for fentry, the arguments of a raw or BTF tracepoint (`btf_trace_<name>`), an fmod_ret function, a hook
  (`bpf_lsm_<hook>`), an iterator (`bpf_iter_<target>`, past its `meta`) or a struct_ops member are parameters, checked against the pinned BTF (NBPF2007), after an
  optional context for what has no parameter (`ctx.Arg(n)`, an iterator's `Seq` and `SessionId`). Each is the slot of the same number in the `u64` context; a raw
  tracepoint's pointers are probe read, the others' are loads.
- **Parameters a newer kernel changed** follow `--target-kernel`, for the security hooks and `security_*` functions: Linux 7.4 put a `const struct mnt_idmap *`
  before the arguments of `inode_permission`, `inode_create`, `inode_link`, `inode_symlink`, `inode_mkdir` and `inode_mknod`, and 7.2 changed
  `inode_listsecurity`. `eng/gen-lsm-hooks.cs` reads them from `lsm_hook_defs.h` and `security.h` of the pinned release and of each after it
  (`PrototypeChanges.g.cs`), and types them with the pinned BTF. This goes for `[Lsm]`, `[LsmCgroup]`, `[Fentry]`, `[Fexit]`, `[FmodRet]` and `[Kprobe]`. A program
  reads arguments by their places, so on a kernel with others it would read other values than it declares, and the verifier need not mind: the object says in a
  decl tag, `nbpf:kernel:`, what parameters it was compiled for, and the loader refuses it on a kernel whose function has others (libbpf does not look).
  `ctx.Arg(n)` alone is taken as written. A kernel function outside the security API that changed is not known: `[Unchecked]` and `ctx.Arg(n)` are for those.
- **Writable raw tracepoints** are `[RawTracepoint("...", Writable = true)]` (section `raw_tp.w/`). The first argument, which the verifier types as
  `PTR_TO_TP_BUFFER`, may be taken by `ref` (no larger than what it points to in the pinned kernel) and is then read and written in place, at constant offsets; it
  is not given to helpers. The kernel attaches such a program only to a tracepoint declared writable.
- **Values the verifier takes** are checked as for fentry: an iterator 0 or 1, an LSM hook an errno (a bool for the hooks in the kernel's `bool_lsm_hooks` set, which no header
  or BTF says, so `eng/gen-lsm-hooks.cs` reads it from the source of the pinned release), lsm_cgroup 0 or 1, and
  what the modules before an LSM program decided may be passed on.
- **Programs on programs.** `[Freplace("function")]` is a function with the target's own parameters, in registers: the context type (`XdpContext`, `SkBuffContext`,
  another program context) or numbers, at most five, and a number returned. Its BTF prototype is that, which the kernel compares with the target's, a context by the
  name of its structure; it is checked for helpers as an XDP program where it takes an `XdpContext`, and by the verifier alone otherwise. A target written in C# can
  be replaced as a whole program (its methods that are called are static functions, which the kernel does not replace). `[Fentry]` and `[Fexit]` take
  `BpfProgram = true` for a function of a program: the parameters are read as declared (an fexit's return value after all of them; `ctx.ReturnValue` needs a kernel
  function), the program's BTF carries them in a decl tag, `nbpf:target:`, and the loader checks count, sizes and signs against the target's BTF.
- **LSM sleepable and lsm_cgroup** are separate attributes and sections; which cgroup an lsm_cgroup program sees is the kernel's choice per hook.
- **Syscall programs** take `ref` the host's struct: the context is that struct, and the host passes it with `RunSyscall`, which gives back the `int` the program returns. `Bpf.SysBpf` gives the program
  BPF system calls, its attribute a struct the program declares.
- **perf_event** programs read `struct bpf_perf_event_data`, whose registers differ by architecture: a CO-RE "field exists" relocation chooses, as for kprobes.
- **struct_ops** is a static class nested in the object, `[StructOps("<structure>")]`: methods marked `[StructOpsMember]` are the members of the same name
  (underscores and case aside), constants set data members, and the object writes the variable and its relocations as clang does, so libbpf reads them too. A
  member's program is checked against the member's function type. **A data member is an integer, bool, enum or character array**, what a C# constant can say: a member
  that is a struct or union, or any other array or a pointer, cannot be set (NBPF2006) and is left zero. In the pinned kernel the only structures nested in one a
  program can implement are the `list` links of `tcp_congestion_ops`, `hid_bpf_ops` and `smc_hs_ctrl`, which are the kernel's own. A class, not an interface implementation: a structure's members are all optional, and there are
  hundreds of structures to stay generic over.

### What M14 settled

- **Golden outputs.** `tests/Nbpf.Compiler.Tests/Goldens` holds what the `asm` command prints for the fixtures, one file per `[BpfObject]` class, and
  `GoldenTests` compares the compiler's output with it and prints a unified diff. A change that alters the instructions on purpose is recorded with
  `NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests`, and the diff of the goldens is reviewed with the
  change. The listing is the same on every machine: it has no paths or C# line numbers, offsets come from the pinned BTF, and it is the same from a Debug
  and a Release build of the compiler. Its input is the IL Roslyn writes, and versions of Roslyn differ in it (the USDT runtime's inlined code did between
  the compilers of SDK 10.0.1xx and 10.0.4xx), so the projects whose IL is compiled (`Nbpf.Kernel`, the kernel types and the fixtures) build with a
  pinned compiler, `src/PinnedCompiler.props`, whatever the SDK.
- **Fuzzing.** `tests/Nbpf.Compiler.Tests/Fuzz` makes a random IR program from a seed, runs it in the IR interpreter, compiles it (selection, allocation,
  encoding) and runs the instructions in the machine interpreter, which is strict where the verifier is (registers written before read, R1 to R5 lost at a
  call, stack accesses aligned and initialized). The return value, the packet and the map must match, and every instruction must be encoded as the kernel
  requires (no field set that the operation does not use). The programs have both widths of arithmetic, every memory size at any alignment, atomics,
  branches, switches, loops that swap values, more live values than registers, calls, helpers, map lookups and packet checks. What the machine interpreter
  runs are frames of 4 KiB, since the 512-byte limit is checked elsewhere and is not what this is about. CI runs a fixed range of seeds; a failure prints
  the seed, the IR and the instructions, and `NBPF_FUZZ_SEEDS=<seed or first-last>` replays or widens the run. Pointers in registers are aligned to 8 in
  the generated programs; the misaligned case is [#194](https://github.com/aarani/nBPF/issues/194).
- **Selftest shapes.** `tests/Nbpf.Compiler.Fixtures/Selftests` rewrites programs of the kernel's `tools/testing/selftests/bpf/progs` (GPL-2.0, as this
  repository) at one tag, v6.12, a kernel of the matrix; each class names the file and program it follows. **The rule for choosing:** a program is taken
  for a shape the verifier has to prove about what the compiler emits, and one C# can say. A part the compiler refuses by design is left out, and the
  fixture says so: a variable offset into a map value, a loop that ends on data (`loop2.c`, `loop5.c`), a loop whose walk is over the compiler's estimate
  of the verifier's budget (`loop1.c` runs to 250, not 300). `KernelSelftestTests` loads them, so every kernel of the matrix from 5.15 verifies them, and
  runs those it can with `BPF_PROG_TEST_RUN` or by attaching.

  | Shape | Selftest | Fixture |
  |---|---|---|
  | bounded loops | `loop1.c`, `loop4.c` | `SelftestLoop1`, `SelftestLoop4` |
  | packet access after bounds checks, subprogram calls, stack depth across them | `test_pkt_access.c` | `SelftestPktAccess` |
  | map value bounds (helper writes into parts of a value) | `test_get_stack_rawtp.c` | `SelftestGetStack` |
  | stack spills and fills | `verifier_spill_fill.c` | `SelftestSpillFill` |
  | ring buffer reserve, submit and discard | `test_ringbuf.c` | `SelftestRingbuf` |
  | socket lookup and release (reference tracking) | `test_sk_lookup_kern.c` | `SelftestSkLookup` |
  | tail calls, and tail calls in a subprogram | `tailcall3.c`, `tailcall_bpf2bpf2.c` | `SelftestTailCall3`, `SelftestTailCallInSubprogram` |

- **Negative suite.** `DiagnosticCoverageTests` compiles every class of the negative fixtures and fails when a `DiagnosticCodes` constant is raised by
  none, so a new diagnostic comes with its fixture. The exceptions are listed there with the test that raises each: a Debug build (NBPF3005), the two
  backend refusals no C# reaches (NBPF4002, NBPF4003) and the verifier's own (NBPF7xxx, from logs). The edge cases are in `EdgeCases.cs`: each way a C#
  program can reach a rule that the other fixtures did not try. Report sites that no fixture reaches are backstops behind the restriction checker, or
  need a generated type or a function too large to write.

## 8. Design rules to hold throughout

1. **Verifier-friendly by construction.** Null check immediately after a
   lookup, with the checked value kept live. Bounds checks adjacent to the
   access they guard. Full-width 8-byte spills. Constant offsets from checked
   pointers; clamp variable offsets with an unsigned compare first. Struct
   padding zeroed before it reaches a helper. Each rule gets a test.
2. **Diagnostics before codegen.** Every restriction is reported at compile
   time at the C# line, with the fix. The kernel verifier is the last line of
   defense, not the first.
3. **Kernel-version-aware.** The target kernel (or a minimum) is an input,
   gating ISA level, helper availability and CO-RE needs. Reuse the feature
   probe module. Features above 5.15 stay version-gated.
4. **Keep the IR optimization-ready.** No passes now, but nothing may make
   adding them painful.
5. **No clang anywhere except tests.**

## 9. Backend notes

- Registers: R0 return, R1–R5 arguments (caller-saved), R6–R9 callee-saved,
  R10 read-only frame pointer. Values live across a call go in R6–R9 or spill.
- Stack: 512 bytes for the whole call chain. Zero-init anything handed to a
  helper. Report a breakdown when exceeded.
- Limits to enforce with their own diagnostics: stack size, instruction count
  (1M for privileged loads on 5.2+), verifier complexity budget. Prefer
  subprograms over inlining everything.
- Immediates are 32-bit; 64-bit constants and map references use `LD_IMM64`
  (two slots) with relocations.
- ISA level gating (v1–v4): JMP32, sign-extending ops, atomics with fetch.
  The default is **v3**, which the 5.15 floor fully supports (JMP32, atomic
  fetch ops); v4 is opt-in and version-gated.
- Verifier gets stricter or looser by version; expect "accepted on 6.8,
  rejected on 5.15" and treat each as a regression test.

## 10. Testing

- **Oracles:** each fixture also exists in C, compiled by clang. Compare
  disassembly shape, parsed ELF and BTF structure, verifier verdicts, and
  `PROG_TEST_RUN` behavior.
- **Matrix:** 6.8 container and a new 5.15 kernel in CI. The 5.4 job runs the
  loader suite, and of the compiled-program tests only the checksum and the
  tunnel key ones.
- **Negative tests:** one per diagnostic.
- **Golden files:** emitted instructions per fixture.
- **Fuzzing (M14):** random IR programs through an IR interpreter and through
  the compiled output.
- **Selftest import:** selected programs from the kernel's
  `tools/testing/selftests/bpf` as verifier-shape tests.

## 11. Docs and repo hygiene (AGENTS.md)

Done with this plan:

- DESIGN.md: the §13 entry "Writing the BPF program itself in C#" is replaced
  by a parallel track in §11.1 that summarizes this file; the Status and
  Target lines, the goals, and the assembly table (§10) mention it; the 5.15
  floor for compiled programs vs 5.4 for the loader is recorded there and in
  §8.4.
- README.md: the status says the compiler is planned and not built, and the
  requirements state the two kernel floors.

Done with M0 to M3: README.md has the projects in the layout, the status, how to run
their tests and the `dump` and `ir` commands; DESIGN.md's package table, §11.1 and status say
what is built.

Still to do, as work lands:

- Every milestone updates STATUS.md, DESIGN.md and this file in the same change (README.md only when what a newcomer needs changes).

## 12. Risks

| Risk | Why it matters | Mitigation |
|---|---|---|
| Verifier shape problems without clang's tuning | Correct programs get rejected | Rules in §8, selftest-derived shape tests, every rejection becomes a regression test |
| BTF writer fiddliness | Gates M5 onward | Build against the reader's round trip first; compare with clang output on fixtures |
| Allocator and the 512-byte stack | Spills plus call chains can overflow | Frame accounting (slots and scratch in M3, spills in M4), breakdown diagnostics |
| Scope growth | Breadth milestones are open-ended | Fixed milestone list, each with an observable exit criterion |
| IL variance (Debug vs Release, Roslyn versions) | Fragile pattern recognition | **Release is enforced** (NBPF3005, and an MSBuild guard); the compiler version is pinned (`src/PinnedCompiler.props`); golden outputs cover the relied-on IL shapes |
| Kernel-version drift | Helper and verifier behavior changes | Generated tables with version metadata; CI matrix |
| 5.15 kernel not yet in CI | Floor would be untested | Pinned in `eng/build-kernel.sh` and run by `live-kernels.yml` as of M6; built and passing |
| CI's clang differs from the checked-in oracles' | Oracles are built per run, so shapes can drift between machines | Compare structure and behavior, never bytes; tolerate known differences (§4, "What M0 settled") |
| P3 not ready by M10 | CO-RE in C# has no kernel types to work on | P3 moved up to DESIGN phase 5; M11–M14 don't depend on M10 |

## 13. Reference material

- `System.Reflection.Metadata` (dotnet/runtime): IL and metadata reading.
- ILSpy `ICSharpCode.Decompiler`: control-flow and stack-to-SSA ideas. (Not used as
  M1's oracle; see "What M1 settled".)
- ILGPU: restricted-subset frontend, rejection of unsupported constructs.
- cilium/ebpf (`asm`, BTF packages): instruction model and BTF writer reference.
- LLVM `lib/Target/BPF` (`BTFDebug.cpp`, `BPFAbstractMemberAccess.cpp`): BTF
  and CO-RE emission semantics.
- Braun et al., "Simple and Efficient Construction of SSA Form" (2013).
- Kernel `tools/testing/selftests/bpf`: verifier shape corpus.

## 14. Open items

- The 5.15 CI kernel is built and runs the tests (M6). Whether Apple's `container` can run it locally is
  untested, so `container-kernel.yml` does not build it and 5.15 runs only in CI.
- **Loop bodies that branch on data.** Warn when a loop's body branches on a value it carries to the next iteration, since the walk
  grows with the paths and kernels prune differently. Needs a conservative rule so it does not fire on every loop.
- **Surface completeness (decision 10).** The compiler reaches only part of what the kernel defines today.
  In the order I would close the gaps:
  - **Helpers:** every one is generated or covered by a member of the surface; see "Helpers that take more than integers". **A helper that changes the packet** (`SkbPullData`, `SkbChangeHead`, `SkbChangeTail`,
    `SkbAdjustRoom`, `XdpAdjustHead`, `XdpAdjustTail`, the checksum, VLAN, `sk_msg` and header option ones, a tail call...) moves or invalidates what a `Packet` cursor points at: take `ctx.Packet` again
    after the call, as the kernel's verifier requires. The compiler reports a cursor or raw pointer used after one (`NBPF1006`; see "Packet headers, raw pointers and
    packet bounds").
  - **Program types:** **kprobes** (`[Kprobe("fn")]` and `[Kretprobe("fn")]`, `KprobeContext`: the context is a `struct pt_regs *`. `ctx.Arg0` to `Arg5`, `ctx.ReturnValue`,
    `ctx.InstructionPointer` and `ctx.StackPointer` read the register the architecture uses, x86_64's `di`, `si`, `dx`, `cx`, `r8`, `r9` or arm64's `x0` to `x5`: one object, because
    `Vmlinux.HasX86Registers()` is a CO-RE "field exists" relocation (`pt_regs.di`) that the loader sets to 1 or 0, so the verifier explores only the branch of the architecture it
    runs on, and arm64's registers are read through the `pt_regs___arm64` flavor of the type, which CO-RE matches to the kernel's `pt_regs` and reaches through its anonymous struct.
    `ctx.Regs()` is the same pointer as a `KPtr<PtRegs>`, for any other field of it, with x86_64's generated from the pinned BTF.) The two layouts are the UAPI ones; the resolver is
    tested against a kernel BTF of each shape built in the test (`KprobeRegistersTests`), and both halves in real kernels (x86_64 in CI, arm64
    in the container kernels `eng/build-kernel.sh` builds). Tested on a real kernel only where kprobes run. **fentry and fexit** (`[Fentry]`, `[Fexit]`, `FentryContext`, `FexitContext`),
    typed arguments of kprobes, fentry and fexit from the function's prototype, and the **tracepoint context types** are described with decision 9 above; they are tested in real kernels
    (`KernelTracingTests`). **Uprobes, multi probes and USDT** are described there too. XDP, tracepoints and **TC** (`[Tc]`, `SkBuffContext`, `TcAction`: the context is a `struct __sk_buff *` whose `data` and `data_end`
    are at offsets 76 and 80, so `ctx.Packet` is the cursor an XDP program has; the object describes `__sk_buff` in its BTF; tested in the kernel through
    `BPF_PROG_TEST_RUN`) have an attribute and context. **netkit** (`[Netkit]`, `[Netkit(Peer = true)]`, sections `netkit/primary` and `netkit/peer`, 6.7) is the same program type and context as TC and returns a `NetkitAction`, generated from `enum netkit_action` of `linux/if_link.h`: its own enum, since a netkit device drops what it does not know, which most `TC_ACT_*` values are. So do the programs on cgroups, sockets, tunnels and netfilter (see "Program contexts and program types" above). Reading a
    context field newer than the target kernel is refused by the verifier, not yet by the compiler.
  - **Constants, flags and enums:** the flags, modes and levels of the helpers are typed enums (19 enums, 58 members), generated by `eng/gen-helpers.cs` from the
    enums of `bpf.h`: the header puts each under a comment that names its helpers (`BPF_FUNC_skb_store_bytes flags.`), which ties it to the `flags`, `mode` or `level`
    parameter of those helpers (`Bpf.Redirect(ifindex, RedirectFlags.Ingress)`, `Bpf.SkbAdjustRoom(ctx, 0, AdjRoomMode.Net, SkbAdjustRoomFlags.FixedGso)`), whichever
    release named them. Members are PascalCase without their shared prefix and say the release that added them; each carries `[KernelConstant("BPF_F_INGRESS")]`, and a test
    checks every value against the pinned kernel's BTF; the release of a constant is the first header that defines its name, as a macro or as an enum member (`BPF_ANY` was a macro
    before it was an enum). The C# map methods take them: `Update(key, in value, MapUpdateFlags.NoExist)` (`BPF_ANY`, `BPF_NOEXIST`, `BPF_EXIST`, `BPF_F_LOCK`, from the comment on
    `BPF_MAP_UPDATE_ELEM`) and `RingBuffer.Output`, `Submit` and `Discard` with `RingbufFlags` (`NoWakeup`, `ForceWakeup`); tested in the kernel (a create-only update leaves an
    existing key alone, a flag the kernel does not define makes `bpf_ringbuf_output` refuse the event). The loader's own `Nbpf.Core.Native.MapUpdateFlags` is separate and
    written by hand. `XdpAction` is generated too, from `enum xdp_action` (`KernelConstants.g.cs`), and so are the **map creation flags**, `MapCreateFlags` (the enum under `flags for BPF_MAP_CREATE
    command`): a map says what it is created with by `[MapFlags(MapCreateFlags.NoPrealloc)]`, which the compiler writes as the `map_flags` of the object's map definition (a trie always
    has `NoPrealloc`, which the kernel requires), `BpfObjectMap.Flags` says what the host's map has, and a combination the kernel does not allow for the map's type refuses the object
    when it is loaded (tested). `TcAction` is generated too, from the `TC_ACT_*` macros of `linux/pkt_cls.h` (`eng/fetch-uapi.sh` fetches that header at every release as it does `bpf.h`; its values are macros, so
    the BTF test cannot check them, and the generator's reading of the header is what they come from). Parameters whose values no comment ties to the helper are listed in the generator (`SockOpsCbFlags`, `LwtEncapMode`, `LoadHdrOptFlags`, `Seg6LocalAction` of `linux/seg6_local.h`, `RcProtocol` of `linux/lirc.h`, `FibLookupFlags`); what `Bpf.FibLookup` answers is `FibLookupResult`. The **levels and options of the socket option helpers** are constants rather than enums (`SockOptLevel`, `SocketOption`, `TcpSocketOption`, `IpSocketOption`, `Ipv6SocketOption`), like `IpProto`: the helpers take any number, and `SockoptContext.Level` and `Optname` compare with them without a cast. An enum a helper has no stub for is generated only once there is one.
    **Pinned maps:** `[PinByName]` on a map field is libbpf's `__uint(pinning, LIBBPF_PIN_BY_NAME)`: the compiler writes the `pinning` member into the map's BTF definition,
    as clang does, and nothing into the program's code. Where the pin goes is the host's choice (`BpfLoadOptions.PinRootPath`), not the program's (DESIGN.md §9). On a field that
    is not a map it is a compile error rather than ignored.
  - **Map types:** every kernel map type, with a typed wrapper where its key and value shapes allow one. Done: `ArrayMap`, `HashMap`, `ProgramArray`, `RingBuffer`, and the maps that share
    the key operations (`Lookup`, `Update`, `Delete`; one table in `KernelSurface.KeyedMaps` gives each its kernel type): `PerCpuArrayMap`, `PerCpuHashMap`, `LruHashMap` and
    `LruPerCpuHashMap`. Their `Update` and `Delete` (and the socket maps' `Delete`) say with a `bool` whether the helper returned 0; a program that ignores it
    gets no instruction for it. A per-CPU map's `Lookup` is the running CPU's copy; the host reads all of them with `BpfObjectMap.AsPerCpu<TKey, TValue>()` (a `BpfPerCpuMap`: each key's
    value is an array, one copy per possible CPU), and `AsTyped` refuses a per-CPU map, because the kernel would write a copy for every CPU into a one-value buffer.
    Tested in a real kernel (a per-CPU counter adds up over the CPUs, the host sets every copy, an LRU hash makes room where a plain hash refuses a new key). The **LPM trie** (`LpmTrieMap<TKey, TValue>`,
    longest-prefix match: the key is the kernel's `bpf_lpm_trie_key`, a `uint` prefix length and the data at byte 4, like `Ipv4LpmKey` and `Ipv6LpmKey`; the object asks for the
    creation flag `BPF_F_NO_PREALLOC` the kernel requires, and a key whose first field is not 32 bits or whose data is not at byte 4 is a compile error). A struct key, of any size, is passed
    to the helper by its address, so the trie's `Lookup`, `Update` and `Delete` take it by `in`. Tested in a real kernel with IPv4 (the /24, then /16, then /8 wins, and no prefix gives
    a miss; the program adds and removes prefixes), and IPv6 with `Ipv6LpmKey` (lengths 0 to 128, among them ones that end inside a byte in each half; the host reads, writes, lists and deletes the same entries). **Queue and stack** (`QueueMap<T>`, `StackMap<T>`: values in an order, no keys; `Push(in value, flags)`, `Pop(out value)` and
    `Peek(out value)` are the helpers `bpf_map_push_elem`, `bpf_map_pop_elem` and `bpf_map_peek_elem` and each says with a `bool` whether it worked, and the compiler zeroes the `out` value on a `false`: an empty queue or stack has the kernel do so, but from
    6.6 a call that cannot have the lock (`-EBUSY`) writes nothing; the object's map definition has a value and no
    key; `MapUpdateFlags.Exist` makes a push to a full map drop the oldest). The host gets a `BpfSequenceMap<T>` from `AsSequence<T>()` (`Push`, `TryPeek`, `TryPop` with the new
    `BPF_MAP_LOOKUP_AND_DELETE_ELEM`), and `AsTyped` refuses these maps. Tested in a real kernel (oldest first or newest first, a full queue, the program and the host taking from the same
    one). The other map types are in "Map types beyond tables".
  - **Kernel-internal types and kfuncs:** the generator exists (`eng/gen-vmlinux.cs`, input `eng/vmlinux/*.btf.gz`, roots in
    `eng/vmlinux/roots.txt`, output `src/Nbpf.Kernel.Types/Vmlinux.g.cs`, its own assembly) and generates `task_struct` and the structures it
    embeds today: integers, enums (the integer type, with the enum named in the attribute so the object's BTF describes the member as an enum),
    pointers to structures, and to anything else as a `KPtr<Vmlinux.Void>` (void, integers, pointers to pointers, functions), embedded structures
    (the member's address), arrays read one element at a time (`task.Comm(0)`; of integers, enums, pointers, or structures, whose element is
    its address), bit-fields (`task.InExecve`, read as libbpf does: a relocated unit, size and two shifts), and enums of every size (a 64-bit one
    is described in the object by a 32-bit enum of the same name, a compatible kind that every kernel accepts). Anonymous members with no name are
    flattened into the parent. Each structure's accessors are a static class of its own (`TaskStructAccessors`), which keeps the compiler's time
    and memory near linear (DESIGN.md §6.3). Everything in the pinned BTF is generated, the modules' structures with the kernel's: the core (`Nbpf.Kernel.Types`) has every structure's marker type
    and the curated accessors; the other accessors are packages named for what is in them (`eng/vmlinux/groups.txt`), generated at build time
    (`eng/build-kernel-types.sh`). The generator never numbers or invents a name: a collision it cannot resolve by rule stops it, and `eng/vmlinux/names.txt` holds the
    hand-chosen spellings.
    **Not generated yet:** floats, arrays of arrays, bit-fields of enum type, zero-length arrays, and named members of an unnamed struct type
    (`struct { ... } nanosleep;`: nothing sound can name them). The pinned BTF is **Ubuntu 26.04's 7.0.0-48-generic for x86_64** (`eng/fetch-ubuntu-btf.sh` takes it from Ubuntu's kernel package, verified by apt
    and a pinned hash; BTFHub stops at Ubuntu 20.04, which is older than this, because later releases ship their BTF), so the offsets in the attributes are x86 7.0's and only defaults, and a field that exists only
    on x86 (`fpu`) has a relocation that is poisoned on an arm64 kernel, harmless unless the program reaches it; a field that exists only on arm64 is not
    generated at all. The shipping form is decided: everything, split into named packages (DESIGN.md §6.3). kfuncs come from the kernel BTF's `bpf_kfunc` tags ("Kernel functions", below).
  - **Docs:** the packages ship their XML documentation (`src/Directory.Build.props` turns on `GenerateDocumentationFile`; until then none did, so an editor showed no comments at all), and the generated accessors' docs are built from names and offsets only, because BTF carries no comments. Descriptions
    from the kernel's source (kernel-doc) are not extracted; they would need a struct-to-header mapping BTF does not have.
  - **License (decided):** the repository is GPL-2.0-only, the kernel's own license, so kernel-derived files (the generated types, the pinned
    BTF) and the rest are the same license. `REUSE.toml` states it for every file; the generated files carry an SPDX line too. The kernel
    types are still their own assembly (`Nbpf.Kernel.Types`) so that kernel internals enter a build only where a program reads them. Until the
    tag `gpl-3.0-final` the repository was GPL-3.0.
  - **Tests:** every generated item has documentation, and an object contains only the BTF its program touched.
- How P3's generated types serve both sides: settled, see "Kernel pointers (decision 9)", and the tracer bullet (`task.Pid`) showed that
  accessor-call lowering reads well (M10 is done).
- **Interop (done, in CI's `interop` job).** One direction: `eng/interop-bpftool.sh` compiles every fixture to an object and has bpftool, which is libbpf, parse its BTF and
  `loadall` it, which is libbpf reading the ELF, creating the maps, applying the relocations (CO-RE against the runner's BTF included) and the verifier loading each program.
  `eng/interop-expected-failures.txt` lists the objects that are meant to be refused (three: one for its map flags, and one per architecture that names the other architecture's system call, so two are refused on any one runner). On the first full run libbpf loaded 32 of 33. The other direction: `eng/interop-libbpf-objects.sh`
  builds `tests/Interop/*.bpf.c`, programs written with libbpf's headers and a `vmlinux.h` made from the running kernel's BTF (a firewall with `.rodata`, `.bss`, a per-CPU array and a
  ring buffer; a tracepoint and a `BPF_KPROBE` with a `BPF_CORE_READ`; five map types), and `InteropTests` has nBPF's loader load, attach and run them and check the values. A test that finds
  no objects fails in the script's run. Not covered: other libbpf features (BTF-defined map-in-map, `bpf_iter`, `SEC("struct_ops")`, skeletons, `.kconfig` and `.ksyms` externs), and
  anything on a kernel other than the runner's (7.0): the kernel matrix does not run this job.

### Everything that remains

One list, from the notes above and from the milestone sections. What a gap is and why is in the text that names it; this is only the inventory, so that nothing is lost between them.

**Language.** On purpose: no floats, strings (but a literal given to a helper), exceptions, arrays, allocation or recursion; a struct is not copied by value (`NBPF2011`); a map is a static field, named at the call, and is not passed to a method or chosen at run time (a map of maps gives the map it holds, `InnerMap<T>.Map`).
Loops refused although the verifier would take
them: `i *= 2`, a bound that is only a parameter, a bound that cannot be ranged, loops that end on data. A warning for a loop body that branches on a value carried into the next iteration.
Tail calls: no check of the stack budget or of the JIT when they mix with subprogram calls, none that the slots are filled or hold the right program type, and `TailCall` takes an `XdpContext`.

**Program types.** `ctx.Arg(n)` of a kprobe with a runtime index is not provided, only `Arg0` to `Arg5`.
A `[StructOps]` class implements a structure the pinned kernel or one of its pinned modules has; another module's structure is not known to the compiler (the loader implements it from a clang object).

**Context fields.** Reading a field newer than the target kernel is not a compile error (the verifier refuses it).

**Helpers.** Those that need an extern or a kfunc that does not exist yet have no stub. After a helper that changes the packet, a stale
`Packet` cursor or packet pointer is a compile error (`NBPF1006`). Packet memory given to a helper (a `ref T` or `in T` argument, a map's key or value) has to be checked as a read does (`NBPF1004`). Helper availability is measured only on 5.15, 6.8 and 6.18 (the loader's 5.4 floor is not), and
helpers that need a GPL license are not checked at compile time.

**Maps.** Every map type has a declaration; a struct_ops map is written from a `[StructOps]` class. `Ipv6LpmKey` has no test.

**Constants and enums.** Everything a helper or a program type takes by name today is generated.

**Kernel types and docs.** Not generated: floats, arrays of arrays, bit-fields of enum type, zero-length arrays, named members of an unnamed struct type. The pinned BTF is x86_64's, so arm64-only fields
are missing. The generated types' docs are names and offsets (descriptions from the kernel source are on hold until their coverage is measured, which needs a source download). The generated helper, map and program type docs link to docs.ebpf.io, and `eng/check-doc-links.sh` (the weekly `doc-links.yml` workflow) checks that the pages exist.

**Quality and infrastructure.** Interop beyond the first programs (the libbpf features listed under Interop in §14, and the older kernels of the matrix). M13's verify step has not run on 5.15, and whether Apple's `container` can run the 5.15 kernel locally is
untested. M12's advice covers ten kinds of refusal, and the verifier's line is not always where the mistake is. The weekly workflow that refreshes the pinned kernel BTF and the helper tables is not built.

**Host side.** Typed, generated access to maps and programs from host code has a first slice, the skeleton generator (`Nbpf.SourceGen`: programs, maps and integer globals; STATUS.md says what it covers). The rest of the design-time surface (DESIGN.md §6.2 to §6.4) is not built.

