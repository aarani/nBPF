# Tracing, probe, hook and interface programs

How their parameters are typed and checked. How they attach: [attaching](../attach/how-attaching-works.md).

## Functions: fentry, fexit, kprobe

`[Fentry]` and `[Fexit]` (Linux 5.5) and `[Kprobe]` and `[Kretprobe]` programs take the probed function's arguments as parameters:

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
- `ctx.Arg(n)` reads an argument by position, and `ctx.ReturnValue` the return value of an fexit.
- `[Unchecked]` takes a `KPtr<T>` of another structure than the pinned kernel's (`tcp_v4_connect`'s address was a
  `sockaddr` before it was a `sockaddr_unsized`).
- The pointers an fentry or fexit program gets, and the structure pointers read from them, are read with plain loads;
  every other kernel pointer with `bpf_probe_read_kernel` ([kernel pointers](kernel-pointers.md)).

## kprobe registers

`KprobeContext`'s `ctx.Arg0` to `Arg5`, `ctx.ReturnValue`, `ctx.InstructionPointer` and `ctx.StackPointer` read the
register the architecture uses: x86_64's `di`, `si`, `dx`, `cx`, `r8`, `r9` or arm64's `x0` to `x5`. It is one object:
`Vmlinux.HasX86Registers()` is a CO-RE "field exists" relocation (`pt_regs.di`) that the loader sets to 1 or 0, so the
verifier explores only the branch of the architecture it runs on, and arm64's registers are read through the
`pt_regs___arm64` flavor of the type, which CO-RE matches to the kernel's `pt_regs`. `ctx.Regs()` is the same pointer as
a `KPtr<PtRegs>`, for any other field, with x86_64's generated from the pinned BTF.

The two layouts are the UAPI ones. The resolver is tested against a kernel BTF of each shape built in the test
(`KprobeRegistersTests`), and both halves in real kernels (x86_64 in CI, arm64 in the container kernels).

## Uprobes, multi probes and USDT

`[KprobeMulti]`, `[KretprobeMulti]`, `[Uprobe]`, `[Uretprobe]`, `[UprobeMulti]`, `[UretprobeMulti]` and `[Usdt]` are
all kprobe programs; the section is what tells them apart, and it is libbpf's, written with or without what they attach
to (`[Uprobe]` or `[Uprobe("/usr/bin/app", "handle")]`).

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
- A uprobe takes an optional `KprobeContext` and up to six integer arguments.
- A USDT program takes an optional `UsdtContext` (`Arg(n)`, `TryArg(n, out value)`, `ArgCount`, `Cookie`) and the
  probe's arguments as parameters, up to twelve.
- The skeleton has them as `KprobeMultiProgram`, `UprobeMultiProgram` and `UsdtProgram`.

### Session programs

`[KprobeSession]` and `[UprobeSession]`: `Kfuncs.BpfSessionIsReturn(ctx)` says which run it is, and
`Kfuncs.BpfSessionCookie(ctx)` is what the entry run leaves for the return run. Which kernels libbpf loads them on
depends on the target ([kfuncs](kfuncs-and-externs.md)).

Tested in real kernels (`KernelProbeTests`, against libbpf's `usdt.bpf.h` reading the same probe, and
`KernelXdpFragsTests`); the USDT and uprobe runs are x86_64 only.

## Tracepoints

A `[Tracepoint]` program takes `TracepointContext`, which has no fields, or the event's own type,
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

```csharp
[Tracepoint("sched", "sched_process_exec")]
static int OnExec(Tracepoints.Sched.SchedProcessExec ctx)   // reads ctx.Pid, copies ctx.ReadFilename(ref name)
```

The pinned formats are those of the x86_64 7.0 kernel of CI's runner (Ubuntu's 7.0.0 azure kernel; the pinned BTF is its
7.0.0 generic kernel's), which the interop job uploads for refreshing them; events only arm64 has are not among them.
Tested in real kernels (`KernelTracingTests`, `KernelTracepointReadTests`).

## Hooks, struct_ops and programs on programs

