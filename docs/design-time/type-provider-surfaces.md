# The design-time surfaces

## Why this framing

The design here is deliberately modeled on **F# type providers**: a compile-time
mechanism that turns an external, machine-readable schema into first-class types.
eBPF is an unusually good fit, because the kernel exposes *enormous* amounts of exactly
that kind of schema — BTF, tracepoint format files, available attach points.

C# has no type providers. What it has is **Roslyn incremental source generators**
(`IIncrementalGenerator`, Roslyn 4.0 / .NET 6+), which cover most of the same ground.

The differences that matter here:

| | F# type provider | C# source generator |
|---|---|---|
| Output | Erased **or** generated types | Source text only — always real metadata |
| Laziness | Yes; unbounded type space, materialize on touch | No; everything emitted eagerly |
| Static parameters | `JsonProvider<"sample.json">` | No equivalent — config via MSBuild items or marker attributes |
| Design-time execution | Arbitrary code, can hit a live DB | Same in principle, but IO outside `AdditionalFiles` breaks incrementality |
| Can modify existing code | N/A | No, additive only |
| Assembly TFM | Normal | netstandard2.0, to run in every Roslyn host (ours is net10.0, [why](verifier-analyzer-and-pinned-btf.md#generator-constraints)) |

**The gap that matters is erasure.** An F# SQL provider can expose a 10,000-table
database because untouched tables cost nothing. A C# generator exposing the same
database emits 10,000 real types into the assembly. For eBPF this is decisive: vmlinux
BTF for a modern kernel is roughly **100k types**, and naively generating it would
produce hundreds of megabytes of source and make the IDE unusable.

Two techniques partially recover it, and both are load-bearing in this design:

1. **Demand-driven syntactic scanning.** A generator can walk the user's syntax trees
   looking for `Vmlinux.TaskStruct` *before binding to anything* — it is just a
   `MemberAccessExpressionSyntax` on an identifier. Generate only what is referenced,
   plus a controlled closure. This is the standard approximation of laziness and it
   works well.
2. **Interceptors** (C# 12), which let a generator redirect a specific call site to
   generated code — the nearest thing to erasure C# has.
   ⚠️ Still gated behind `<InterceptorsNamespaces>` and went through a breaking
   redesign of `[InterceptsLocation]` (line/column → checksum-based) in the .NET 9
   cycle. **Verify current stability before building on it.**

Four provided surfaces follow. Note that the weakest one is the most obvious one —
"provide all of vmlinux" — because kernel struct field access happens in the **C**
program, not in C#. (Programs written in C# through the compiler track of
[Roadmap and phases](../roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf) changes that: they read kernel
structs through P3's generated types, which is why P3 moved up to phase 5.)

## Skeleton from a .bpf.o (P1)

**Input:** the compiled object's BTF, via `AdditionalFiles`.
**Output:** the partial class, config struct, program handles, map wrappers, event
structs with `[FieldOffset]` from BTF.

The first slice is built, for the objects of the projects an application references:
[Skeleton classes](../compiler/skeleton-classes.md).

This is the backbone. MSBuild item metadata is the static-parameter analogue:

```xml
<BpfProgram Include="probes/execsnoop.bpf.c"
            ClassName="ExecSnoop"
            Kernel="btf/6.8-generic.btf" />
```

## The attach surface (P2)

**The best idea in this document.**

The kernel tells you, at design time, every place a program can attach and the exact
signature of each:

| Source | Provides |
|---|---|
| `/sys/kernel/tracing/events/**/format` | every tracepoint + its argument struct |
| vmlinux BTF `FUNC` entries | every fentry/fexit target with full prototypes |
| `/sys/kernel/btf/*` | kfuncs and their signatures |
| `available_filter_functions` | valid kprobe targets |

Today, attaching to a misspelled tracepoint — or to a handler whose signature does not
match the hook — fails at load time with an `errno`. Provide it instead:

```csharp
probe.Programs.HandleExec.Attach(Hooks.Tracepoint.Syscalls.SysEnterExecve);
probe.Programs.OnConnect.Attach(Hooks.Fentry.tcp_v4_connect);
//                                          ^ compile error if the C handler's
//                                            args don't match the kernel prototype
```

This is the surface that behaves most like a real type provider: large, machine-derived,
and located exactly where users make typos.

It is also where **demand-driven generation is mandatory** — there are ~50k kprobe
targets. Emit only the ones whose member-access expressions actually appear in source.
