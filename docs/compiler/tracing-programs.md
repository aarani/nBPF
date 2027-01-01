# Tracing, probe, hook and interface programs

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

**Tracing programs.** `[Fentry]` and `[Fexit]` (Linux 5.5) and `[Kprobe]` and `[Kretprobe]` programs take the probed
function's arguments as parameters, after an optional `FentryContext`, `FexitContext` (`ctx.Arg(n)`, and
`ctx.ReturnValue` for fexit) or `KprobeContext`: `static int Name(KPtr<Vmlinux.Sock> sk, ulong uaddr, int addrLen)`, and
for fexit the return value after all of them (a kretprobe takes only it).

The compiler checks each against the function's prototype in the pinned BTF, which it carries (NBPF2007); a function it
does not have is a warning (NBPF3006), and `[Unchecked]` takes a `KPtr<T>` of another structure than the pinned kernel's
(`tcp_v4_connect`'s address was a `sockaddr` before it was a `sockaddr_unsized`). An fentry or fexit program returns 0
(NBPF2007).

The pointers an fentry or fexit program gets, and the structure pointers read from them, are read with plain loads;
every other kernel pointer with `bpf_probe_read_kernel` ([Kernel pointers and CO-RE](kernel-pointers.md)). A kprobe
takes the first six arguments, read from the registers of x86_64 or arm64 by CO-RE.

**Probes and USDT.** `[KprobeMulti]`, `[KretprobeMulti]`, `[Uprobe]`, `[Uretprobe]`, `[UprobeMulti]`, `[UretprobeMulti]`
and `[Usdt]` write libbpf's sections, with or without what they attach to (`[Uprobe]` or `[Uprobe("/usr/bin/app",
"handle")]`).

A uprobe takes an optional `KprobeContext` and up to six integer arguments (a pointer is a `ulong`, read with
`Bpf.ProbeReadUser`); a kprobe_multi program that names one kernel function is checked against its prototype like a
kprobe.

A USDT program takes an optional `UsdtContext` (`Arg(n)`, `TryArg(n, out value)`, `ArgCount`, `Cookie`; `n` is a
constant) and the probe's arguments as parameters, up to twelve; the compiler adds libbpf's `__bpf_usdt_specs` map to
the object. An `xdp.frags` program's helpers are checked against Linux 5.18 at least. The skeleton has them as
`KprobeMultiProgram`, `UprobeMultiProgram` and `UsdtProgram`.

Tested in real kernels (`KernelProbeTests`, against libbpf's `usdt.bpf.h` reading the same probe, and
`KernelXdpFragsTests`); the USDT and uprobe runs are x86_64 only.

`[KprobeSession]` and `[UprobeSession]` are the session programs: `Kfuncs.BpfSessionIsReturn(ctx)` says which run it is
and `Kfuncs.BpfSessionCookie(ctx)` is what the entry run leaves for the return run. libbpf loads such an object on Linux
7.0 and newer, or, built with `--target-kernel` 6.12 to 6.19, on those kernels ([Kernel functions (kfuncs) and
externs](kfuncs-and-externs.md)).

**Other tracing, hook and interface programs.** `[RawTracepoint]`, `[BtfTracepoint]`, `[FmodRet]`, `[Lsm]`,
`[LsmCgroup]` and `[Iterator]` programs take the tracepoint's, function's, hook's or iterator's arguments as parameters,
checked against the pinned BTF as for fentry.

The hooks and `security_*` functions whose parameters newer kernels changed (7.4 put an idmap before the inode of
`inode_permission` and five like it) take the `--target-kernel`'s, and the loader refuses the program on a kernel with
others ([Tracing, probe, hook and interface programs](tracing-programs.md)).

`[Syscall]` takes `ref` a struct of the host's (`Bpf.SysBpf` makes BPF system calls), `[PerfEvent]` a `PerfEventContext`
(the sample and the interrupted registers), and iterators write with `Bpf.SeqPrintf`, `Bpf.SeqWrite` and
`Vmlinux.SeqPrintfBtf`. `[RawTracepoint("...", Writable = true)]` (`raw_tp.w/`) may write the buffer a writable
tracepoint hands it, taken by `ref`.

A `[StructOps("tcp_congestion_ops")]` class nested in the object implements one of the kernel's interfaces:
`[StructOpsMember]` methods are the functions, constants the data members (integers, bools, enums and character arrays
only: a nested struct or union cannot be set, and in the pinned kernel the ones there are, `list` links, are the
kernel's own), and the object has the `.struct_ops` (or `.struct_ops.link`) variable clang would write.

`[Freplace("function")]` replaces a function of a loaded program, with that function's parameters (a context and
numbers), and `[Fentry]` and `[Fexit]` with `BpfProgram = true` trace one, their parameters declared as the function has
them and checked by the loader against its BTF. Values the verifier refuses to be returned are NBPF2007. Each is loaded
and run on real kernels (`KernelTracingProgramTests`).

**Tracepoint fields.**

`Nbpf.Kernel.Types.Tracepoints` has a context type for each tracepoint of `eng/tracefs` (generated by
`eng/gen-tracepoints.cs` from the tracefs formats and the pinned BTF): `[Tracepoint("sched", "sched_process_exec")]
static int OnExec(Tracepoints.Sched.SchedProcessExec ctx)` reads `ctx.Pid`, copies `ctx.ReadFilename(ref name)`, and so
on; the parameter must be the type of the tracepoint the attribute names.

Numbers and pointers are loads from the context, arrays and variable-length data probe reads, with CO-RE relocations
where the record's kernel structure has the field (the syscall events and events of modules have none, and read at the
format's offsets).

The pinned formats are those of the x86_64 7.0 kernel of CI's runner (Ubuntu's 7.0.0 azure kernel; the pinned BTF is its
7.0.0 generic kernel's), which the interop job uploads for refreshing them; events only arm64 has are not among them.
Tested in real kernels (`KernelTracingTests`, `KernelTracepointReadTests`).