- **Parameters are the kernel's prototype.** As for fentry, the arguments of a raw or BTF tracepoint (`btf_trace_<name>`), an fmod_ret function, a hook
  (`bpf_lsm_<hook>`), an iterator (`bpf_iter_<target>`, past its `meta`) or a struct_ops member are parameters, checked against the pinned BTF (NBPF2007), after an
  optional context for what has no parameter (`ctx.Arg(n)`, an iterator's `Seq` and `SessionId`). Each is the slot of the same number in the `u64` context; a raw
  tracepoint's pointers are probe read, the others' are loads.
- **Parameters a newer kernel changed** follow `--target-kernel`, for the security hooks and `security_*` functions:
  Linux 7.4 put a `const struct mnt_idmap *` before the arguments of `inode_permission`, `inode_create`, `inode_link`,
  `inode_symlink`, `inode_mkdir` and `inode_mknod`, and 7.2 changed `inode_listsecurity`.

  `eng/gen-lsm-hooks.cs` reads them from `lsm_hook_defs.h` and `security.h` of the pinned release and of each after it
  (`PrototypeChanges.g.cs`), and types them with the pinned BTF. This goes for `[Lsm]`, `[LsmCgroup]`, `[Fentry]`,
  `[Fexit]`, `[FmodRet]` and `[Kprobe]`.

  A program reads arguments by their places, so on a kernel with others it would read other values than it declares, and
  the verifier need not mind: the object says in a decl tag, `nbpf:kernel:`, what parameters it was compiled for, and
  the loader refuses it on a kernel whose function has others (libbpf does not look). `ctx.Arg(n)` alone is taken as
  written. A kernel function outside the security API that changed is not known: `[Unchecked]` and `ctx.Arg(n)` are for
  those.
- **Writable raw tracepoints** are `[RawTracepoint("...", Writable = true)]` (section `raw_tp.w/`). The first argument, which the verifier types as
  `PTR_TO_TP_BUFFER`, may be taken by `ref` (no larger than what it points to in the pinned kernel) and is then read and written in place, at constant offsets; it
  is not given to helpers. The kernel attaches such a program only to a tracepoint declared writable.
- **Values the verifier takes** are checked as for fentry: an iterator 0 or 1, an LSM hook an errno (a bool for the hooks in the kernel's `bool_lsm_hooks` set, which no header
  or BTF says, so `eng/gen-lsm-hooks.cs` reads it from the source of the pinned release), lsm_cgroup 0 or 1, and
  what the modules before an LSM program decided may be passed on.
- **Programs on programs.** `[Freplace("function")]` is a function with the target's own parameters, in registers: the
  context type (`XdpContext`, `SkBuffContext`, another program context) or numbers, at most five, and a number returned.

  Its BTF prototype is that, which the kernel compares with the target's, a context by the name of its structure; it is
  checked for helpers as an XDP program where it takes an `XdpContext`, and by the verifier alone otherwise. A target
  written in C# can be replaced as a whole program (its methods that are called are static functions, which the kernel
  does not replace).

  `[Fentry]` and `[Fexit]` take `BpfProgram = true` for a function of a program: the parameters are read as declared (an
  fexit's return value after all of them; `ctx.ReturnValue` needs a kernel function), the program's BTF carries them in
  a decl tag, `nbpf:target:`, and the loader checks count, sizes and signs against the target's BTF.
- **LSM sleepable and lsm_cgroup** are separate attributes and sections; which cgroup an lsm_cgroup program sees is the kernel's choice per hook.
- **Syscall programs** take `ref` the host's struct: the context is that struct, and the host passes it with `RunSyscall`, which gives back the `int` the program returns. `Bpf.SysBpf` gives the program
  BPF system calls, its attribute a struct the program declares.
- **perf_event** programs read `struct bpf_perf_event_data`, whose registers differ by architecture: a CO-RE "field exists" relocation chooses, as for kprobes.
- **struct_ops** is a static class nested in the object, `[StructOps("<structure>")]`: methods marked
  `[StructOpsMember]` are the members of the same name (underscores and case aside), constants set data members, and the
  object writes the variable and its relocations as clang does, so libbpf reads them too. A member's program is checked
  against the member's function type.

  **A data member is an integer, bool, enum or character array**, what a C# constant can say: a member that is a struct
  or union, or any other array or a pointer, cannot be set (NBPF2006) and is left zero. In the pinned kernel the only
  structures nested in one a program can implement are the `list` links of `tcp_congestion_ops`, `hid_bpf_ops` and
  `smc_hs_ctrl`, which are the kernel's own.

  A class, not an interface implementation: a structure's members are all optional, and there are hundreds of structures
  to stay generic over.
- **Syscall, perf_event, iterator and raw tracepoint bodies.** `[Syscall]` takes `ref` a struct of the host's,
  `[PerfEvent]` a `PerfEventContext` (the sample and the interrupted registers), and iterators write with
  `Bpf.SeqPrintf`, `Bpf.SeqWrite` and `Vmlinux.SeqPrintfBtf`.

`[RawTracepoint]`, `[BtfTracepoint]`, `[FmodRet]`, `[Lsm]`, `[LsmCgroup]`, `[Iterator]`, `[StructOps]` and `[Freplace]`
programs are each loaded and run on real kernels (`KernelTracingProgramTests`).
