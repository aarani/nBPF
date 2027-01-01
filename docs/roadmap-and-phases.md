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

**Status:** ✅ done. XDP is done: it attaches by bpf_link (5.9+) or netlink `IFLA_XDP`, and the drop counter is verified
on loopback in generic mode on 6.18 and 5.4, through `PROG_TEST_RUN`, and in native mode on a veth pair, which meets the
exit criterion. Tracepoints, kprobes and uprobes attach by perf-event bpf_link (5.15+) or `PERF_EVENT_IOC_SET_BPF`.

Every cgroup hook 5.4 has (cgroup_skb, sock, sock_addr, device, sysctl) attaches by cgroup bpf_link (5.7+) or
`BPF_PROG_ATTACH`. tc attaches by TCX (6.6+) or netlink clsact + cls_bpf. fentry/fexit load against kernel BTF and
attach by `BPF_RAW_TRACEPOINT_OPEN` (5.5+). Deferred: XDP on a physical NIC (the attach feature probes, deferred with
it, are built since)

## Phase 4

**Scope:** **P1** skeleton generator + MSBuild + templates

**Exit criterion:** The [Goals and scope](goals-and-scope.md#target-user-experience) snippet is the complete program

**Status:** Started: the build embeds the objects of referenced projects in the host's assembly and
`BpfObject.Load(typeof(XdpDrop))` finds them (no file name); structs shared by both sides (declared in a project or a
package that both reference) and `RingBuffer<TEvent>` work; the generator that types maps, programs and read-only
globals as C# members has its first slice (`src/Nbpf.SourceGen`: programs, typed maps and read-only globals, packaged
and run in a kernel; it reads the embedded object, not the program's assembly).

Writable globals are properties too (mapped into the host on 5.5 and later). A typed ring buffer is a
`BpfRingBuf<TEvent>` (the event type travels in a BTF decl tag). A program is typed by kind (`XdpProgram`,
`TracepointProgram`, ...), chosen from its section, with only that kind's ways of attaching.

The attach *surface* of [the design-time surfaces](design-time/type-provider-surfaces.md) (every tracepoint and kprobe
target as a type) is separate and not started. For programs written in C# its input can be the embedded object itself:
the names, kinds, types and defaults of the globals are in its BTF and `.rodata`

## Phase 5

**Scope:** **P3** kernel types + `PROG_TEST_RUN` contexts

**Exit criterion:** `Vmlinux.XdpMd` test input; the whole UAPI surface is generated with docs and license; the internal-type package size is measured and the shipping form chosen; the compiler track's CO-RE (M10) uses the same types

**Status:** Started: the `PROG_TEST_RUN` contexts are the generated structures (`XdpMd`, `__sk_buff` and the others), which `Nbpf.Testing`'s runs take and hand back

## Phase 6

**Scope:** **P4** design-time verifier analyzer

**Exit criterion:** Verifier error appears as a squiggle on the right line of `.bpf.c`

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

Running alongside phase 4 and later, without blocking them: the C# → BPF compiler
of [Roadmap and phases](#the-parallel-track-compiling-c-to-bpf).

## The parallel track: compiling C# to BPF

Planned; milestones M0 to M6 are built and M7 is mostly done (a helper table generated from the kernel's headers, with a
version and measured program types, and a compile error that names the kernel a helper needs) and M8, M9, M11 and M12
are done on 5.15, 6.8 and 6.18 (tail calls through a program array; loops proved bounded at compile time; ring buffer
events, and constants the host sets before load; the kernel's refusals translated to the C# line), and M13 is done (an
MSBuild target compiles after `csc`, incrementally, with an optional kernel verify) (the authoring surface, the first
fixture with its clang oracle, the IL reader with its `dump` command, the front end that compiles programs to SSA IR,
tracks what each pointer points into, and rejects an unchecked map-value dereference at the C# line, and the restriction
checker that reports every construct BPF cannot express as a named rule, plus the stack accounting, and the backend:
instruction selection, register allocation with spills, frame layout, and a disassembler), and the object writer (ELF,
BTF and BTF.ext in clang's shape, checked against the loader's own map planner and linker).

It produces `.bpf.o` files, which 6.8.12 and 5.15.227 kernels load and run (M6). The full plan is in [the compiler's documents](compiler/goal-scope-and-decisions.md), and this is their summary. Until phase 3 this was out of scope until after phase 8 (it sat under [Out of scope for now](#out-of-scope-for-now)). That decision changed: it is now a track of its own.

**Goal.** Write BPF programs in a restricted subset of C#, and compile the
assembly's IL straight to a BPF ELF object, with no clang in the build or runtime
path. The object loads through `Nbpf.Core`'s loader like a clang-built one. It's
done when `dotnet build` on a project with a C# XDP program produces an object
that loads, attaches and passes the verifier on the supported kernels, with
verifier errors reported at the C# line.

**Decisions.**
- **Two assemblies.** `Nbpf.Kernel` is the authoring surface: idiomatic attributes
  (`[Xdp]`, `[Tracepoint("sched", "sched_switch")]`), typed map classes
  (`ArrayMap<K,V>`), helper stubs and context types, with no logic but the few members
  that are inlined into programs (the header getters, the USDT argument reader). `Nbpf.Compiler`
  is build-time only: IL reader, IR, restriction checker, backend, ELF, BTF and
  BTF.ext writers. `Nbpf.Core` is untouched; the compiler reuses its instruction
  model, BTF reader, feature probes and loader.
- **net10.0 and `dotnet build` only.** Visual Studio's .NET Framework MSBuild is
  not a target, so neither assembly needs netstandard2.0, and the compiler can
  reference `Nbpf.Core`. Its optional kernel-verify step runs locally through
  the container/QEMU harness ([Testing strategy](testing/testing-strategy.md#84-live-kernel-integration-tests)) as well
  as in CI.
- **Kernel floor: 5.15** for compiled programs, while the loader stays at 5.4.
  Bounded loops are native there, so no unrolling. CI needs a 5.15 kernel before
  M6 ([Testing strategy](testing/testing-strategy.md#84-live-kernel-integration-tests)).
- **Authoring surface.** One `[BpfObject]` class per object, maps as attributed
  fields, lookups that must be checked with `IsNull`, a bounds-checked packet
  cursor with raw pointers as an `unsafe` escape hatch (both proved inside the packet by the compiler), generated headers, `Bpf.*` helpers and
  `Atomic.*` operations ([the authoring surface](compiler/authoring-surface.md) has samples).
  Kernel types come from P3 ([Generating the kernel's types](design-time/kernel-type-generation.md)), which
  is why P3 is phase 5. Emitted code defaults to ISA v3.
- **Out by decision:** optimization passes and heap abstractions (`new`,
  `Dictionary`, `bpf_obj_new`). The IR must not preclude either.

**Pipeline.** Roslyn → IL and portable PDB → IL reader (`System.Reflection.Metadata`)
→ CFG and SSA (Braun et al.), typed with pointer kinds (context, packet, map value,
maybe-null map value, stack, ringbuf reservation, kernel BTF pointer) → restriction
and verifier-shape checks, with diagnostics at the C# line → SSA destruction,
linear-scan allocation with spills, instruction selection → ELF + BTF + BTF.ext.
Dereferencing an unchecked map lookup is a compile error, not a verifier rejection.

**Milestones** (table in [Milestones of the compiler](compiler/milestones.md)). M0–M6 is the first usable slice:
authoring surface and clang-built C oracles, IL reader, SSA IR, restriction checker, backend core, object output, then
load and differential `PROG_TEST_RUN` against the oracles on 6.8 and 5.15. The plan is reviewed at M6.

M7 added the helper table (kfuncs moved to M10) and M8 tail calls (subprograms were already there) and M9 loop bounds;
M11 added ring buffer events and host-set constants; M10 added CO-RE and the generated kernel types (kernel fields read
with relocations, every structure of the pinned BTF, in packages named for what is in them); M12 translated the
verifier's log to the C# line; M13 added the MSBuild target; M14 adds hardening.

After M10, the packet headers became generated types (`Nbpf.Kernel.Structs`, in place of three hand-written ones), `ctx.Data` and `ctx.DataEnd` were lowered, and a
bounds analysis made what the verifier would refuse of a packet access a compile error.

After M10, programs on kernel functions were added: `[Fentry]` and `[Fexit]`, and `[Kprobe]` programs whose parameters are
typed from the function's prototype. The compiler carries the pinned BTF for that (it never reads the running kernel's; where a newer release changed a
security hook's parameters, the target kernel says which it types, and the loader checks them against the running one's),
reads the pointers the verifier knows the type of with plain loads and every other with probe reads, and each tracepoint
has a generated context type ([decision 9](compiler/kernel-pointers.md)).

**Testing.** Each fixture also exists in C, built by clang, as an oracle: clang appears nowhere else. The IL reader is
checked against the runtime's own reflection over real assemblies ([Pipeline, IL reader and
IR](compiler/pipeline-il-reader-and-ir.md)), and the front end's IR by running it in an interpreter against the real C#
methods and by C# programs that mark their own expected error lines ("What M2 settled").

Each restriction rule has a negative fixture that marks its own line, and a test fails if a diagnostic code has none
("What M3 settled"). The oracles are checked in, and CI rebuilds them before it runs the tests (`eng/gen-oracles.sh`).
One negative test per diagnostic, golden instruction output, random IR compiled and run against its interpreter, and
selected kernel selftests as verifier-shape tests.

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
