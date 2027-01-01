# Goals and scope

> A managed eBPF loader and toolchain for C#, with a type-provider-style
> design-time surface generated from kernel BTF.

This is the plan. What is built is in [roadmap and phases](roadmap-and-phases.md), and what does not work yet in the
[README](../README.md#what-does-not-work-yet).

**Target:** .NET 10+ (library), netstandard2.0 (generators), Linux 5.4+ (runtime loader), Linux 5.15+ (programs compiled
from C#).

## Goals and non-goals

### Goals

- **Zero native dependencies at runtime.** A NativeAOT'd single static binary with
  BPF programs embedded, running in a distroless container.
- **CO-RE by default.** One build artifact runs unmodified across kernel versions
  and distro configs.
- **Nothing is copied from the kernel by hand.** Every struct, enum, flag, helper, program
  type and map type a program needs is generated from pinned kernel headers and BTF. Generated code
  carries the kernel's own documentation and license, and a compiled object or host binary holds
  only what its program touched ([Generating the kernel's types](design-time/kernel-type-generation.md)).
  A surface that is only partly there is a gap to close, not a limit of the design.
- **PascalCase everywhere.** Every generated name is PascalCase, kernel types and fields included
  (`task_struct` is `TaskStruct`, `skc_dport` is `SkcDport`), however the kernel spells it
  ([Generating the kernel's types](design-time/kernel-type-generation.md)).
- **No stringly-typed API.** Map names, program names, tracepoint names, and event
  struct layouts are all compile-time entities derived from BTF.
- **Errors move left.** Verifier rejections should surface at the source line, from the
  build where a kernel can be asked, not as an `errno` at 3am.
- **Trim- and AOT-clean throughout.** No reflection, no dynamic codegen.
- **BPF programs in C# too, on a parallel track.** A restricted subset compiled
  straight from IL to a BPF object, with no clang
  ([Roadmap and phases](roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf)). The loader and the C path
  don't depend on it. This used to be a non-goal; the plan changed after phase 3.

### Non-goals

- Windows support in v1 (but see the note in [Risks](risks.md) — keep the door open).
- Being a general-purpose ELF or BTF library. These are internal components with a
  public surface only where the toolchain needs one.

## Managed code rather than libbpf

Two viable architectures exist. Everything else follows from this choice.

**Option A — P/Invoke over libbpf.** Fast to stand up, inherits CO-RE for free. But
it drags in libbpf + libelf + zlib, ties you to a native ABI that churns, breaks
NativeAOT single-file deployment, and surfaces C error codes instead of C# exceptions.

**Option B — Pure managed loader.** Issue `bpf(2)` directly; parse ELF and BTF
yourself; implement CO-RE yourself. This is what [`cilium/ebpf`](https://github.com/cilium/ebpf)
did for Go, and it is a large part of why Go won the eBPF tooling space. Cost: CO-RE
is genuinely hard.

### Decision

**Option B, with Option A retained permanently as a differential-testing oracle.**

The managed loader is the only one the packages have. libbpf stays in the test suite
*forever*, comparing relocated instruction streams instruction for instruction, through
a small C harness and not a second backend of the loader. See [Testing strategy](testing/testing-strategy.md).

## Target user experience

Everything below is in service of this being the entire program:

```csharp
// probe.bpf.c compiles and generates ExecSnoop as a partial class
using var probe = new ExecSnoop();

probe.Config.MinUid = 1000;          // -> .rodata, frozen at load
probe.Load();
using var _ = probe.Programs.HandleExec.Attach(Hooks.Tracepoint.Syscalls.SysEnterExecve);

await foreach (var e in probe.Events.ReadAllAsync(ct))
    Console.WriteLine($"{e.Pid} {e.Comm} {e.Filename}");
```

`ExecSnoop`, `Config`, `Programs.HandleExec`, `Events`, the `Event` struct, and the
`Hooks.*` tree are all generated from BTF. Nothing is stringly-typed. Nothing is
reflected over, so it AOTs.
