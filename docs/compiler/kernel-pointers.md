# Kernel pointers and CO-RE

**The problem.** A BPF program has to follow kernel pointers, while [Generating the kernel's types](../design-time/kernel-type-generation.md) made `KPtr<T>`
deliberately not dereferenceable and noted that a `ref struct` cannot be pointed to. One generated
type has to serve host code (a struct copied out of `PROG_TEST_RUN` input or a ring buffer event) and
BPF code (a field read through a live kernel address). Unsafe pointers (`Vmlinux.Sock*`) were rejected:
they allow arithmetic and casts, they need `unsafe` everywhere, and nothing then marks a read as a
kernel read.

**The decision.** Three pieces, none needing a new language feature:

1. **`KPtr<T>` is a `readonly struct` over a `ulong`**, in `Nbpf.Kernel`. It has `IsNull` and equality.
   It has no arithmetic, no casts and no write access. The compiler lowers it to a scalar tagged as a
   kernel pointer of a known BTF type.
2. **Fields are read through generated accessors on `KPtr<T>`**, C# 14 extension members, so the metadata cost is one
   accessor per field the program touches (every field has one, and the compiler emits only the ones a program uses):
   `sk.SkCommon.SkcDport`, `task.Pid`. A scalar field's accessor returns the value. A pointer field's returns a
   `KPtr<U>`.

   An embedded struct's returns a `KPtr<U>` at the member's address, which is how `&sk->__sk_common` works in C, so
   chains compose (`sk.SkCommon.SkcDport`). Each accessor carries `[KernelField("sock", "__sk_common.skc_dport")]`,
   naming the struct and the member path by the kernel's own names. The C# names are PascalCase (decision 11); the
   attribute keeps the kernel's spelling because that is what BTF and the relocation use.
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

**What the compiler reads of the kernel's BTF.** For a field read it needs nothing but the attribute: the struct name,
the member name and the default offset, and the accessor's C# type gives the member's size and sign, which is all the
local type needs; the loader resolves the relocation against the running kernel's BTF at load time.

Programs on kernel functions need more, and the compiler carries the BTF the repository pins (`eng/vmlinux`) as a
resource for them: the prototype of the probed function, which a program's parameters are checked against, and the shape
of structures, which says where a plain load is allowed (below).

It is never the running kernel's, so a build gives the same result on every machine ([the verifier analyzer, pinned BTF
and generator rules](../design-time/verifier-analyzer-and-pinned-btf.md)).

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
- **USDT arguments are read by C# in `Nbpf.Kernel`** (`UsdtRuntime`, the counterpart of libbpf's `usdt.bpf.h`), inlined
  into the program, with libbpf's map name and the layout of libbpf 1.7 (a 304-byte `struct __bpf_usdt_spec`, which has
  the index register and scale of an indexed argument) so one loader serves C and C# objects. The object gets the map
  only if it has a `[Usdt]` program.

  The spec id is the attach cookie, which the compiled programs' floor of 5.15 has, so there is no address map. An
  argument index is a constant: the offset into the map value is then fixed, and the verifier needs no bound proved.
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
`void *` in BTF as clang writes it) reads both.

The fixture `TaskPid` compares what it reads with `bpf_get_current_pid_tgid`, so it needs no host-side expected id and
works inside a PID namespace. The host tests resolve its relocations against the 5.4 and 6.8 BTF fixtures and against
clang's `core-kernels.bpf.o`; the kernel test needs the program to agree with the kernel on whichever kernel runs it.
The tracer bullet had only raw pointers (the probe-read path).

The generator (P3) followed; it is a file-based script, like `eng/gen-helpers.cs`, and generates all the types, not only
the fixtures' (decision 10). How the internal types ship (subsystem assemblies, or demand-driven generation as the
fallback) was decided from a measured package size, per [Generating the kernel's
types](../design-time/kernel-type-generation.md).
