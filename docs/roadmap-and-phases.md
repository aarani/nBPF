# Roadmap and phases

Phases 0–3 are the load-bearing runtime engineering and are unaffected by the
type-provider framing. Phase 4 is where it becomes something people actually want to
use — **resist the temptation to start there.**

## Phase 0

**Scope:** Syscall layer, map CRUD, hand-assembled program, ringbuf

**Exit criterion:** A hand-written instruction array loads and emits events

**Status:** ✅ done

## Phase 1

**Scope:** ELF + BTF parse; map / global / subprog relocations

**Exit criterion:** Real clang output for a tracepoint loads on the build kernel

**Status:** ✅ done — `BpfObject.Load` passes the exit criterion in the container tests

## Phase 2

**Scope:** CO-RE field relos, vmlinux BTF, feature probes

**Exit criterion:** Same binary runs on 5.4 and 6.8 unmodified

**Status:** ✅ done — the suite passes on booted 6.8.12 (Apple `container`) and 5.4.302 (QEMU in CI); the attachment-dependent probes move to phase 3

## Phase 3

**Scope:** Attachment breadth: XDP, TC/TCX, cgroup, fentry, netlink

**Exit criterion:** XDP drop counter on a live NIC

**Status:** ✅ done ([how attaching works](attach/how-attaching-works.md)). The drop counter is verified on loopback in
generic mode on 6.18 and 5.4, through `PROG_TEST_RUN`, and in native mode on a veth pair, which meets the exit
criterion. XDP on a physical NIC was deferred on purpose, since neither CI nor the dev container has one; so were the
attach feature probes, which are built since.

Also built after the phase: kprobe_multi and uprobe_multi, USDT, multi-buffer XDP, replacement of an attached program,
and the other tracing and interface program types.

## Phase 4

**Scope:** **P1** skeleton generator + MSBuild + templates

**Exit criterion:** The [Goals and scope](goals-and-scope.md#target-user-experience) snippet is the complete program

**Status:** started. Loading a program by its type and structs shared by both sides work
([MSBuild integration](compiler/msbuild-integration.md)), and the first slice of the
[skeleton generator](compiler/skeleton-classes.md) is built. The [attach surface](design-time/type-provider-surfaces.md)
(every tracepoint and kprobe target as a type) is separate and not started. For programs written in C# its input can be
the embedded object itself: the names, kinds, types and defaults of the globals are in its BTF and `.rodata`.

## Phase 5

**Scope:** **P3** kernel types + `PROG_TEST_RUN` contexts

**Exit criterion:** `Vmlinux.XdpMd` test input; the whole UAPI surface is generated with docs and license; the internal-type package size is measured and the shipping form chosen; the compiler track's CO-RE (M10) uses the same types

**Status:** Started: the `PROG_TEST_RUN` contexts are the generated structures (`XdpMd`, `__sk_buff` and the others), which `Nbpf.Testing`'s runs take and hand back

## Phase 6

**Scope:** **P4** verifier refusals at the source line, on every kernel, from any machine
([#59](https://github.com/aarani/nBPF/issues/59))

**Exit criterion:** A refusal names the C# line at run time ([#246](https://github.com/aarani/nBPF/issues/246)) and for
every supported kernel in QEMU

**Status:** the QEMU half is done: [`dotnet nbpf`](design-time/running-on-other-kernels.md) and `NbpfVerify`. The
run-time half is #246. The editor analyzer first planned is
[dropped](design-time/verifier-analyzer-and-pinned-btf.md#the-verifier-as-a-design-time-oracle-p4).

## Phase 7

**Scope:** **P2** attach surface, demand-driven

**Exit criterion:** Typo'd tracepoint name is a compile error

## Phase 8

**Scope:** NativeAOT, perf hardening, benchmarks

**Exit criterion:** Single static binary; ringbuf throughput within 15% of `cilium/ebpf`

**P4 is deliberately ahead of P2** — it is a smaller build and it changes day-to-day
experience more.

**P3 moved ahead of both** when the compiler track was planned. It used to be
phase 7; it is now phase 5, because C# programs read kernel structs through the
types it generates, and the compiler's CO-RE milestone (M10) needs them.

## The parallel track: compiling C# to BPF

Running alongside phase 4 and later, without blocking them: write BPF programs in a restricted subset of C# and compile
the assembly's IL straight to a BPF object, with no clang. It was out of scope until after phase 8; after phase 3 it
became a track of its own.

It is built. Its [goal, scope and decisions](compiler/goal-scope-and-decisions.md), its
[milestones](compiler/milestones.md) (M0 to M14) and [what remains](compiler/open-items.md) are the account of it.

## Out of scope for now

Writing the BPF program itself in C# used to be listed here. It is now a planned
parallel track: see [Roadmap and phases](#the-parallel-track-compiling-c-to-bpf).

### An F# type provider over the same BTF parser

Worth considering as a *side* deliverable rather than out of scope entirely.
`Nbpf.Core` is a plain library; a type provider over the same BTF parser is a few
hundred lines and gets you erased types, real laziness, and the full vmlinux universe at
no metadata cost — the thing C# cannot do.

If the team has any F# tolerance, it is the better front end for
[P3](design-time/kernel-type-generation.md) specifically.
