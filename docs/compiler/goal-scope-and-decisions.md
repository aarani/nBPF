# The compiler: goal, scope and decisions

Which [milestones](milestones.md) are done, and [what remains](open-items.md).

## Goal

Write BPF programs in a restricted subset of C#. Compile the IL of the
resulting assembly straight to a BPF ELF object, with **no clang in the build
or runtime path**. The object loads through the existing `Nbpf.Core` loader.

Success looks like: `dotnet build` on a project containing a C# XDP program produces an object that loads, attaches and
passes the verifier on the supported kernels, with verifier errors reported against the C# source line.

## Scope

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

**Non-goals:** Windows eBPF backend, an IDE analyzer (that stays phase 6, P4),
a generic .NET-to-BPF translator (this is a restricted subset, by design).

## Decisions

| # | Decision | Choice |
|---|---|---|
| 1 | Assemblies | `Nbpf.Kernel` (authoring surface), `Nbpf.Compiler` (build-time), and since M10 the generated kernel structures, separate so `Nbpf.Kernel` holds nothing derived from the kernel's internals: `Nbpf.Kernel.Types` (every structure's marker type and the curated accessors) and packages named for what is in them, `Nbpf.Kernel.Types.Net`, `.Fs`, `.Mm` and so on, for the rest (the compiler treats all of them as the surface) |
| 2 | Placement | Parallel track alongside phase 4 and later; does not block them |
| 3 | Authoring names | Idiomatic C#: `[Xdp]`, `[Tracepoint("sched", "sched_switch")]`, typed map classes (`ArrayMap<K,V>`) |
| 4 | Minimum kernel for compiled programs | **5.15** (the runtime loader still supports 5.4) |
| 5 | Target frameworks | **net10.0** for both `Nbpf.Kernel` and `Nbpf.Compiler`, so the compiler can reference `Nbpf.Core` directly |
| 6 | Build host | **`dotnet build` only.** Visual Studio's .NET Framework MSBuild is not supported, so nothing needs netstandard2.0. The build target runs the compiler as its own process rather than as an in-process task, because MSBuild's reused nodes keep task assemblies loaded and locked while the compiler itself is being developed (settled at M13: it stays a process). An editor is not a build: its C# host runs the compiler in-process, as an analyzer ([in an editor](editor-diagnostics-and-live-skeletons.md)), and Visual Studio's stays out (#258) |
| 7 | Kernel verify | The optional verify step runs **locally too**, through the existing container/QEMU harness (`eng/test-linux.sh`, `CONTAINER_KERNEL`), not only in CI |
| 8 | Kernel types | All of them, generated from the repository's pinned BTF by [the P3 generator](../design-time/kernel-type-generation.md) (`Vmlinux.*`), not hand-declared. P3 moves up to phase 5 so it lands before M10 |
| 9 | Kernel pointers | **`KPtr<T>`, a read-only handle that is followed through generated accessors, never dereferenced.** `T` is a marker that names the structure (its layout, where code holds the bytes, is `Nbpf.Kernel.Structs.T`); the compiler turns accessor calls into CO-RE loads. See [kernel pointers](kernel-pointers.md) |
| 10 | Nothing is copied by hand | Every struct, enum, flag, helper, kfunc, program type, map type and context a program needs is **generated from pinned kernel headers and BTF**, with the headers' documentation and an SPDX license line, and is **trimmed from outputs**: an object holds only the BTF its program touched. A partly-there surface is a gap to close, listed in [Open items of the compiler](open-items.md)  |
| 11 | PascalCase everywhere | Every generated name is PascalCase, kernel types and fields included (`task_struct` is `TaskStruct`, `skc_dport` is `SkcDport`, `__sk_common` is `SkCommon`). The rule is mechanical and written in [Generating the kernel's types](../design-time/kernel-type-generation.md); where it cannot tell two kernel names apart (or gives none) the generator stops and asks for a line in `eng/vmlinux/names.txt`, never a number; attributes keep the real kernel names |

Consequence of decision 4: the compiled-program tests are not run on the 5.4 and
5.10 QEMU jobs, since nothing promises that those kernels take what the compiler
writes. CI needs a 5.15 kernel built the same way as the 5.4 one. The older jobs
run the loader suite, and two classes of the compiled-program tests whose objects
they do load, the checksum rewrites and the tunnel keys ([Testing strategy](../testing/testing-strategy.md)).
