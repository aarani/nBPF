# eBPF for .NET — Design Plan

> A managed eBPF loader and toolchain for C#, with a type-provider-style
> design-time surface generated from kernel BTF.

**Status:** the plan. Phases 0 and 1 are built — the ELF reader of
[§4.2](#42-elf-reader), the BTF parser of [§4.3](#43-btf), and the map /
global-data / subprogram relocations of [§4.4](#44-relocations) exist, so a
real clang tracepoint object loads end to end. Phase 2's CO-RE engine is
built: `.BTF.ext` parsing, the resolver, the instruction patcher, and vmlinux
BTF loading, wired into `BpfObject.Load` and verified end to end in the
container tests against a suite pinning libbpf's semantics. Its offline
cross-kernel check is in place: every relocation of the fixtures is resolved
against the BTF of distribution kernels from 5.4 to 7.4, and checked against libbpf's
answers (see [§8.3](#83-co-re-portability-matrix-in-ci)). The feature probe
module is built (§4.5), and the exit criterion holds on booted kernels: the Linux
suite, including CO-RE against the running kernel's own BTF, passes on 6.8.12
under Apple `container` and on 5.4.302 in QEMU in CI (§8.4). That completes
phase 2. Carried over, by decision rather than oversight: the probes of §4.5 that
wait on attachment went to phase 3, which deferred them (they are built since), and the
extern steps of §4.4 are done (#46). Phase 3 is done, and these attach targets of §4.6 are built:
- **XDP.** Programs load from objects, and their packet logic is tested through
  `BPF_PROG_TEST_RUN` (§8.1). They attach through a bpf_link where the kernel has
  one, and through netlink `IFLA_XDP` where it doesn't. The drop counter works on
  loopback in generic mode on 6.18 and 5.4. It also works on a veth pair in native
  (driver) mode, which is phase 3's exit criterion.
- **Tracepoints, kprobes and uprobes.** They attach through a perf-event bpf_link
  (5.15+), or else `PERF_EVENT_IOC_SET_BPF`. kprobes and uprobes are created through
  their PMUs.
- **cgroup.** Every cgroup hook Linux 5.4 has: cgroup_skb (ingress, egress),
  cgroup_sock (sock_create, post_bind4/6), cgroup_sock_addr (bind, connect,
  sendmsg and recvmsg, v4 and v6), cgroup_device and cgroup_sysctl, and since then
  the newer hooks (sock_release, the name and unix ones), cgroup_sockopt and sock_ops. They attach
  through a cgroup bpf_link (5.7+), or else `BPF_PROG_ATTACH` with
  `BPF_F_ALLOW_MULTI`.
- **tc.** It attaches through a TCX link (6.6+), or else a netlink `clsact` qdisc
  plus a direct-action `cls_bpf` filter.
- **fentry/fexit.** Loaded against the running kernel's BTF and attached with
  `BPF_RAW_TRACEPOINT_OPEN` (5.5+); 5.4 gets a clear "needs 5.5".
- **Many probes, USDT, multi-buffer XDP and replacement** came after the phase:
  kprobe_multi and uprobe_multi with a probe per function as the fallback, USDT probes,
  `xdp.frags`, and another program in an attachment's place (§4.6).
- **The other tracing and interface types.** Raw and BTF tracepoints, fmod_ret,
  LSM and lsm_cgroup, BPF iterators, syscall programs, perf_event programs,
  struct_ops, and freplace, fentry and fexit on BPF programs (§4.6).

That completes phase 3. XDP on a physical NIC, which neither CI nor the dev
container has, was deferred on purpose. So were the attach-related probes of §4.5
(`bpf_link`, TCX), which are built since. Past phase 3, the first slice of the skeleton generator of
[§6.1](#61-p1--skeleton-from-bpfo) is built (`Nbpf.SourceGen`) and the packages of
[§10](#10-package-layout) are published as previews; the rest of phases 4 to 8 is still design. A compiler from a
restricted subset of C# straight to BPF is a parallel track
([§11.1](#111-parallel-track-compiling-c-to-bpf), detail in
[COMPILER.md](COMPILER.md)); its milestones M0 to M6 are done, with M7 mostly done, M8, M9, M11 and M12 done on 5.15, 6.8 and 6.18, M10 done, and M13 done (M14, hardening, done): the `Nbpf.Kernel`
authoring surface, the first fixture with its clang oracle, `Nbpf.Compiler`'s IL
reader with a `dump` command, its SSA front end with pointer-kind analysis and the
null-check diagnostic, the restriction checker with stack accounting, the backend that
compiles to BPF instructions and writes them as a BPF object file the loader reads, loops, CO-RE against generated kernel types, and the MSBuild targets that run it on `dotnet build`, which can also sign what they build ([§7.3](#73-signed-programs-nbpfsign)); kernels from 5.15 to 7.4 load and run those objects in CI. See STATUS.md for what actually works today.
**Target:** .NET 10+ (library), netstandard2.0 (generators), Linux 5.4+ (runtime
loader), Linux 5.15+ (programs compiled from C#).

---

## Table of contents

- [1. Goals and non-goals](#1-goals-and-non-goals)
- [2. The architectural bet: managed vs. libbpf](#2-the-architectural-bet-managed-vs-libbpf)
- [3. Target UX](#3-target-ux)
- [4. Loader architecture](#4-loader-architecture)
  - [4.1 Syscall layer](#41-syscall-layer)
  - [4.2 ELF reader](#42-elf-reader)
  - [4.3 BTF](#43-btf)
  - [4.4 Relocations](#44-relocations)
  - [4.5 Feature probes](#45-feature-probes)
  - [4.6 Attachment](#46-attachment)
- [5. C ↔ C# communication](#5-c--c-communication)
  - [5.1 Structs](#51-structs-generated-from-btf-never-hand-written)
  - [5.2 Ring buffer](#52-ring-buffer)
  - [5.3 Maps](#53-maps)
- [6. Design-time: the type-provider surfaces](#6-design-time-the-type-provider-surfaces)
  - [6.0 Why this framing](#60-why-this-framing)
  - [6.1 P1 — Skeleton from `.bpf.o`](#61-p1--skeleton-from-bpfo)
  - [6.2 P2 — The attach surface](#62-p2--the-attach-surface)
  - [6.3 P3 — Kernel types: all of them, trimmed from output](#63-p3--kernel-types-all-of-them-trimmed-from-output)
  - [6.4 P4 — The verifier as a design-time oracle](#64-p4--the-verifier-as-a-design-time-oracle)
  - [6.5 The design-time connection problem](#65-the-design-time-connection-problem)
  - [6.6 Generator engineering constraints](#66-generator-engineering-constraints)
- [7. Build UX](#7-build-ux)
- [8. Testing strategy](#8-testing-strategy)
- [9. Deployment and privileges](#9-deployment-and-privileges)
- [10. Package layout](#10-package-layout)
- [11. Phasing](#11-phasing)
  - [11.1 Parallel track: compiling C# to BPF](#111-parallel-track-compiling-c-to-bpf)
- [12. Risks](#12-risks)
- [13. Out of scope (for now)](#13-out-of-scope-for-now)
- [Appendix A: prior art](#appendix-a-prior-art)
- [Appendix B: glossary](#appendix-b-glossary)

---

## 1. Goals and non-goals

### Goals

- **Zero native dependencies at runtime.** A NativeAOT'd single static binary with
  BPF programs embedded, running in a distroless container.
- **CO-RE by default.** One build artifact runs unmodified across kernel versions
  and distro configs.
- **Nothing is copied from the kernel by hand.** Every struct, enum, flag, helper, program
  type and map type a program needs is generated from pinned kernel headers and BTF. Generated code
  carries the kernel's own documentation and license, and a compiled object or host binary holds
  only what its program touched ([§6.3](#63-p3--kernel-types-all-of-them-trimmed-from-output)).
  A surface that is only partly there is a gap to close, not a limit of the design.
- **PascalCase everywhere.** Every generated name is PascalCase, kernel types and fields included
  (`task_struct` is `TaskStruct`, `skc_dport` is `SkcDport`), however the kernel spells it
  ([§6.3](#63-p3--kernel-types-all-of-them-trimmed-from-output)).
- **No stringly-typed API.** Map names, program names, tracepoint names, and event
  struct layouts are all compile-time entities derived from BTF.
- **Errors move left.** Verifier rejections should surface as IDE squiggles, not as
  an `errno` at 3am.
- **Trim- and AOT-clean throughout.** No reflection, no dynamic codegen.
- **BPF programs in C# too, on a parallel track.** A restricted subset compiled
  straight from IL to a BPF object, with no clang
  ([§11.1](#111-parallel-track-compiling-c-to-bpf)). The loader and the C path
  don't depend on it. This used to be a non-goal; the plan changed after phase 3.

### Non-goals

- Windows support in v1 (but see the note in [§12](#12-risks) — keep the door open).
- Being a general-purpose ELF or BTF library. These are internal components with a
  public surface only where the toolchain needs one.

---

## 2. The architectural bet: managed vs. libbpf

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
a small C harness and not a second backend of the loader. See [§8](#8-testing-strategy).

---

## 3. Target UX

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

---

## 4. Loader architecture

### 4.1 Syscall layer

Namespace: `Nbpf.Core.Native`.

`[LibraryImport]`-generated `syscall(long nr, int cmd, void* attr, uint size)`.
`__NR_bpf` is **321** on x86-64, **280** on aarch64/riscv64, **386** on arm — a small
arch table, not a compile-time constant.

**Do not** model `bpf_attr` as one giant explicit-layout union. Define one blittable
struct per command and pass `sizeof`. The kernel uses the size argument for version
negotiation and requires trailing bytes to be zero, so per-command structs are both
cleaner and forward-compatible.

Wrap every fd in a `SafeHandle` subclass: `BpfMapHandle`, `BpfProgHandle`,
`BpfLinkHandle`.

Map `errno` to typed exceptions with actionable messages:

| errno | Exception | Message should say |
|---|---|---|
| `EPERM` | `BpfPermissionException` | `setcap cap_bpf,cap_perfmon,cap_net_admin+ep` |
| `EACCES` | `BpfVerifierException` | full verifier log, source line via `line_info` |
| `E2BIG` | `BpfProgramTooLargeException` | instruction count vs. limit |
| `ENOTSUPP` / `EINVAL` on load | `BpfFeatureUnsupportedException` | which feature, minimum kernel |
| `EAGAIN` on load, after the retries | `BpfException` | signals interrupted every attempt |

The verifier gives up with `EAGAIN` while a signal is pending on the loading thread, and a .NET process gets
signals from its own runtime. So `BPF_PROG_LOAD` is made up to 5 times, libbpf's `PROG_LOAD_ATTEMPTS`; like
libbpf, no other command is retried.

Consider `[SuppressGCTransition]` for `MAP_LOOKUP_ELEM` / `MAP_UPDATE_ELEM` **only** —
they are sub-microsecond and non-blocking. Everything else keeps the normal transition.
Measure before committing.

### 4.2 ELF reader

A minimal managed ELF64 reader. Roughly 400 lines, not a general-purpose library.

Sections that matter:

- program sections (named by `SEC()`)
- `.maps` (BTF-defined maps)
- `.rodata`, `.data`, `.bss`, and their `.rodata.*` (e.g. `.rodata.str1.1`), `.data.*`, `.bss.*` forms
- `license` (an object without one is loaded with an empty license, as libbpf does: not GPL-compatible)
- `.BTF`, `.BTF.ext`
- `.rel*` relocation sections

**Where it lives.** `Nbpf.Elf`, netstandard2.0 — *not* `Nbpf.Core` as
[§10](#10-package-layout) first sketched. The P1 generator reads a `.bpf.o` from
`AdditionalFiles` and parses the BTF inside it ([§7.1](#71-the-pipeline)), which means it
needs the ELF reader as well as the BTF parser, and a generator cannot reference a net10.0
assembly. Same constraint as [§6.6](#66-generator-engineering-constraints), same answer.

**Built.** Relocations are resolved back onto the section they apply to (via `sh_info`), so
callers never touch the `.rel*` sections directly. Two things the tests pin because they are
silent-corruption bugs otherwise: `.bss` is `SHT_NOBITS`, so its contents are empty while its
size is not — size the array map from the section header — and **section symbols are emitted
with `st_name == 0`**, so a subprogram-call relocation against `.text` resolves to an empty
name unless the reader substitutes the section's own name.

The reader reads either byte order; the loader takes little-endian objects only and refuses a big-endian one as soon as
it is read, before anything is made in the kernel. It refuses there too, as libbpf does, a static function in a program
section: a program is a global function, and a subprogram belongs in `.text`.

### 4.3 BTF

Full parser for the type graph:

```
INT, PTR, ARRAY, STRUCT, UNION, ENUM, ENUM64, FWD, TYPEDEF,
VOLATILE, CONST, RESTRICT, FUNC, FUNC_PROTO, VAR, DATASEC,
FLOAT, DECL_TAG, TYPE_TAG
```

This component is used **three times over** — for map definitions, for CO-RE, and for
C# codegen — so build it as a proper reusable library with a clean type-graph API, not
a parse-and-forget.

Also needed:

- **BTF sanitization** — rewrite kinds an older kernel rejects before `BPF_BTF_LOAD`.
- **vmlinux BTF loading** from `/sys/kernel/btf/vmlinux`, plus module BTF under
  `/sys/kernel/btf/*`.
- **A netstandard2.0-compatible slice** — the generator needs this parser and cannot
  reference a net10.0+ assembly. See [§6.6](#66-generator-engineering-constraints).
  Plan for this from the start; retrofitting it is painful.

**Built.** `Nbpf.Btf` implements the type graph above, targeting netstandard2.0 from the
outset so the slice never has to be retrofitted. Parsing is two-pass — decode records,
then resolve ids — because BTF ids may point forward. Void is modelled as a null
reference rather than a type entry, which is why `IBtfPtr.Pointee` and the qualifier
targets are nullable: `const void *` really does encode as PTR → CONST → void.
Sanitization and vmlinux BTF loading are in `Nbpf.Core`; module BTF is still outstanding.

### 4.4 Relocations

Must be applied in dependency order.

**0. BTF.** Before any of it, the object's `.BTF` is completed (`DATASEC` sizes from
the ELF sections, global offsets from the symbols) and, after CO-RE, loaded into the
kernel with `BPF_BTF_LOAD`, rewritten for what the kernel lacks (§4.3). A kernel that
refuses it gets the object without it, and `BpfObject.BtfError` says so. With it, maps
are created with their key and value type ids, and programs loaded with `.BTF.ext`'s
`func_info` and `line_info`, whose byte offsets in ELF sections are moved to instruction
indexes of the linked program.

**1. Maps.** `ld_imm64` with `src_reg == BPF_PSEUDO_MAP_FD (1)` — patch in the real fd.
`BPF_PSEUDO_MAP_VALUE (2)` is the global-variable case, where the second half of the
`imm64` carries the offset into the `.data`/`.rodata` array map.

**2. Global data.** `.rodata`, `.data`, `.bss` and each `.rodata.*`, `.data.*` and `.bss.*`
section (libbpf's rule; `.data.rel.ro` is read-only) become a single-entry
`BPF_MAP_TYPE_ARRAY`. Note that clang emits `BTF_KIND_DATASEC` records with a **size of
zero** in an unlinked `.o` — the real section size lives in the ELF section header, and
the loader is expected to patch it in. Size these maps from the ELF, never from BTF.
Populate `.rodata` from the ELF contents *after* applying the
user's config assignments, then `BPF_MAP_FREEZE` it so the verifier treats the values
as constants and prunes dead branches. **This is the mechanism behind
`probe.Config.MinUid = 1000`** — it is not a runtime lookup, it is a compile-time
constant from the verifier's point of view.

`.percpu` and `.percpu.*` sections become a single-entry `BPF_MAP_TYPE_PERCPU_ARRAY` that starts with the section's
bytes on every CPU (libbpf 1.8, Linux 7.3). On a kernel without it the map is not made, and a load from it is poisoned
in both slots, so that only a program that can reach one is refused.

**Relocations in data.** As libbpf 1.8, the only ones applied are pointers to functions in read-only data
(`R_BPF_64_ABS64` against a function of `.text`): a program that calls through a register (`callx`, Linux 7.4) gets the
static functions its data points to, and a frozen copy of the section holding their places in that program (0 for a
global function it does not otherwise call). Every other pointer in data is left as the compiler wrote it, by libbpf
too: an offset, not an address. One difference is deliberate: pointers in `__arena` variables (`.addr_space.1`) are
refused, where libbpf 1.8 loads the object and leaves them 0.

**3. Subprograms.** `BPF_PSEUDO_CALL` requires appending each referenced subprogram to
the calling program's instruction stream and rewriting relative offsets. Static
linking, essentially. A call between static functions of one section has no relocation,
only the distance, and is followed all the same. A function is appended where the first
call of it is reached, and its own calls are followed before its caller goes on, which is
libbpf's order: the two lay a program out the same way.

**4. CO-RE.** Driven by `.BTF.ext`'s `core_relo` records. Each relocation is a "spec" —
an access string like `0:1:2` against a local type — re-resolved against target vmlinux
BTF by structural name matching, then patched into the instruction immediate. What cannot be made right is poisoned
as libbpf poisons it (the invalid call the verifier refuses only where it is reachable): a missing field or enum value,
an access whose size cannot change, a value an ALU instruction's immediate cannot carry. Names are matched without
their `___flavour` suffix, cut at the last one, here and wherever else a program declares a kernel name of its own
(struct_ops, externs).

Implement in this order:

1. field byte offset — covers the overwhelming majority of real programs
2. field-exists
3. enum-value
4. type-size / type-id
5. bitfield extraction — last, it is the fiddliest

**5. Externs** (done, #46). `BPF_PSEUDO_BTF_ID` for kernel variables, `BPF_PSEUDO_KFUNC_CALL` for
kfuncs, the address for untyped symbols and a read-only map for `.kconfig`. A kfunc is found by its name without the last `___flavour` suffix, as libbpf
finds it. The `.kconfig` values are laid out in the map in libbpf's order, and the BTF is rewritten for the kernel as libbpf does it.

### 4.5 Feature probes

Kernels vary enormously. Build a probe module that answers ~25 questions by attempting
a tiny load and checking `errno`, cached per-process:

- ringbuf available?
- `bpf_link` available?
- TCX?
- `kprobe_multi`?
- `BTF_KIND_ENUM64` accepted?
- batch map ops?
- …

Every probe must have either a fallback path **or** a clear
`"your kernel is too old for X, minimum is Y"` error. A probe with neither is a bug.

**Built so far (phase 2):** `KernelFeatures.Running` (behind `IKernelFeatures`)
answers three generic questions, which cover most of the list above as
special cases:
- **Map type.** Create the smallest valid map of that type.
- **Program type.** Load `r0 = 0; exit` as that type.
- **Helper, per program type.** Load `call N; exit` and read the verifier log.
  The arguments are garbage, so the load usually fails; the helper is missing
  only if the verifier refuses it by id ("invalid func", "unknown func", or
  "program of this type cannot use helper", depending on kernel).

EPERM is never read as "unsupported": a probe that can't run says so. Nor is a
request the kernel gave no answer to (`EAGAIN` after the retries, `EINTR`,
`ENOMEM`): the probe throws and caches nothing. And a helper counts as present
only when the load succeeded or the verifier itself refused it, with its reason
in the log. libbpf's `libbpf_probe_bpf_helper` reads any failure whose log does
not name the helper as "supported"; nBPF differs here, because it keeps the
answer for the life of the process.

- **Errors.** Map creation and program load consult the probes only after an
  `EINVAL` or a verifier rejection. They turn it into
  `BpfFeatureUnsupportedException` with the feature's name and the release that
  introduced it, from a small catalog. CO-RE's poison call is excluded, so it
  stays a verifier error.
- **First fallback.** `bpf_probe_read_{kernel,user}[_str]` (5.5) are rewritten
  to `bpf_probe_read[_str]` on kernels that lack them, as libbpf does. This is
  what lets clang output written against current headers load on 5.4.
- **Tracing programs.** `TRACING` needs an attach target even to load, so it's probed
  as libbpf does: an fentry load aimed at BTF id 1, which is never a function. Only a
  kernel that has tracing programs gets far enough to say "attach_btf_id 1 is not a
  function". Their helpers still can't be probed without a real target.
- **BTF features.** Global functions, `FLOAT`, `DECL_TAG`, `TYPE_TAG` and `ENUM64` are
  each probed by loading the smallest BTF that uses it; the fallback is the rewrite of
  §4.3.
- **LSM and struct_ops.** Probed alike: an LSM load aimed at BTF id 1, and a
  struct_ops load and map creation that name no structure, which a kernel that has
  them answers with `ENOTSUPP`. The attach types newer than their program type
  (fmod_ret, iter, lsm_cgroup) are asked the way fentry is.
- **Batch map operations** (5.6). `LOOKUP_BATCH` is asked of no map, so the probe
  needs no privileges: a kernel with the command answers `EBADF`, one without it
  `EINVAL` (`HasMapBatchOperations`). Which map types have which command is the
  kernel's to say, with `ENOTSUPP`, at the first call (hash maps and arrays 5.6,
  per-CPU arrays and LPM tries 5.13, maps of maps 5.19; arrays have no delete or
  lookup-and-delete, LPM tries no lookup-and-delete). The fallback for both is the
  per-key commands, with the same results (§5.3).
- **Attach features.** `HasAttachFeature` answers for what attaching needs: `bpf_link`
  itself (`BPF_LINK_CREATE` on no program: `EBADF` where the command exists), TCX (a
  link on an interface there is none of: `ENODEV`), `kprobe_multi`, `uprobe_multi` and
  their session forms, netkit (as TCX), a perf-event link's cookie and `xdp.frags`. The attach code asks
  after an `EINVAL`, falls back where the feature is missing and there is another way,
  and otherwise throws `BpfFeatureUnsupportedException` with the release from the
  catalog. An `EINVAL` from a kernel that has TCX is reported as it is.
- **Gaps.** `EXT` needs the same treatment once built. Each probe lands with its consumer, so every probe ships with
  its fallback or error.

### 4.6 Attachment

| Target | Mechanism | Fallback |
|---|---|---|
| kprobe / uprobe / tracepoint | `BPF_LINK_CREATE` | `perf_event_open` + `PERF_EVENT_IOC_SET_BPF` |
| kprobe_multi | `BPF_LINK_CREATE` (5.18+) | individual kprobes |
| uprobe_multi | `BPF_LINK_CREATE` (6.6+) | individual uprobes |
| USDT | uprobe_multi link, or uprobes, with the argument specs in a map | — |
| fentry / fexit / fmod_ret / tp_btf / LSM | `BPF_RAW_TRACEPOINT_OPEN` after loading with `attach_btf_id` | — |
| raw tracepoint | `BPF_RAW_TRACEPOINT_OPEN` with the tracepoint's name | — |
| lsm_cgroup | `BPF_LINK_CREATE` on the cgroup | — |
| iter | `BPF_LINK_CREATE`, then `BPF_ITER_CREATE` for each read | — |
| perf_event | as kprobe, on events the caller describes | `PERF_EVENT_IOC_SET_BPF` |
| struct_ops | struct_ops map with `BPF_F_LINK` + `BPF_LINK_CREATE` (6.4+) | the map's update alone |
| XDP | `BPF_LINK_CREATE` | netlink `IFLA_XDP` |
| tc | TCX link (6.6+) | netlink `clsact` qdisc + filter |
| netkit | netkit link (6.7+) | — |
| cgroup | `BPF_LINK_CREATE` with cgroup dirfd | `BPF_PROG_ATTACH` |

The netlink fallbacks are the unpleasant part. Get an `AF_NETLINK` socket by
P/Invoking `socket()`. The plan was to wrap the fd in `new Socket(SafeSocketHandle)` so
.NET handles async I/O. `RtNetlink` uses plain `send`/`recv` P/Invokes instead: each
request is synchronous, a message and its ack (plus, for tc, the kernel's echo of the
created filter), so there is no async I/O to gain.

Two choices kept for both XDP and tc:

- The message encoders and the reply parsers are pure functions, tested byte for byte
  with no socket. Messages are built with a small `NetlinkMessageBuilder`: a family
  header, attributes, and nested attributes, all 4-byte aligned.
- The socket asks for `NETLINK_EXT_ACK`, so errors carry the kernel's own reason
  ("XDP program already attached") and not just an errno.

The tc/clsact messages were planned as the fiddliest part. Built this way they weren't:
the byte-exact tests caught the layout before any kernel saw it.

XDP attach details, as built:

- **Mechanism.** `Auto` tries `BPF_LINK_CREATE` and falls back to netlink only on
  `EINVAL`, which is how 5.4–5.8 answer an XDP link. The interface index is checked
  first, so that `EINVAL` can't mean a bad index. Callers can force either mechanism.
- **Not replacing other programs.** Netlink attaches with `XDP_FLAGS_UPDATE_IF_NOEXIST`,
  so neither mechanism replaces a program it didn't attach. A netlink detach names its own
  program (`XDP_FLAGS_REPLACE` with `IFLA_XDP_EXPECTED_FD`, 5.7+), so it leaves another's
  alone. 5.4–5.6 reject the flag, and there nBPF compares program ids and then detaches,
  which leaves a small window between the check and the detach.
- **Lifetime.** A link attachment is finalized like any other handle, so one that
  becomes unreachable detaches. A netlink attachment detaches only on `Dispose`.

Tracepoint attach details, as built:

- **The event.** The tracepoint id comes from tracefs
  (`events/<category>/<name>/id`, under `/sys/kernel/tracing` or
  `/sys/kernel/debug/tracing`). nBPF reads tracefs but never mounts it. A perf event
  is opened on it with pid -1 and cpu 0, as libbpf does: for a BPF tracepoint, that
  one event runs the program on every CPU.
- **Mechanism.** The program goes on the event through a `BPF_PERF_EVENT` link
  where it exists (5.15+); `Auto` falls back to `PERF_EVENT_IOC_SET_BPF` plus
  `ENABLE` on `EINVAL`. Unlike XDP, both are owned by file descriptors, so either
  way the program detaches when the process exits.
- **The section name picks the tracepoint.** `AttachTracepoint()` reads it from
  `SEC("tracepoint/<category>/<name>")` (or `tp/`), as libbpf's auto-attach does,
  so `BpfProgram` keeps its section name.
- **kprobes share all of this.** Only how the event is opened differs: through the
  kprobe perf PMU (4.17+), with `config1` pointing at the function name, `config2`
  holding the offset, and the PMU's `retprobe` format bit set for a kretprobe. That
  needs the 72-byte `perf_event_attr` (`PERF_ATTR_SIZE_VER1`). The legacy route of
  writing probes into tracefs's `kprobe_events` is not built: every kernel nBPF
  targets has the PMU, and PMU probes vanish with their fd instead of outliving a
  crashed process.
- **So do uprobes,** through the uprobe PMU, with `config1` pointing at the binary's
  path and `config2` holding a file offset. A function name becomes that offset
  through a small ELF symbol resolver in Nbpf.Core (`st_value − sh_addr + sh_offset`
  from `.symtab`, else `.dynsym`), as libbpf computes it. Nbpf.Elf stays a BPF-object
  reader. An optional process id limits the probe to one process (perf's pid, with
  cpu -1).
- **Which file.** For uprobes and USDT probes alike, from a section or from a call, a binary named without a slash is
  searched for as libbpf searches (`LD_LIBRARY_PATH` and the library directories for `*.so` and `*.so.*`, else `PATH`,
  `/usr/bin` and `/usr/sbin`), not looked up in the current directory.
- **Testing in containers.** Tests can't filter on the caller's thread id:
  `bpf_get_current_pid_tgid()` reports root-namespace ids, the test sees its
  container's, and the namespace-aware helper is 5.7+. They filter on a syscall
  argument instead. Each test class that counts system-wide calls uses its own
  magic value, because xunit runs the classes in parallel.

fentry/fexit details, as built:

- **The target is fixed at load time.** `expected_attach_type` (`BPF_TRACE_FENTRY`
  or `FEXIT`) and `attach_btf_id`, the function's `FUNC` id in the running kernel's
  BTF, go into `BPF_PROG_LOAD`. So `BpfObject.Load` reads them from
  `SEC("fentry/<fn>")` or `SEC("fexit/<fn>")`. The id always comes from the running
  kernel, even when CO-RE resolves against another kernel's BTF; kernel BTF is
  parsed at most once per load and shared with CO-RE.
- **Attaching.** The plan was `BPF_LINK_CREATE` with `BPF_RAW_TRACEPOINT_OPEN` as the
  fallback. As built there is only `BPF_RAW_TRACEPOINT_OPEN` with a null name, as
  libbpf uses: it exists wherever fentry does (5.5+) and returns a link fd (since
  5.7). `BPF_LINK_CREATE` for tracing would only add cookies.
- **No fallback before 5.5.** On a kernel without fentry the load fails with
  "BPF_PROG_TYPE_TRACING, 5.5". The `TRACING` probe (§4.5) is checked *before* the
  function is looked up in kernel BTF. The first 5.4 CI run showed why: there the
  target may be missing from BTF too (`bpf_fentry_test1` arrived with fentry), and
  "no such function" hid the real cause.
- **Testing.** The kernel's `bpf_fentry_test1` exists for exactly this:
  `BPF_PROG_TEST_RUN` of a tracing program calls it, so tests trigger the traced
  function on demand and count exactly, and the name is the same on every
  architecture.

The other tracing and interface types, as built:

- **Programs on programs.** freplace programs, and fentry and fexit on a BPF
  program, take their target from `BpfLoadOptions.AttachTargets`
  (libbpf's `set_attach_target`): the load names the target program's fd and the
  function's id in that program's BTF, which the loader reads back from the kernel
  (`BPF_BTF_GET_FD_BY_ID`). freplace attaches by `BPF_LINK_CREATE` with the target
  (5.10+), else `BPF_RAW_TRACEPOINT_OPEN`, which fentry and fexit always use: the
  kernel retargets only freplace. The kernel compares signatures for freplace
  alone, so for a C# fentry or fexit the compiler records the declared parameters
  in a decl tag, and the loader compares them.
- **Load-time targets.** As for fentry, the section names what the program is for,
  and the loader finds it in the running kernel's BTF as libbpf does: a tracepoint
  by the typedef `btf_trace_<name>`, a hook by `bpf_lsm_<hook>`, an iterator by
  `bpf_iter_<target>`.
- **LSM that never runs.** A kernel without `bpf` among its active LSMs loads and
  attaches LSM programs and never calls them, so attaching reads
  `/sys/kernel/security/lsm` first.
- **Iterator parameters.** An older kernel ignores the members of
  `bpf_iter_link_info` it does not know and walks everything, so the loader checks
  the kernel's BTF for the member before asking for one task.
- **struct_ops.** The object is clang's and libbpf's: a variable of the structure in
  `.struct_ops` or `.struct_ops.link`, whose function members are relocations to the
  programs. The loader matches members by name with the kernel's
  `bpf_struct_ops_<structure>` value type, loads each program for its member (the
  structure's BTF id and the member's index), and at attach writes the program fds
  and data members into a map created with the object's BTF. Nothing is special to
  one structure. Structures of kernel modules wait on module BTF (phase 8). A link
  is used where there is one, so that a crashed process leaves nothing registered.

tc attach details, as built:

- **Mechanism.** `Auto` tries a TCX link (`BPF_TCX_INGRESS`/`EGRESS`) and falls back on
  `EINVAL` to netlink. Netlink first adds a `clsact` qdisc (`RTM_NEWQDISC`, handle
  `ffff:`, parent `TC_H_CLSACT`); an existing one (`EEXIST`) is fine. Then it adds a
  `cls_bpf` filter in direct-action mode (`RTM_NEWTFILTER`, parent `ffff:fff2` or
  `ffff:fff3`, protocol `ETH_P_ALL`).
- **Finding the filter again.** Handle and priority are left 0, so the kernel picks
  free ones and never collides with filters others added. `NLM_F_ECHO` makes it send
  the created filter back, and `RTM_DELTFILTER` later deletes exactly that one.
- **Lifetime.** Like netlink XDP, a cls_bpf filter outlives the process. The `clsact`
  qdisc is never removed, since other filters may hang off it.
- **Testing.** Grafting a `clsact` qdisc deactivates the device for an RCU grace
  period: `qdisc_graft()` swaps its transmit queue for `noop_qdisc`, which drops
  everything. On `lo` that loses any datagram another test sends right then (CI
  caught it once, as a cgroup sendmsg4 redirect that never arrived). So the tc
  attach tests run in their own xunit collection with parallelization disabled.
- **Verdicts.** `TC_ACT_OK` (0) and `TC_ACT_SHOT` (2) mean `TCX_PASS` and `TCX_DROP`
  under TCX, so one program serves both mechanisms.
- **Order.** A TCX link takes a place among the hook's programs (`BpfAttachOrder`: first,
  last, before or after a program or link, by object or id) and may require the hook's
  revision (`BPF_F_BEFORE`, `BPF_F_AFTER`, `BPF_F_ID`, `BPF_F_LINK`,
  `expected_revision`). A netlink filter has a priority the kernel picks and no such
  order, so asking for one there is refused.

netkit attach, as built:

- A netkit program is a tc (`SchedCls`) program on one end of a netkit pair (6.7,
  `CONFIG_NETKIT`), loaded from a `netkit/primary` or `netkit/peer` section with that
  expected attach type, or written in C# with `[Netkit]`. `AttachNetkit` creates a
  `BPF_LINK_TYPE_NETKIT` link through the pair's primary device (the kernel takes both
  ends there), ordered as TCX links are; it updates, pins and detaches like any link. The
  link's information gives the device of the end the program is on, not the primary's.
  There is no older mechanism to fall back to: an older kernel gets
  `BpfFeatureUnsupportedException` naming 6.7.

cgroup attach details, as built:

- **Mechanism.** `Auto` tries `BPF_LINK_CREATE` on the cgroup directory's fd and
  falls back to `BPF_PROG_ATTACH` on `EINVAL`, which is how 5.4–5.6 answer. The
  fallback uses `BPF_F_ALLOW_MULTI`, so it neither replaces nor is blocked by
  other tools' programs, systemd's among them.
- **Lifetime.** As with netlink XDP, a `BPF_PROG_ATTACH` attachment belongs to the
  cgroup and outlives the process. Detaching it needs `BPF_PROG_DETACH` with the
  program's fd, because more than one program may be attached, so the attachment
  holds a reference on the program's handle until it's disposed.
- **Duplicates.** The same program may ride two links on one cgroup;
  `BPF_PROG_ATTACH` refuses it the second time with `EINVAL`, not `EEXIST`.
- **Testing.** A socket belongs to the cgroup of the process that created it, for
  life. So tests create a throwaway child cgroup, move the test process in just
  long enough to create one socket, and move it back. Sockets created elsewhere
  are the control. Moving the process moves all its threads, so every test that
  does it runs in one xunit collection, one test at a time. Programs attached
  in tests act only on things nothing else in the suite does (their own ports,
  `/dev/full`, `kernel.domainname`), because tests in other collections can
  still create sockets while the process is inside a test cgroup.
- **Hooks and program types.** `CgroupAttachType` lists the hooks. Of those 5.4 has,
  each takes one program type: cgroup_skb (ingress, egress), cgroup_sock
  (sock_create, post_bind4/6), cgroup_sock_addr (bind, connect, sendmsg, recvmsg,
  v4 and v6), cgroup_device and cgroup_sysctl. All of them share the attach
  code above. One kernel difference the tests ran into: when post_bind denies a
  bind, 5.4 leaves the port held by the denied socket until that socket closes,
  while newer kernels release it immediately.
- **Expected attach type.** A cgroup program is loaded with its hook as
  `expected_attach_type`, taken from its section name (libbpf's spellings,
  e.g. `cgroup/connect4`) or given to `BpfProgram.LoadCgroup`.
  cgroup_sock_addr programs don't load without it. cgroup_sock and
  cgroup_sock_addr programs attach only at the hook they were loaded for, so
  `AttachCgroup` refuses any other hook before the kernel would answer
  `EINVAL`. The sock_addr feature probe loads with `connect4` for the same
  reason.
- **Newer hooks and sockopt.** sock_release (5.9), getpeername and getsockname (5.8),
  the unix sock_addr hooks (6.7) and cgroup_sockopt's two attach through the same code.
  A kernel without one refuses the load, and the loader then loads a trivial program at
  the hook to say which release it needs. sock_ops attaches the same way.

Sockets, tunnels and netfilter, as built:

- **One method per kind of target** (`AttachSockMap`, `AttachSocket`, `AttachSkLookup`, `AttachFlowDissector`, `AttachNetfilter`, `AttachLwtRoute`,
  `AttachLirc`), each giving a `BpfAttachment`. Where the kernel has a bpf_link for the target it is used, with `BPF_PROG_ATTACH` as the fallback
  where there is one (sockmap, flow dissector); socket programs are socket options.
- **The older mechanisms are not exclusive**, and nBPF does not pretend they are. `BPF_PROG_ATTACH` on a sockmap replaces the program there, as
  `SO_ATTACH_BPF` and `SO_ATTACH_REUSEPORT_EBPF` do on a socket; detaching names the program where the kernel honours it (a flow dissector and a
  sockmap from 5.8, lirc), and removes whatever is there where it cannot (the same two before 5.8, and sockets on every kernel). The XML docs of
  `TargetAttachment` and `SocketAttachment` say so.
- **A lightweight tunnel program is part of a route**, so attaching it adds one (netlink `RTM_NEWROUTE` with `NLM_F_EXCL`, so no route of anyone
  else's is replaced) and disposing removes it. One route takes up to one program for each of `lwt_in`, `lwt_out` and `lwt_xmit`, given in one call.
  Each attachment names its programs uniquely, and only a route that still carries the names is removed: the kernel compares them when it removes an
  IPv4 route (`bpf_encap_cmp`), and ignores them for IPv6, whose route is therefore read back first.
- **The numbers are generated** from the pinned UAPI headers (`eng/gen-net-constants.cs`), not copied.

kprobe_multi and uprobe_multi, as built:

- **One attachment, two mechanisms** (`MultiProbeMechanism`). A link where the kernel
  has it (`kprobe_multi` 5.18 with `CONFIG_FPROBE`, `uprobe_multi` 6.6), otherwise a
  kprobe or uprobe for each function; the caller sees the same attachment.
- **Loading decides.** A multi link takes only a program loaded with
  `BPF_TRACE_KPROBE_MULTI` or `BPF_TRACE_UPROBE_MULTI`, and such a program can be put
  on a perf event no more. So the loader sets the attach type for `.multi` sections only
  where the feature probe says the link exists.
- **Patterns** are resolved in user space, a binary's against its ELF symbol tables and
  kernel functions as libbpf resolves them: against tracefs's
  `available_filter_functions_addrs` (6.5), or before it the symbols of `/proc/kallsyms`
  whose names `available_filter_functions` lists. A kprobe_multi link for a pattern is
  given the addresses, since the kernel does not find every listed name again by name
  (two functions of one name, module symbols) and one miss fails the whole link. A list
  of names the caller gives stays names, and so does a pattern where the addresses are
  hidden (`kptr_restrict`) or there is no tracefs. The per-function fallback uses names
  too, and a uprobe_multi link file offsets.
- **Sessions** (`kprobe.session`, `uprobe.session`) are one link, never a probe each. A
  program opened from a pin does not say that it is one (neither `bpf_prog_info` nor
  fdinfo has the expected attach type), so the loader asks the kernel for a session
  link on a function or file that does not exist, which only a session program gets
  past the attach type check.

USDT, as built:

- **The loader does what libbpf's `usdt.c` does:** read `.note.stapsdt`, correct the
  addresses for prelinking, parse the argument specs of the architecture, take the
  registers' offsets from the kernel's BTF, and write `struct __bpf_usdt_spec` values
  into `__bpf_usdt_specs`. The map layout is libbpf's, so C objects built with
  `usdt.bpf.h` and C# `[Usdt]` programs are served by the same code.
- **Two layouts of the spec, told apart by size.** Up to libbpf 1.6 an argument spec is
  16 bytes and the map's value 208. libbpf 1.7 made the argument type a bit-field to add
  an indexed argument's index register and scale, which moved what follows: 24 bytes and
  304. The loader reads the value size of the object's map and writes the one it finds,
  so objects built against the `usdt.bpf.h` of libbpf 0.8 to 1.6 and of 1.7 and newer
  both load; any other size is refused. C# `[Usdt]` programs use 1.7's. The older
  layout has nowhere for an index register: such an argument is written with its type
  alone, for which that header's `bpf_usdt_arg` answers `-EINVAL`, and the probe's other
  arguments are read.
- **Spec ids** travel as the attach cookie (5.15), or before it by probe address
  (`__bpf_usdt_ip_to_spec_id`). The program's own USDT cookie is in the spec.
  Which of the two is a probe (the helper, and a perf-event link that takes a cookie),
  as libbpf's `FEAT_BPF_COOKIE` is, and `LINUX_HAS_BPF_COOKIE` is given the same answer:
  a kernel below 5.15 with cookies backported uses them.
- **libbpf's linkage rule.** `usdt.bpf.h`'s functions are global and `__hidden`, and
  the verifier would check a global function without knowing its caller. The loader
  marks hidden and internal global functions static in the BTF, as libbpf does.

Replacing an attached program, as built:

- `BpfAttachment.Update` and `BpfLink.Update`. A link uses `BPF_LINK_UPDATE` (5.7);
  cgroup without a link `BPF_F_REPLACE` (5.6), XDP netlink `XDP_FLAGS_REPLACE` with the
  expected fd (5.7), tc netlink `NLM_F_REPLACE` on the filter's handle and priority.
  Where the older kernel has no atomic form, the new program is in before the old one
  is out. Perf-event, tracing and probe attachments refuse.

Listing what the kernel holds, as built:

- **By id.** `BPF_{PROG,MAP,BTF,LINK}_GET_NEXT_ID` and the matching `GET_FD_BY_ID`
  (CAP_SYS_ADMIN, links from 5.8, BTF from 5.4) behind `List`, `ListIds` and `OpenById`
  on `BpfProgram`, `BpfObjectMap`, `BpfLink` and `BpfBtfInfo`. `List` leaves out an
  object freed between the two calls.
- **What each is** comes from `BPF_OBJ_GET_INFO_BY_FD`. A link's is a record of its kind
  (`BpfCgroupLinkInfo`, `BpfPerfEventLinkInfo` and the rest) with where it is attached:
  the interface and attach type of XDP, TCX and netkit links, the cgroup, namespace,
  map or function of the others. Names and lists come with a second request, no longer
  than the first says the kernel's structure is, since a pointer past that is refused.
- **The layouts are generated** from the pinned kernel BTF (`eng/gen-bpf-uapi.cs`), as
  the attach types and commands of bpf(2) are.

Asking what is attached, as built:

- **`BpfQuery`** is `BPF_PROG_QUERY` (CAP_NET_ADMIN), every target the kernel serves:
  cgroup hooks, attached or effective (4.15); lirc devices (4.18); a network
  namespace's flow dissector (5.0) and sk_lookup programs (5.9); the parts of a
  sockmap (5.18); TCX (6.6) and netkit (6.7). The answer has the programs in the order
  they run, the hook's flags and its revision (which a TCX hook loses with its last
  program), and link ids for TCX and netkit, the
  only hooks the kernel gives them for.
- **`InterfaceAttachments.Query`** is everything on one interface: for ingress and
  egress the TCX programs and the `cls_bpf` filters of a netlink dump
  (`RTM_GETTFILTER`; a plain `ingress` qdisc has no egress hook, which the qdisc dump
  tells), XDP's program ids per mode from the link's netlink attributes, and both ends
  of a netkit pair. A netkit pair is asked through its primary device, so a peer whose
  primary is in another namespace has no answer.

**Multi-buffer XDP** is a load flag: `BPF_F_XDP_HAS_FRAGS` for `xdp.frags` sections
(5.18), refused by name on older kernels, since the program would load as a different
thing without it.

**Prefer `bpf_link` everywhere it exists.** Links are refcounted and auto-detach on
process death, which eliminates an entire class of "my program is stuck attached after
a crash" support tickets. Where a program is meant to stay, the link is pinned (§9).

---

## 5. C ↔ C# communication

### 5.1 Structs: generated from BTF, never hand-written

Hand-written `[StructLayout]` mirrors of C structs are a permanent source of silent
corruption. BTF carries exact member byte offsets, sizes, and bitfield metadata, so
generate `LayoutKind.Explicit` with `[FieldOffset]` taken straight from BTF. Padding
and alignment mismatches become structurally impossible.

Mapping rules:

| C | C# |
|---|---|
| `char comm[16]` | `[InlineArray(16)] struct CommBuffer` + `ReadOnlySpan<byte>` accessor + NUL-stopping `ToString()` |
| bitfields | private backing integer + generated mask/shift properties |
| `enum` | C# enum with the correct underlying type |
| kernel pointer | `KPtr<T>` — a wrapper over `ulong`, deliberately not dereferenceable |
| nested struct | nested generated struct, same rules recursively |

**Emit a hash of the source BTF into the generated type and verify it at load time**,
so a stale pre-built `.bpf.o` fails loudly instead of misparsing.

### 5.2 Ring buffer

Consuming `BPF_MAP_TYPE_RINGBUF` means mmapping the consumer page RW and the producer
page + data area RO, with **the data area mapped twice** to make wraparound contiguous,
then `epoll` on the map fd.

Expose two APIs over the same machinery:

```csharp
// Ergonomic: copies out, takes a record from the ring only as the caller pulls it, cancellable
IAsyncEnumerable<TEvent> ReadAllAsync(CancellationToken ct);

// Zero-copy: ref points directly into mapped memory
delegate void RingBufferHandler<T>(scoped ref readonly T record) where T : unmanaged;
void Consume(RingBufferHandler<TEvent> handler, CancellationToken ct);
```

The `scoped` keyword is doing real work in the second signature — it makes it a
*compile error* for a handler to stash the ref beyond the callback, which is exactly the
lifetime bug this API would otherwise invite.

**Run the epoll loop on a dedicated thread**, not a thread-pool thread. A pool thread
blocked in `epoll_wait` is a pool thread you have stolen. `ReadAllAsync` takes records on the
caller's thread while there are any and uses such a thread only to wait. Add an `eventfd` to the epoll
set for prompt cancellation. `Dispose` never blocks: whoever is inside the ring releases it on leaving.

Ship a **perf-buffer implementation** too (per-CPU mmap'd rings) for pre-5.8 kernels,
behind the same interface. **Built** as `BpfPerfBuffer<TEvent>` (`Poll`, `Consume`, `ReadAllAsync`, and a count of
what was lost); its records say which CPU wrote them and may be longer than `TEvent`, so its handler has those two
extra arguments.

### 5.3 Maps

```csharp
public sealed class BpfMap<TKey, TValue>
    where TKey : unmanaged where TValue : unmanaged
{
    public bool TryGetValue(in TKey key, out TValue value);
    public TValue this[in TKey key] { get; set; }
    public void Update(in TKey key, in TValue value, MapUpdateFlags flags);
    public bool Delete(in TKey key);
    public IEnumerable<KeyValuePair<TKey, TValue>> Enumerate();   // GET_NEXT_KEY

    // BPF_MAP_*_BATCH, or the same one key at a time
    public int LookupBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values);
    public int LookupAndDeleteBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values);
    public void UpdateBatch(ReadOnlySpan<TKey> keys, ReadOnlySpan<TValue> values, MapUpdateFlags flags);
    public int DeleteBatch(ReadOnlySpan<TKey> keys);
    public List<KeyValuePair<TKey, TValue>> ReadAll();
    public List<KeyValuePair<TKey, TValue>> ReadAndClear();
    public void UpdateMany(IEnumerable<KeyValuePair<TKey, TValue>> entries, MapUpdateFlags flags);
    public int DeleteMany(IEnumerable<TKey> keys);
}
```

Validate `sizeof(TValue)` against the map's actual `value_size` on construction.

**Per-CPU maps get their own type.** The value is really an array of `nr_cpus` entries,
each padded to 8 bytes, and every eBPF binding that papers over this produces confused
users:

```csharp
public sealed class PerCpuMap<TKey, TValue> // returns ReadOnlySpan<TValue>
{
    public ReadOnlySpan<TValue> this[in TKey key] { get; }
    public TValue Sum(in TKey key);
    public TAcc Aggregate<TAcc>(in TKey key, TAcc seed, Func<TAcc, TValue, TAcc> f);
}
```

**The other map types** each have their own view (`BpfObjectMap.As…`), with the operations the kernel gives that
type from user space and nothing else: a device map takes an interface and a program, a storage map a descriptor of
what the value belongs to, a map of maps another map. **Built.**

**Batch ops matter more than they look.** Iterating a 100k-entry map one `GET_NEXT_KEY`
at a time is two syscalls per entry. **Built** for `BpfMap`, `BpfPerCpuMap` (the copies of
all elements in one span, `CpuCount` for each) and `BpfMapOfMaps` (ids out, maps in); the
other map types have no batch commands in any supported kernel. The contract is the
kernel's, with these choices:
- A read's position is an opaque `BpfBatchCursor`. A hash map's is a bucket number (4
  bytes, whatever the keys are), any other map's a key, and `ENOENT` ends the read with a
  last partial count.
- A hash bucket with more elements than the buffer is `ENOSPC`: the span forms say so and
  lose nothing, and `ReadAll` and `ReadAndClear` grow the buffer and go on.
- A failed update or delete says how many elements were done before the one refused
  (`BpfException.ElementsDone`). Deleting skips keys that are not there.
- The batch update takes no `BPF_NOEXIST` or `BPF_EXIST`, so those go one at a time.
- Older kernels end an array-of-maps lookup with `EINTR` at an empty slot; the rest is
  then read key by key.
- Nothing is atomic. On the per-key path, lookup-and-delete is a lookup and then a delete.

---

## 6. Design-time: the type-provider surfaces

### 6.0 Why this framing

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
| Assembly TFM | Normal | **Must** target netstandard2.0 |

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
[§11.1](#111-parallel-track-compiling-c-to-bpf) changes that: they read kernel
structs through P3's generated types, which is why P3 moved up to phase 5.)

### 6.1 P1 — Skeleton from `.bpf.o`

**Input:** the compiled object's BTF, via `AdditionalFiles`.
**Output:** the partial class, config struct, program handles, map wrappers, event
structs with `[FieldOffset]` from BTF.

This is the backbone. MSBuild item metadata is the static-parameter analogue:

```xml
<BpfProgram Include="probes/execsnoop.bpf.c"
            ClassName="ExecSnoop"
            Kernel="btf/6.8-generic.btf" />
```

### 6.2 P2 — The attach surface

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

### 6.3 P3 — Kernel types: all of them, trimmed from output

`Vmlinux.TaskStruct`, `Vmlinux.XdpMd`, `Vmlinux.SkBuff`.

**The rule: everything is there, and nothing unused ships.** A user never copies a struct, an enum
or a flag out of a kernel header. Generated code carries the kernel's documentation comments where
the source has them, and an SPDX license line. A compiled `.bpf.o` holds only the BTF of the types
its program touched, as clang's output does, and a host binary holds only the types its code names.

**Names are PascalCase, always,** whatever the kernel calls them. The rule is mechanical so nobody has
to guess a name: split on underscores and on lower-to-upper changes, drop leading underscores, upper-case
the first letter of each part, keep an all-caps acronym of two or three letters (`Ip`, `Tcp`) as written in
the kernel's lower case (`tcp_sock` is `TcpSock`). Enum members drop the prefix they all share, as
`XdpAction.Pass` already does for `XDP_PASS`. **The generator never invents a name and never numbers one.** Where the
rule gives two kernel names the same spelling (`sk_buff` and `__sk_buff`), or gives none (a name that starts with a digit),
it stops and says which, and the fix is a line in `eng/vmlinux/names.txt` that says what tells them apart (`__sk_buff` is
`UapiSkBuff`, a leading underscore elsewhere is a `Raw` prefix, `bpf_iter__task` is `BpfIterTaskCtx`). The generated
attribute still carries the real kernel name, which is what relocations and BTF matching use. Helpers were already PascalCase.

Two groups, handled differently because their sizes differ by three orders of magnitude:

- **The UAPI surface** (context structs such as `xdp_md` and `__sk_buff`, enums, flags like
  `BPF_F_*`, program, map and attach type ids, helper signatures). It is small and stable, comes
  from the pinned `bpf.h` and the other UAPI headers, and ships in the main package. The headers'
  own comments become the XML docs, which is what IntelliSense then shows.
- **Kernel-internal types** (the roughly 100k types in vmlinux BTF). They come from the pinned BTF.
  Following a pointer to one goes through `KPtr<T>`'s accessors
  ([COMPILER.md, decision 9](COMPILER.md#kernel-pointers-decision-9)), so a type costs one near-empty
  marker plus one extension member per field. Each structure is also laid out in C#, in `Nbpf.Kernel.Structs`, with the
  BTF's size and offsets, for code that holds the bytes: a packet header read in place or copied out, or a copy on the host
  ([COMPILER.md, "Packet headers, raw pointers and packet bounds"](COMPILER.md#packet-headers-raw-pointers-and-packet-bounds)). BTF
  carries names and types but no comments, so these fields have no documentation beyond their kernel name and offset unless
  a later step reads the kernel source for kernel-doc text.

**Structures a program hands a helper** are of the UAPI surface, not the internal types, and are laid out from `bpf.h` by
`eng/gen-helpers.cs` (`HelperStructs.g.cs`, in `Nbpf.Kernel.Structs` of the core, with the header's comments; `eng/gen-vmlinux.cs` leaves them to it).
The rule that picks them, applied to every helper of the table: **the newest `bpf.h` defines the structure, a helper takes it by pointer as memory,
and no helper says it is anything else.** A context or a socket is the kernel's memory; a spin lock, a timer and a dynptr are objects with types of
their own in `Nbpf.Kernel`; the structures the maps' members take (`BpfPerfEventValue`) are declared there already. What is left today is
`bpf_fib_lookup`, `bpf_pidns_info`, `bpf_redir_neigh`, `bpf_sock_tuple`, `bpf_tunnel_key`, `bpf_xfrm_state` and `btf_ptr`. Their `Bpf.*` stubs stay
generic (`in T`, `ref T`), so they take the generated type and a program's own layout alike.

**A structure that grew** is why each of those stubs also has an overload with a `size`, C's `bpf_skb_set_tunnel_key(skb, &key, size, flags)`. A
helper refuses a size its kernel does not know, so a program built with today's whole type passes an older kernel the size the structure had then,
which the generator records from every release's header as `SizeFromLinux<x>_<y>` constants (`bpf_tunnel_key` is 28 bytes before Linux 5.19 and 44
from it; `net/core/filter.c` of every supported series takes both, the older ones only the first). The compiler refuses a constant size beyond the
type. A constant size larger than the structure was on the target kernel, as the plain overload passes of a structure that has grown since, is a
warning (NBPF5004, from the same history); the verifier checks a size the compiler cannot see. The others have had one size.

**How the internal types ship** (decided): everything, pre-generated, split into packages named for what is in them. The core,
`Nbpf.Kernel.Types`, has the marker type of every structure (`Vmlinux.TaskStruct`, so a pointer to any of them can be named) and the
accessors of a curated list (`eng/vmlinux/roots.txt`: `task_struct` and what it embeds, `sk_buff`, the packet headers and the
`BPF_PROG_TEST_RUN` contexts that `Nbpf.Testing` reads and writes). The rest of the accessors are in
`Nbpf.Kernel.Types.Net`, `.Fs`, `.Mm`, `.Sched`, `.Block`, `.Trace`, `.Bpf`, `.Security`, `.Drivers`, `.Virt`, `.Arch`, and `.Misc` for what the map does not know, so a project references only the packages whose structures it reads. BTF says nothing of subsystems, so which
package a structure is in is a guess from the first word of its name, in `eng/vmlinux/groups.txt`, kept by hand; `dotnet run eng/gen-vmlinux.cs --
--where <struct>` says where one is. The packages are generated at build time from the pinned BTF (`eng/build-kernel-types.sh`), so the repository
holds no more than the core's source, and the core's accessors are what the compiler's tests read. The demand-driven alternative this section used to
describe (a scan for `Vmlinux.*`, generating the closure with pointer fields cut off) is not needed: compiling everything is cheap, as measured below.

**Measured** on the pinned BTF, Ubuntu 26.04's Linux 7.0.0-48-generic for x86_64 (`eng/fetch-ubuntu-btf.sh`; 11,861 structures and unions, a 7.0 MiB BTF):
the core, `Nbpf.Kernel.Types`, is 0.6 MiB (a marker type for every structure and 394 accessors for the curated ones; 566 accessors today), and the other accessors are 12
packages totalling 15.4 MiB, the largest `Misc` (4,933 structures, 27,281 accessors, 5.9 MiB) and `Drivers` (2.8 MiB), built one after another in about a minute.
BTF names no source file or subsystem, so which package a structure is in is a guess from the first word of its name, and `Misc` is where the guesses give out.
(The first measurement, on a 7,515-structure minimal-config BTF, was 10.5 MiB in one assembly in 11.5 s with a peak of 1.7 GB; that is the figure the next
paragraph is about.)

**With the value types** (issue #41), a layout for every structure, as measured on the same BTF: the 12 group packages grew from 15.8 to 17.8 MB and the core is
1.3 MB, and building the groups one after another went from 54 s to 75 s. A structure that one package's structure embeds by value is in the core, so no package
needs another.

**What the first attempt cost, and why.** Put in one class (`Vmlinux`) the same accessors took about 2.5 minutes and, in the shared compiler server
(`VBCSCompiler`), around 10 GB, which is more than a small development machine has. The implementation of an extension member is a static method of the
class that holds the block, so one class meant thousands of overloads of `get_Pid`, `get_Next` and the like, and the compiler's duplicate-member
checks grow with the square of the overloads of one name: 21,594 accessors took 44 s and 3,600 structures of them 1.6 GB, against 5.8 s and 1.1 GB
once each structure's accessors were a static class of its own (`TaskStructAccessors`). That is what the generator does now, and the whole kernel compiles
with no errors, which also checks the generator's output for every structure. XML doc comments were not the cost (the same peak without them). The marker
types stay nested in `Vmlinux`. If you see a compiler server holding many GB, it is a long-lived shared one that has compiled something large:
`dotnet build-server shutdown` frees it, and a build with `-p:UseSharedCompilation=false` does not leave one behind.

**What is still open:** the list of structures in the core (`roots.txt`) grows by need. (The pinned BTF is a distro kernel's, so the sizes above are
measured, not estimated.)

For the value structs host code can copy, `LayoutKind.Explicit` with `[FieldOffset]` taken from BTF
([§5.1](#51-structs-generated-from-btf-never-hand-written)) still applies, and the pointer-cut rule
keeps their closure small.

**Compiled C# programs use these types too** ([§11.1](#111-parallel-track-compiling-c-to-bpf)),
which is why P3 is phase 5. Inside a BPF program a kernel pointer must be followable (a
CO-RE-relocated load, or a direct load from a BTF pointer in fentry), while `KPtr<T>` is
deliberately not dereferenceable and a `ref struct` can't be pointed to. That is settled
([COMPILER.md, decision 9](COMPILER.md#kernel-pointers-decision-9)): `KPtr<T>` stays a read-only
handle, fields are read through generated accessors that the compiler lowers to CO-RE loads, and the
generated `T` is a value struct emitted only when host code asks for a copy.

### 6.4 P4 — The verifier as a design-time oracle

The real payoff of thinking in type-provider terms. F# providers connect to a live
*database* at design time; the eBPF analogue is connecting to a live **kernel**.

Ship a Roslyn **analyzer** (not a generator) that:

1. loads each program with a scratch fd
2. reads the verifier log
3. uses BTF `line_info` to map rejections back to source lines
4. surfaces them as squiggles — **in the `.bpf.c` file, in the IDE, before
   `dotnet build` is ever run**

Nothing in any eBPF ecosystem does this today. Verifier rejection is the single worst
part of writing eBPF, and it currently happens at the latest possible moment.

**Friction to be honest about:** it needs `CAP_BPF` and a Linux kernel. Design it as an
out-of-process helper spoken to over a Unix socket, so a developer on Windows or macOS
points it at a VM or container and gets the same experience.

Off by default. Opt in via `<NbpfDesignTimeVerify>true</NbpfDesignTimeVerify>`.

### 6.5 The design-time connection problem

Type providers taught the ecosystem this lesson the hard way: a provider pointed at a
live database gives a delightful demo and a broken CI pipeline, because the schema is
not in source control.

Same trap here, and P2/P3 walk straight into it. So this is promoted from a build
detail to an architectural invariant:

> ### 🔒 Invariant
> **The kernel BTF used for generation is a file in the repository.**
> Never `/sys/kernel/btf/vmlinux` from whatever the build machine happens to be running.

```console
$ dotnet nbpf pin-kernel --from-running
wrote btf/6.8-generic.btf (4.2 MB)   # commit this
```

Live-kernel generation exists behind an explicit flag and prints a warning.

**P4 is the exception** — it is an analyzer producing diagnostics, not types, so a live
connection there is safe and in fact the whole point.

### 6.6 Generator engineering constraints

These bite hard and are worth planning for rather than discovering:

- **netstandard2.0.** The BTF parser lives in both the runtime library and the
  generator. Factor it as a source-only package or a netstandard2.0 slice — the
  generator cannot reference a net10.0+ `Nbpf.Core`. *Do not discover this in phase 4.*
- **No arbitrary NuGet references** in analyzers without ILMerge/ILRepack. Transitive
  dependency conflicts inside the Roslyn load context are a known misery. Keep the
  generator's dependency graph at **zero**.
- **All input through `AdditionalFiles`.** A generator that calls `File.ReadAllBytes`
  gets no change tracking, so the IDE will not re-run it and the incremental cache goes
  stale.
- **Cache on parsed BTF, not file bytes.** Structure the pipeline as
  `AdditionalTexts → ParsedBtf (IEquatable) → generated source`, with a real equality
  implementation on the intermediate — otherwise every keystroke re-parses a
  multi-megabyte blob.
- **Generator perf is IDE perf.** It runs in-process on every edit. Budget accordingly.

---

## 7. Build UX

### 7.1 The pipeline

```xml
<ItemGroup>
  <BpfProgram Include="probes/execsnoop.bpf.c" ClassName="ExecSnoop" />
</ItemGroup>
```

An MSBuild task then:

1. **Locates clang** (≥12); errors helpfully if absent.
2. **Resolves `vmlinux.h`** from the pinned BTF blob in the repo (see
   [§6.5](#65-the-design-time-connection-problem)). `--from-running-kernel` is an
   explicit opt-in.
3. **Compiles:** `clang -target bpf -O2 -g -D__TARGET_ARCH_x86 -c`.
   The `-g` is **mandatory** — no debug info means no BTF means no CO-RE and no codegen.
4. **Emits `compile_commands.json`** so clangd / VS Code gives IntelliSense *inside the
   `.bpf.c` files*. Small effort, disproportionate delight.
5. **Adds the `.bpf.o`** as both an `EmbeddedResource` and an `AdditionalFiles` entry.

The incremental source generator then reads the `.bpf.o` from `AdditionalFiles`, parses
its BTF, and emits the partial class. Generator rather than a plain task **because IDEs
re-run generators on file change** — you edit a struct in C and the C# type updates
without a rebuild.

This pipeline is for programs written in C. Programs written in C# will take the
compiler route of [§11.1](#111-parallel-track-compiling-c-to-bpf), which emits the
object itself with no clang.

### 7.2 `dotnet nbpf` global tool

| Command | Purpose |
|---|---|
| `verify` | load every program, close the fds, report verifier output. Works in CI with `CAP_BPF`. |
| `dump btf` | human-readable BTF type graph |
| `dump asm` | managed BPF disassembler — a weekend of work, pays for itself the first time someone asks "what did the verifier actually see?" |
| `explain` | pattern-match common verifier errors to explanations and fixes |
| `pin-kernel` | write a BTF blob into the repo |
| `new` | templates: `nbpf-tracepoint`, `nbpf-xdp`, `nbpf-tc` |

`explain` deserves emphasis. Verifier messages are the single biggest source of eBPF
frustration; mapping `"invalid mem access 'scalar'"` or
`"R1 type=inv expected=fp"` to a plain-English cause and fix is a genuine
differentiator.

### 7.3 Signed programs (`NbpfSign`)

*Built.* Linux 6.18 verifies a PKCS#7 signature at `BPF_PROG_LOAD`. An ordinary program cannot be signed as built: what a loader hands the kernel is not
what was compiled (map descriptors, CO-RE, kfunc ids). So what is signed is a **loader program** (`BPF_PROG_TYPE_SYSCALL`), which creates the maps and
loads the programs from inside the kernel, with everything it installs in one frozen map that only that loader may use. 7.3 changed what the signature
covers, and the two forms do not verify on each other's kernels:

| Kernel | The signature covers | The loader's data is checked by | Made by |
|---|---|---|---|
| 6.18 to 7.2 | the loader's instructions | the loader, against a hash in those instructions | libbpf 1.7, `bpftool` 7.7 |
| 7.3 on | the instructions, then the data | the kernel | libbpf 1.8, `bpftool` 7.8 |

**Who generates and signs.** The loader is generated by libbpf (`gen_loader.c`), which also handles the object as libbpf loads it. A second generator in
C# would be a second loader whose output is security-sensitive and has to follow the kernel's changes, as above. The tools that ship libbpf's, `bpftool`
and Shirudo's `shirudo-build`, sign in the same step. So the build runs those tools, and `nbpf-compiler sign` holds the logic around them: it refuses what
the generator cannot carry (`struct_ops`, `__arena` variables, arena maps with no address, pinned maps, static program arrays, freplace, `__kconfig`,
perf event arrays with no size, which would take the CPU count of the build's machine), checks the signature against the certificate, and no other that
the signature may bring with it, which also tells which of the two forms the tool made, and only then writes the file. A file under a signed name is one
whose signature verified. The private key is only ever named by its path: the signing tool reads it, and the build copies it nowhere.

**Arenas.** The kernel loads no program that uses an arena until it knows the address the arena is at in user space: the map's `map_extra`, or else the
first `mmap` of it. A loader runs in the kernel and cannot `mmap`, so a signed object's arena maps must have an address (`[ArenaAddress]`), which the
generator passes to `BPF_MAP_CREATE` as it is; `LoadSigned` then maps the arena there. An arena map with no address is refused by name, and so is
`[ArenaGlobal]`, for another reason: there the generator itself crashes (issue #230).

**Kfuncs by another name.** Before 7.0 some kfuncs are only `..._impl` in the kernel. nBPF's loader looks for that name too; libbpf's loader generator
does not, so a signed loader that calls one fails to load there with `ENOENT` (`bpf_wq_set_callback` and `bpf_stream_vprintk` on 6.18; issue #239).

**What the signature does not hold before 7.3.** The loader of libbpf 1.7 (`bpftool` 7.7) takes two things from the context it is run with: a
`max_entries` for each map, and the first value of each global-data section, `.rodata` included. Whoever can run the loader can therefore change those
under a signature that still verifies. libbpf 1.8 takes neither from a signed loader, and what it signs is only loaded from 7.3 on, where the older form
is refused. `LoadSigned` passes neither. A kernel test holds both halves of this (issue #237).

**Loading.** A `<Type>.bpf.signed` file holds the loader's instructions, data and signature, the names of its maps and programs in the order it returns
their descriptors, and the object it was generated from. `BpfObject.LoadSigned` does what libbpf's light skeleton does (the exclusive map, frozen; the
load with the signature; one `BPF_PROG_TEST_RUN`), then wraps the descriptors as the `BpfObject` that `Load` gives, reading names, types, globals and
section names from the object. The object is not signed: the signature covers what runs, and not where the host attaches it, which is also so of
libbpf's light skeleton. `LoadSigned` itself refuses a file whose parts are not what its header says (truncated, or with bytes after them), one with no
signature, names that are not the object's, a loader that did not make everything named, and a map whose type or key or value size the kernel reports
otherwise than the object. Whether the signature is good, and whose it is, is the kernel's to decide, and it only records the verdict; refusing unsigned
programs is a security module's job.

**Shirudo** ([shirudo-dev/shirudo](https://github.com/shirudo-dev/shirudo)) delivers signed loaders to target machines that then load nothing else. Its
`.upatch` is a loader as above (the 7.3 form), signed with ML-DSA-87 only, with the attach metadata signed too; the target checks it against the `.bpf`
keyring (7.4). `shirudo-build` takes a `.bpf.o`, so nBPF's objects go to it as they are, but for one thing: it takes XDP programs only from
`xdp/<mask>` sections, naming classes of device, which nothing else loads them from. So the build compiles a second copy with those names
(`NbpfShirudoXdpDevices`) and signs that. Loading a `.upatch` is Shirudo's (`shirudo upatch load`), not `Nbpf.Core`'s.

**Checked.** In the kernels of CI from 6.18 on (6.18, the runner's 7.0, 7.3 and 7.4), every compiled fixture that the loader loads from its object, and
that can be signed, is also loaded from its signed loader with the same maps and programs, but for those that call a kfunc by another name before 7.0,
where the failure is expected; the ones that cannot be signed are listed with their reasons, and a change in that list fails the tests. A changed or
unknown signature and a keyring that is not there are refused. Each kernel is signed for in the form it
takes, so both forms are loaded in a kernel: the older one up to 7.0 and the newer on 7.3 and 7.4. The certificate is added to a keyring at run time, so
the CI kernels need no configuration for it (RSA). The build tests check both forms with openssl too. Shirudo's builder, at a pinned commit, signs a
compiled program in CI, and openssl verifies the signature. A `.upatch` is not loaded in CI: that takes ML-DSA in the kernel, Shirudo's kernel patches
and a TPM (issue #229).

---

## 8. Testing strategy

### 8.1 Unit tests via `BPF_PROG_TEST_RUN`

Makes XDP, TC, and socket programs testable with synthetic packets, and works for
fentry/raw_tp on recent kernels. `Nbpf.Testing` builds the packets, has a typed run for every
program type the kernel can test-run, and reads what comes out:

```csharp
[BpfFact]   // the test's own attribute: its Skip comes from Requirements
public void DropsTheBlockedPort()
{
    using var firewall = FirewallSkeleton.Load(new() { BlockedPort = 9999 });
    var frame = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(40000, 9999).Build();
    var run = firewall.Filter.Run(frame);
    Assert.Equal(XdpAction.Drop, run.Action);
}
```

### 8.2 The libbpf differential oracle

For every test program, relocate with **both** the managed engine and libbpf, against
the same BTF, and assert **identical instruction streams**. This is the primary defense
against the CO-RE risk in [§12](#12-risks) — "mostly working" CO-RE is
indistinguishable from "silently corrupting field reads on some kernels."

**Built** (`eng/interop-libbpf-oracle.sh`, in CI's `interop` job). The objects are every
clang-built one of the tests: the loader's C fixtures, `tests/Interop` and the compiler's
oracles. `tests/Interop/libbpf-relocate.c` relocates them with libbpf (a release pinned by
commit and built by the script) through `bpf_object__prepare`, which applies every
relocation and makes the maps but loads no program, so an object is compared even where
the verifier of the kernel at hand would refuse it. `LibbpfOracleTests` takes the loader's
own steps up to the linking, with made-up descriptors for the maps, and compares. CO-RE's
target is the BTF pinned in `eng/vmlinux`, and every object that has CO-RE relocations is
relocated against the BTF of each kernel of the matrix of §8.3 too, which is where the answers
differ and some relocations have none. What cannot be the same is compared by what it stands for:
a map's descriptor by the map's name, and the invalid call left where an instruction cannot
be relocated without its number. A difference either fails the job, with a diff of the
program, or is listed with its issue in `eng/oracle-expected-differences.txt`.

The same goes for what programs **do**: each of the compiler's clang oracles and its C# twin
return the same, and leave the same in their maps, for the same `BPF_PROG_TEST_RUN` input, on
every kernel CI boots.

### 8.3 CO-RE portability matrix in CI

Take the BTF of many distribution kernels and, for each, resolve all relocations **without
loading**. You catch "this breaks on RHEL 9" at build time, on a GitHub runner, without booting
a single VM. Nothing else in the ecosystem makes this as easy as it could be here — lean on it
hard.

**Built.** `eng/btf-matrix.tsv` lists two dozen x86_64 kernels, from 5.4 to 7.4, of Ubuntu,
Debian, CentOS, Oracle, Rocky, Fedora, openSUSE and Azure Linux, at least one of every series
[KERNELS.md](KERNELS.md) supports. Kernels that shipped without BTF come from
[BTFHub's archive](https://github.com/aquasecurity/btfhub-archive), which stops at 5.11; a newer
distribution kernel carries its own, cut out of the distribution's kernel package. Each download
is pinned by URL and sha256, fetched and cached by `eng/fetch-btf-matrix.sh` and never checked in.
`CoreReloMatrixTests` (in `Nbpf.Btf.Tests`, so in the `build` job) resolves every relocation of
every fixture and patches it as the loader does. One a kernel cannot satisfy — its instruction
poisoned, or a type's value 0 — is listed with its reason in
`eng/btf-matrix-expected-failures.txt`, and one listed there that resolves fails too. The `interop`
job runs it again with the programs of `tests/Interop`, and the oracle of §8.2 has libbpf answer
for the same kernels. One thing that run shows: the BTF of 5.4 kernels has no `struct xdp_md`,
so an XDP program built with `vmlinux.h`, whose context accesses are CO-RE relocations, is
poisoned there, under libbpf as under nBPF.

Two smaller fixtures remain for the tests that need exact values without a download:
Ubuntu 5.4.0-26's and 6.8.0-31's BTF, cut down with `bpftool gen min_core_btf`
(`eng/gen-kernel-btf.sh`) to what `core-kernels.bpf.c` touches. On 5.4.0-26 that surfaced two
identical `task_struct` definitions (a pahole dedup leftover) that make `TYPE_ID_TARGET` on
`task_struct` genuinely ambiguous, for libbpf as for nBPF.

### 8.4 Live-kernel integration tests

A matrix of VMs (5.4, 5.10, 5.15, 6.1, 6.8) for the attach paths that
`PROG_TEST_RUN` cannot cover — XDP on a real NIC, tc/clsact, cgroup.
Slower and separate from the main CI loop.

**Built so far:** two VM routes, one local and one in CI.

*Local (Apple `container`).* `eng/build-kernel.sh` builds an arm64 kernel that Apple's `container`
boots per container (`container run -k`, wired through `CONTAINER_KERNEL` in
`eng/container-runtime.sh`): Apple's default kernel config plus a checked-in
BPF/tracing fragment, from a pinned kernel.org tarball, built by the *Container
kernel* workflow on a native arm64 runner and uploaded as a workflow artifact. It is keyed by kernel
version: a pinned sha256, a base config, and extra fragments per version. 6.18.64
is the everyday kernel. 6.8.12, the live 6.8 half of phase 2's exit criterion,
reuses the 6.18 base config plus `nbpf-pre-6.10.config`, which enables module
support because `BPF_JIT` and `KPROBES` depend on it before 6.10. The whole suite
passes on it. Prebuilt distro kernels are not an option here: they build vsock,
virtiofs and overlayfs as modules, and `container` boots without an initramfs.
The route ends below 5.6: a 5.4 kernel builds and boots, but Apple's in-VM agent
can't start a process on it (`ENOSYS`, most likely `openat2`).

*CI (QEMU).* The *Live kernels* workflow runs the suite on such kernels in
QEMU/KVM on a GitHub runner, with plain QEMU and no VM tooling. `build-kernel.sh`'s
`qemu` flavor builds an x86_64 bzImage from the kernel's own defconfig and KVM
guest config plus the same BPF fragments. Old kernels get an old builder image:
5.4.302 builds in Debian bullseye (gcc 10, pahole 1.20), from `archive.debian.org`.
`eng/qemu-test.sh` boots it on the runner's own root filesystem (read-only 9p)
with the checkout writable, and `eng/qemu-init.sh` runs the prebuilt tests as
the guest's init. The tests are built once for the whole matrix, by a job the
kernel jobs depend on, and reach them as an artifact of the run: their `bin/`
alone, since running a built test DLL evaluates no project. Bring-up lessons,
each now a comment in the scripts:
- The guest's mounts over 9p directories vanish unless the root share uses the
  default cache mode and `multidevs=remap`.
- `dotnet test` needs loopback up.
- Output must go to a file, not only the slow serial console.

On the first 5.4.302 run: 75 passed, and 8 skipped because there's no ring buffer. The
matrix has since grown past the five kernels above to nine (5.4.302, 5.10.276, 5.15.227,
6.1.196, 6.6.166, 6.12.123, 6.18.64, 7.3.11 and 7.4), and carries the attach-path tests phase 3 built.

The compiler track ([§11.1](#111-parallel-track-compiling-c-to-bpf)) runs its
compiled-program tests here on 5.15 and every newer kernel of the matrix. Compiled programs require
5.15, so the 5.4 and 5.10 jobs run the loader suite and, of the compiled-program tests, only two classes: the checksum rewrites
(`KernelChecksumTests`), whose outcome is the kernel's doing, and the tunnel key ones (`KernelTunnelKeyTests`): `struct
bpf_tunnel_key` grew after those kernels, and they show that what the helpers are given fits.

---

## 9. Deployment and privileges

- **Preflight capability check** with actionable messages. `CAP_BPF` + `CAP_PERFMON`
  (5.8+), `CAP_NET_ADMIN` for network attach; `CAP_SYS_ADMIN` on older kernels.
- **Both memory-accounting regimes:** `RLIMIT_MEMLOCK` bumping pre-5.11, memcg after.
  *Built* (`MemlockLimit`), the way libbpf does it. The first map or program
  creation checks for `bpf_ktime_get_coarse_ns`, which arrived with memcg
  accounting in 5.11. Only where it's missing is the limit raised to unlimited,
  once per process, with `AutoRaise` as the opt-out. Where the probe is refused,
  the kernel's release decides. A failed raise turns the resulting `EPERM` into
  a memlock message, which keeps the capability advice unless the probe showed
  an old kernel. The live 5.4 run (§8.4) checks the raise with an 8 MiB map
  against the guest's 64 KiB default.
- **Split privilege model.** *Built.* A small privileged loader pins maps, programs
  and links under `/sys/fs/bpf` (`BpfLoadOptions`, `[PinByName]`, `Pin`), then the
  C# service opens them by path (`BpfMap<,>.Open`, `BpfLink.Open` and so on). It
  makes rolling app restarts non-disruptive, since a pinned link keeps its program
  attached and a pinned map keeps its entries. Who may open a pin is its file mode
  and its directories'. Instead of pins, a privileged helper may pass the service
  map descriptors over a Unix socket (`SCM_RIGHTS`; the socket is the
  application's), which `BpfMap<,>.Open(SafeHandle)` and the other map classes
  take. They duplicate the descriptor, so ownership stays with the caller, check it
  as a pin is checked, and use it as it was opened (a read-only one stays
  read-only). How little privilege the service needs depends on the kernel:
  - From 5.19, `kernel.unprivileged_bpf_disabled` only refuses creating maps and
    loading programs, so the service needs no capability at all.
  - Before 5.19, a nonzero value refuses every `bpf(2)` command without
    `CAP_BPF`/`CAP_SYS_ADMIN`, `BPF_OBJ_GET` and map access included. There the
    split only narrows the service to `CAP_BPF` on 5.8 and newer, and gives it
    nothing before that unless the sysctl is 0.

  Reuse of a pinned map follows libbpf (type, key size, value size, max entries,
  flags, `map_extra`), and so does a loader that finds another's pin where it
  was about to make its own: it takes the other's map. A mismatch is an error and
  leaves the pin: replacing a map other processes hold is the operator's
  decision. A reused map of maps keeps what it holds; a reused program array is
  filled with the new load's programs. Program pins are not reused, as in libbpf,
  so a loader that starts again removes them first. Only links are pinned as
  attachments. The netlink and `BPF_PROG_ATTACH` mechanisms already outlive their
  process, and have no kernel object to pin.
- **NativeAOT-clean throughout:** no reflection, no dynamic codegen, trim-safe.

---

## 10. Package layout

| Package | Contents | TFM |
|---|---|---|
| `Nbpf.Core` | syscalls, maps, links, ring and perf buffers, relocation engine. Zero native deps. **Built.** | net10.0+ |
| `Nbpf.Btf` | BTF parser, shared with generator. **Built.** | netstandard2.0 |
| `Nbpf.Elf` | ELF64 reader, shared with generator. **Built.** | netstandard2.0 |
| `Nbpf.Build` | MSBuild targets, clang orchestration, `vmlinux.h`. Not built: the targets that exist ship inside `Nbpf.Compiler` (compile on build) and `Nbpf.Core` (embed the objects in the host). | — |
| `Nbpf.SourceGen` | incremental generator — P1, P2, P3. **Built (first slice of P1, the skeleton).** | netstandard2.0 |
| `Nbpf.Analyzers` | design-time verifier — P4. Not built (#59). | netstandard2.0 |
| `Nbpf.Testing` | for a program's tests: packet builders and a packet reader, over the header structures of `Nbpf.Kernel.Types` and the constants of `Nbpf.Kernel`, which it depends on. It references no test framework (xunit is Apache-2.0, incompatible with GPL-2.0-only). Also typed `PROG_TEST_RUN` for every program type the kernel can test-run (over `BpfProgram.TestRun` of `Nbpf.Core`, which it depends on too) and framework-neutral requirement checks, which a test's own attribute turns into a skip. **Built.** | net10.0+ |
| `Nbpf.Tool` | `dotnet nbpf` global tool. Not built (#51). | net10.0+ |
| `Nbpf.LibBpf` | libbpf P/Invoke backend, a second backend of the loader. Not built (#65); the oracle of §8.2 does not need it. | net10.0+ |
| *(the website)* | not a package: `website/`, a Docusaurus site at nbpf.io that holds pages written for people learning eBPF and nBPF (concepts, a tutorial whose code is `examples/Tutorial`, how-to pages), the project pages (these Markdown files), a blog, the API reference generated from the libraries' XML documentation, an availability matrix by kernel built from `eng/helper-probes`, and the browser playground (`playground/`, VS Code for the Web with an nBPF extension, framed on `/playground`). Published to GitHub Pages by `.github/workflows/pages.yml`. The kernel structures in its API reference carry the GPL-2.0-only notice of `Nbpf.Kernel.Types`. | Docusaurus (Node) |
| `Nbpf.Kernel.Types` | the generated kernel structures and their field accessors (`Vmlinux.TaskStruct`, `task.Pid`), from the pinned kernel BTF; a separate assembly so that `Nbpf.Kernel` holds nothing derived from the kernel's internals ([§6.3](#63-p3--kernel-types-all-of-them-trimmed-from-output), `NOTICE.md` there). **Built:** every structure of the pinned BTF has a marker type, with the accessors of `task_struct` and what it embeds. | net10.0 |
| `Nbpf.Kernel.Types.<Group>` | the accessors of the other structures, one package per group named for what is in it (`.Net`, `.Fs`, `.Mm`, `.Sched`, `.Block`, `.Trace`, `.Bpf`, `.Security`, `.Drivers`, `.Virt`, `.Arch`, `.Misc`), and `Nbpf.Kernel.Types.Tracepoints`, a context type for each tracepoint; generated at pack time from the pinned BTF (`src/Nbpf.Kernel.Types.Groups`). **Built.** | net10.0 |
| `Nbpf.Kernel` | authoring surface for BPF programs in C#: attributes, typed maps, helper stubs, context types; no logic beyond the host-runnable packet cursor, headers and atomics ([§11.1](#111-parallel-track-compiling-c-to-bpf)). **Built (M0).** | net10.0 |
| `Nbpf.Compiler` | build-time C# → BPF compiler: IL reader, IR, backend, ELF/BTF/BTF.ext writers; run by `dotnet build` as its own process ([§11.1](#111-parallel-track-compiling-c-to-bpf)). The IL reader, the SSA front end, the restriction checker, the backend and the object writer are built (M1 to M5; commands `dump`, `ir`, `asm`, `obj`), and the objects load and run on 6.8 and 5.15 (M6); the helper table (M7) is generated from the kernel headers with a `--target-kernel` check; subprograms, loops, CO-RE, the `verify` command and the MSBuild integration are built (M8 to M13). **Built, experimental.** | net10.0 |
| `Nbpf.Compiler.Tool` | the compiler's command line as a .NET tool, `nbpf-compiler`. **Built.** | net10.0 |
| `Nbpf.Kernel.All` | meta package, the kernel side: `Nbpf.Kernel`, `Nbpf.Compiler` and every kernel types package. **Built.** | net10.0 |
| `Nbpf.Userspace.All` | meta package, the userspace side: `Nbpf.Core`, `Nbpf.Btf`, `Nbpf.Elf` and `Nbpf.SourceGen`. **Built.** | net10.0 |

---

## 11. Phasing

Phases 0–3 are the load-bearing runtime engineering and are unaffected by the
type-provider framing. Phase 4 is where it becomes something people actually want to
use — **resist the temptation to start there.**

| Phase | Scope | Exit criterion | Status |
|---|---|---|---|
| **0** | Syscall layer, map CRUD, hand-assembled program, ringbuf | A hand-written instruction array loads and emits events | ✅ done |
| **1** | ELF + BTF parse; map / global / subprog relocations | Real clang output for a tracepoint loads on the build kernel | ✅ done — `BpfObject.Load` passes the exit criterion in the container tests |
| **2** | CO-RE field relos, vmlinux BTF, feature probes | Same binary runs on 5.4 and 6.8 unmodified | ✅ done — the suite passes on booted 6.8.12 (Apple `container`) and 5.4.302 (QEMU in CI); the attachment-dependent probes move to phase 3 |
| **3** | Attachment breadth: XDP, TC/TCX, cgroup, fentry, netlink | XDP drop counter on a live NIC | ✅ done. XDP is done: it attaches by bpf_link (5.9+) or netlink `IFLA_XDP`, and the drop counter is verified on loopback in generic mode on 6.18 and 5.4, through `PROG_TEST_RUN`, and in native mode on a veth pair, which meets the exit criterion. Tracepoints, kprobes and uprobes attach by perf-event bpf_link (5.15+) or `PERF_EVENT_IOC_SET_BPF`. Every cgroup hook 5.4 has (cgroup_skb, sock, sock_addr, device, sysctl) attaches by cgroup bpf_link (5.7+) or `BPF_PROG_ATTACH`. tc attaches by TCX (6.6+) or netlink clsact + cls_bpf. fentry/fexit load against kernel BTF and attach by `BPF_RAW_TRACEPOINT_OPEN` (5.5+). Deferred: XDP on a physical NIC (the attach feature probes, deferred with it, are built since) |
| **4** | **P1** skeleton generator + MSBuild + templates | The [§3](#3-target-ux) snippet is the complete program | Started: the build embeds the objects of referenced projects in the host's assembly and `BpfObject.Load(typeof(XdpDrop))` finds them (no file name); structs shared by both sides (declared in a project or a package that both reference) and `RingBuffer<TEvent>` work; the generator that types maps, programs and read-only globals as C# members has its first slice (`src/Nbpf.SourceGen`: programs, typed maps and read-only globals, packaged and run in a kernel; it reads the embedded object, not the program's assembly). Writable globals are properties too (mapped into the host on 5.5 and later). A typed ring buffer is a `BpfRingBuf<TEvent>` (the event type travels in a BTF decl tag). A program is typed by kind (`XdpProgram`, `TracepointProgram`, ...), chosen from its section, with only that kind's ways of attaching. The attach *surface* of §6.2 (every tracepoint and kprobe target as a type) is separate and not started. For programs written in C# its input can be the embedded object itself: the names, kinds, types and defaults of the globals are in its BTF and `.rodata` |
| **5** | **P3** kernel types + `PROG_TEST_RUN` contexts | `Vmlinux.XdpMd` test input; the whole UAPI surface is generated with docs and license; the internal-type package size is measured and the shipping form chosen; the compiler track's CO-RE (M10) uses the same types | Started: the `PROG_TEST_RUN` contexts are the generated structures (`XdpMd`, `__sk_buff` and the others), which `Nbpf.Testing`'s runs take and hand back |
| **6** | **P4** design-time verifier analyzer | Verifier error appears as a squiggle on the right line of `.bpf.c` | — |
| **7** | **P2** attach surface, demand-driven | Typo'd tracepoint name is a compile error | — |
| **8** | NativeAOT, perf hardening, benchmarks | Single static binary; ringbuf throughput within 15% of `cilium/ebpf` | — |

**P4 is deliberately ahead of P2** — it is a smaller build and it changes day-to-day
experience more.

**P3 moved ahead of both** when the compiler track was planned. It used to be
phase 7; it is now phase 5, because C# programs read kernel structs through the
types it generates, and the compiler's CO-RE milestone (M10) needs them.

Running alongside phase 4 and later, without blocking them: the C# → BPF compiler
of [§11.1](#111-parallel-track-compiling-c-to-bpf).

### 11.1 Parallel track: compiling C# to BPF

Planned; milestones M0 to M6 are built and M7 is mostly done (a helper table generated from the kernel's headers, with a version and measured program types, and a compile error that names the kernel a helper needs) and M8, M9, M11 and M12 are done on 5.15, 6.8 and 6.18 (tail calls through a program array; loops proved bounded at compile time; ring buffer events, and constants the host sets before load; the kernel's refusals translated to the C# line), and M13 is done (an MSBuild target compiles after `csc`, incrementally, with an optional kernel verify) (the authoring surface, the first fixture
with its clang oracle, the IL reader with its `dump` command, the front end that
compiles programs to SSA IR, tracks what each pointer points into, and rejects an
unchecked map-value dereference at the C# line, and the restriction checker that reports
every construct BPF cannot express as a named rule, plus the stack accounting, and the backend: instruction selection, register allocation with spills,
frame layout, and a disassembler), and the object writer (ELF, BTF and BTF.ext in clang's shape, checked against the loader's own map planner and linker). It produces `.bpf.o` files, which 6.8.12 and 5.15.227 kernels load and run (M6). The full plan is
[COMPILER.md](COMPILER.md), and this is its summary. Until phase 3 this was out of scope until after phase 8 (it sat in
§13). That decision changed: it is now a track of its own.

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
  the container/QEMU harness ([§8.4](#84-live-kernel-integration-tests)) as well
  as in CI.
- **Kernel floor: 5.15** for compiled programs, while the loader stays at 5.4.
  Bounded loops are native there, so no unrolling. CI needs a 5.15 kernel before
  M6 ([§8.4](#84-live-kernel-integration-tests)).
- **Authoring surface.** One `[BpfObject]` class per object, maps as attributed
  fields, lookups that must be checked with `IsNull`, a bounds-checked packet
  cursor with raw pointers as an `unsafe` escape hatch (both proved inside the packet by the compiler), generated headers, `Bpf.*` helpers and
  `Atomic.*` operations ([COMPILER.md §4](COMPILER.md#4-assemblies) has samples).
  Kernel types come from P3 ([§6.3](#63-p3--kernel-types-all-of-them-trimmed-from-output)), which
  is why P3 is phase 5. Emitted code defaults to ISA v3.
- **Out by decision:** optimization passes and heap abstractions (`new`,
  `Dictionary`, `bpf_obj_new`). The IR must not preclude either.

**Pipeline.** Roslyn → IL and portable PDB → IL reader (`System.Reflection.Metadata`)
→ CFG and SSA (Braun et al.), typed with pointer kinds (context, packet, map value,
maybe-null map value, stack, ringbuf reservation, kernel BTF pointer) → restriction
and verifier-shape checks, with diagnostics at the C# line → SSA destruction,
linear-scan allocation with spills, instruction selection → ELF + BTF + BTF.ext.
Dereferencing an unchecked map lookup is a compile error, not a verifier rejection.

**Milestones** (table in [COMPILER.md §7](COMPILER.md#7-milestones)). M0–M6 is
the first usable slice: authoring surface and clang-built C oracles, IL reader,
SSA IR, restriction checker, backend core, object output, then load and
differential `PROG_TEST_RUN` against the oracles on 6.8 and 5.15. The plan is
reviewed at M6. M7 added the helper table (kfuncs moved to M10) and M8 tail calls (subprograms
were already there) and M9 loop bounds; M11 added ring buffer events and
host-set constants; M10 added CO-RE and the generated kernel types (kernel fields read with relocations, every structure of the pinned BTF, in packages named for what is in them); M12 translated the verifier's log to the C# line; M13 added the MSBuild target; M14 adds
hardening.

After M10, the packet headers became generated types (`Nbpf.Kernel.Structs`, in place of three hand-written ones), `ctx.Data` and `ctx.DataEnd` were lowered, and a
bounds analysis made what the verifier would refuse of a packet access a compile error.

After M10, programs on kernel functions were added: `[Fentry]` and `[Fexit]`, and `[Kprobe]` programs whose parameters are
typed from the function's prototype. The compiler carries the pinned BTF for that (it never reads the running kernel's; where a newer release changed a
security hook's parameters, the target kernel says which it types, and the loader checks them against the running one's),
reads the pointers the verifier knows the type of with plain loads and every other with probe reads, and each tracepoint
has a generated context type ([COMPILER.md, decision 9](COMPILER.md#kernel-pointers-decision-9)).

**Testing.** Each fixture also exists in C, built by clang, as an oracle: clang
appears nowhere else. The IL reader is checked against the runtime's own reflection
over real assemblies (COMPILER.md, "What M1 settled"), and the front end's IR by running
it in an interpreter against the real C# methods and by C# programs that mark their own
expected error lines ("What M2 settled"). Each restriction rule has a negative fixture that
marks its own line, and a test fails if a diagnostic code has none ("What M3 settled"). The oracles are checked in, and CI rebuilds them before it
runs the tests (`eng/gen-oracles.sh`). One negative test per diagnostic, golden instruction
output, random IR compiled and run against its interpreter, and selected kernel selftests as verifier-shape tests.

---

## 12. Risks

### CO-RE is the schedule risk

It is the one component where "mostly working" is indistinguishable from "silently
corrupting field reads on some kernels."

*Mitigation:* the libbpf differential oracle from day one
([§8.2](#82-the-libbpf-differential-oracle)) — relocate the same object with both
engines and assert identical instruction streams across the whole kernel matrix of
[§8.3](#83-co-re-portability-matrix-in-ci).

*Fallback if it slips badly:* ship phases 1, 3, and 4 with build-time-pinned kernel
targets. Still useful for fleets running one kernel version.

### Kernel API surface is a treadmill

*Mitigation:* feature probes plus explicit minimum-version errors, and a standing policy
of preferring `bpf_link` over legacy attach everywhere.

### Verifier UX

*Mitigation:* BTF `line_info` maps a rejection back to a line of C. **Do this early.**
It changes the experience from "cryptic register dump" to
`line 42: possible NULL dereference, add a null check after bpf_map_lookup_elem`.

### Generator performance

A slow generator is a slow IDE, and it will be blamed on the whole library.
*Mitigation:* the equatable-intermediate caching discipline in
[§6.6](#66-generator-engineering-constraints), plus a benchmark in CI that fails on
regression.

### Windows

eBPF for Windows exposes a libbpf-compatible API. Not in scope, but **keep the loader
behind an interface** so a second backend is possible later — it is a meaningful
strategic option given where C# developers actually live.

---

## 13. Out of scope (for now)

Writing the BPF program itself in C# used to be listed here. It is now a planned
parallel track: see [§11.1](#111-parallel-track-compiling-c-to-bpf).

### An F# type provider over the same BTF parser

Worth considering as a *side* deliverable rather than out of scope entirely.
`Nbpf.Core` is a plain library; a type provider over the same BTF parser is a few
hundred lines and gets you erased types, real laziness, and the full vmlinux universe at
no metadata cost — the thing C# cannot do.

If the team has any F# tolerance, it is the better front end for
[P3](#63-p3--kernel-types-all-of-them-trimmed-from-output) specifically.

---

## Appendix A: prior art

| Project | Language | Relevance |
|---|---|---|
| [`libbpf`](https://github.com/libbpf/libbpf) | C | The reference implementation. Read `libbpf.c` relocation code closely. |
| [`cilium/ebpf`](https://github.com/cilium/ebpf) | Go | The closest analogue to this plan; pure-native loader. Primary design reference. |
| [`aya`](https://github.com/aya-rs/aya) | Rust | Pure-Rust loader + BPF programs in Rust. Relevant to [§11.1](#111-parallel-track-compiling-c-to-bpf). |
| [`bcc`](https://github.com/iovisor/bcc) | Python/C++ | Runtime compilation model — the thing CO-RE replaced. Instructive as a counterexample. |
| [`bpftool`](https://github.com/libbpf/bpftool) | C | Feature-probe logic and BTF dumping worth mirroring. |
| [BTFHub](https://github.com/aquasecurity/btfhub) | — | BTF of distribution kernels that shipped without, for the matrix of §8.3. |

## Appendix B: glossary

| Term | Meaning |
|---|---|
| **BTF** | BPF Type Format — debug-info-like type metadata embedded in BPF objects and the kernel |
| **CO-RE** | Compile Once, Run Everywhere — relocating field offsets at load time against the target kernel's BTF |
| **kfunc** | A kernel function explicitly exported for BPF programs to call |
| **fentry/fexit** | BTF-powered function entry/exit tracing; cheaper and more type-safe than kprobes |
| **TCX** | Newer, link-based tc attachment (6.6+), replacing netlink `clsact` |
| **ringbuf** | `BPF_MAP_TYPE_RINGBUF` — single shared MPSC ring, replaced per-CPU perf buffers in 5.8 |
| **`line_info`** | BTF section mapping BPF instructions back to source lines — the key to good verifier errors |
| **verifier** | The kernel's static analyzer that must prove a BPF program safe before load |

---

*This document is the plan, not the contract. Phases 0–3 should be treated as firm;
4–8 will move as the design-time surfaces meet reality. The compiler track has its
own review point at M6.*
