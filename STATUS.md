# nBPF status

The detailed record of what exists and works today, milestone by milestone, with the
build and test instructions. The short, human-facing introduction is [README.md](README.md);
the plan is [DESIGN.md](DESIGN.md) and the compiler track's plan is [COMPILER.md](COMPILER.md).

A pure-managed eBPF loader and toolchain for C# — no libbpf, no native
dependencies, NativeAOT-friendly. Issues `bpf(2)` directly and (eventually)
parses ELF/BTF itself, in the spirit of [`cilium/ebpf`](https://github.com/cilium/ebpf)
for Go.

The long-term goal is a compile-time, type-provider-style surface generated
from kernel BTF, so map names, program names, tracepoints, and event struct
layouts are all real C# types instead of strings. See [DESIGN.md](DESIGN.md)
for the full plan, rationale, and phasing. A compiler from a restricted subset of
C# straight to BPF, with no clang, is a parallel track; see
[COMPILER.md](COMPILER.md). It is built and experimental: the authoring surface, an IL reader
(`dump` command), a front end that compiles C# programs to SSA IR (`ir` command), a backend that
compiles that to BPF instructions (`asm` command), an object writer that produces a `.bpf.o` file
(`obj` command) the repository's own loader and libbpf accept, a `verify` command that loads it into the running kernel,
and MSBuild targets that run it on `dotnet build`. Kernels from 5.15 to 7.4 load and run what it writes.

> **Status:** early. Phases 0–3 are done — see
> [Current status](#current-status) below. Past that, three things are code and the rest is design:
> the C# compiler (milestones M0 to M13, M7 mostly done; M13's verify step not yet run on 5.15; M14, hardening, done),
> the first slice of the skeleton generator (`Nbpf.SourceGen`), and the NuGet packages (`0.1.0-preview.5` is on nuget.org).

> **AI disclosure:** nBPF is developed with [Claude](https://claude.com/claude-code),
> Anthropic's AI model, working through Claude Code. Across the whole project
> (library code, tests, fixtures, build scripts and these docs), the majority
> of the code is written by Claude under the maintainer's supervision. Evaluate it as
> you would any other dependency before relying on it, especially code that
> loads programs into a kernel.
>
> If you contribute with Claude's help, please leave its attribution trailers
> (`Co-Authored-By: Claude …`, `Claude-Session: …`) out of your commits and
> pull requests. This note already covers it.

## Requirements

- .NET 10 SDK
- Linux 5.4+ at runtime (the loader talks to the kernel via `bpf(2)`).
  Programs compiled from C# need 5.15+; the loader's own floor stays at 5.4.
- root or `CAP_SYS_ADMIN` to load and run programs; from 5.8, `CAP_BPF` with
  `CAP_PERFMON` (tracing) and `CAP_NET_ADMIN` (networking) is enough

## Repository layout

```
src/Nbpf.Core/        Core library: syscalls, program/map wrappers, ring buffer
  build/                 Nbpf.Core.targets: embeds the objects of referenced projects in the host's assembly (BpfObject.Load(Type))
  Native/                bpf(2) syscall layer, bpf_attr structs, errno mapping
  Insns/                 BPF instruction/assembler types
  Maps/                  Map CRUD wrappers and the typed views of the other map types
  RingBuf/               Ring buffer consumer (mmap + epoll) and user ring buffer producer
  PerfBuf/               Perf buffer consumer (bpf_perf_event_output)
  ObjectFile/            .bpf.o loader: map planning, relocations, BpfObject
  Features/              Kernel feature probes and the fallbacks built on them
  Pinning/               Pins on bpffs: BpfFs, pinned maps, programs and links
  Introspection/         What the kernel holds: its programs, maps, BTF and links, listed and opened by id, and what is attached where
  PerfEvents/            Tracepoint, kprobe and uprobe attachments, one at a time or many at once
  Usdt/                  USDT probes: their notes, argument descriptions and attachments
  Network/               Attaching to sockets, sockmaps, network namespaces, routes, netfilter hooks and lirc devices
src/Nbpf.Btf/         BTF parser and type graph (netstandard2.0)
src/Nbpf.Elf/         ELF64 reader for BPF objects (netstandard2.0)
src/Nbpf.Kernel/      Authoring surface for BPF programs in C#: attributes, typed maps,
                      helper stubs, XDP context, packet cursor, header constants (net10.0)
src/Nbpf.Testing/     For a program's tests: packet builders, a packet reader, typed BPF_PROG_TEST_RUN and checks that say why a test must be skipped
                      (net10.0; no test framework). The repository's own test attributes are built on the checks
src/Nbpf.Kernel.Types/ The generated kernel structures (Vmlinux.*, from the pinned BTF by eng/gen-vmlinux.cs): every structure's marker type and the
                      curated accessors, its own assembly so that nothing in Nbpf.Kernel is derived from the kernel's internals (net10.0; NOTICE.md)
src/Nbpf.SourceGen/   A Roslyn incremental generator (netstandard2.0) that writes a typed skeleton class for each BPF object a host embeds (Nbpf.SourceGen, a dependency of Nbpf.Userspace.All)
src/Nbpf.Compiler.Tool/ The compiler's command line as a .NET tool, nbpf-compiler (Nbpf.Compiler.Tool; a few lines over Nbpf.Compiler's Cli)
src/Nbpf.Kernel.All/    Meta package, the kernel side: Nbpf.Kernel, Nbpf.Compiler and every kernel types package (dependencies only)
src/Nbpf.Userspace.All/ Meta package, the userspace side: Nbpf.Core, Nbpf.Btf, Nbpf.Elf and Nbpf.SourceGen (dependencies only)
src/Nbpf.Kernel.Types.Groups/  The same generator's other accessors, one package per group named for what is in it (Nbpf.Kernel.Types.Net, .Fs, .Mm, ...),
                      generated at build time by eng/build-kernel-types.sh; the map from structure names to groups is eng/vmlinux/groups.txt
                      One more package, Nbpf.Kernel.Types.Tracepoints, has a context type for each tracepoint (eng/gen-tracepoints.cs, from eng/tracefs/)
src/Nbpf.Compiler/    The C# to BPF compiler: command line, IL reader (IL/), IR front end (Frontend/, Ir/, Analysis/),
                      backend to BPF instructions (Backend/), object writer (Object/), verifier log translation
                      (Verify/), helper table (Helpers/), and the MSBuild targets (build/) (net10.0)
src/Shared/           Small source files linked into the netstandard2.0 projects (the raw BTF passes also into Nbpf.Core)
examples/              Programs that use the published nuget.org packages, as an outside user would (not in nBPF.sln); its own
                      Directory.Build.props and nuget.config keep the repository's settings and local feeds out. examples/Playground: Kernel/ is a library
                      of four C# BPF objects (Loops, Wire, Sched, Hypervisor: XDP, tracepoints, a kprobe and a kretprobe); Host/ is the application that
                      references it, loads each through its generated skeleton class and checks them; run-linux.sh runs it in a container (not built by CI).
                      examples/Tutorial: the code of the website's tutorial, a Kernel/ library with one small object for each chapter and one
                      application for each (Host.Hello, Host.Counter, ...), and Tests/, the xunit tests of the website's page on testing a program; CI builds and
                      runs it from the packed packages (eng/tutorial-smoke.sh).
                      examples/Mistakes: one C# file for each mistake the compiler catches (an unbounded loop, a lookup used before its null check, ...),
                      with the errors marked on their lines; they have no project and are not meant to build: the browser playground opens them, and
                      its tests check that each raises exactly the errors it is marked with
playground/             The browser playground (playground/README.md): the language service, its WebAssembly wrapper, the VS Code
                        extension, and the page that boots VS Code for the Web, built from source, with it (not in nBPF.sln; tested by
                        the Playground workflow, published on nbpf.io/playground by the Website workflow)
website/               The documentation site (https://nbpf.io): a Docusaurus (React) site with a landing page, the learning pages (website/docs/learn, written
                      by hand: eBPF's concepts, a tutorial and how-to pages), the project pages (these Markdown files), a blog, an availability matrix of
                      helpers, program types and map types by kernel, and the API reference. The project and API pages are generated, not checked in
tests/Nbpf.Core.Tests/ xUnit tests (require a Linux kernel with BPF support)
tests/Nbpf.Btf.Tests/  xUnit tests for the BTF parser (run on any host)
tests/Nbpf.Elf.Tests/  xUnit tests for the ELF reader (run on any host)
tests/Nbpf.Testing.Tests/ xUnit tests for the packet builders and reader, against bytes tcpdump reads (run on any host; the test runs are tested in
                      Nbpf.Core.Tests)
tests/Nbpf.Compiler.Fixtures/  Programs written in C# for the compiler, each with a
                      clang-built C twin (its oracle) in Oracles/
tests/Nbpf.Compiler.NegativeFixtures/  C# programs that are wrong on purpose (an unchecked map lookup, a
                      float), with the expected error lines marked in comments
tests/Nbpf.Compiler.Tests/     xUnit tests for the authoring surface, the IL reader, the fixtures and the oracles (run on any host)
eng/test-linux.sh      Runs the Linux-only tests in a privileged container
eng/container-runtime.sh  Picks Apple `container` (macOS) or docker for the above
eng/gen-fixtures.sh    Regenerates the checked-in test fixtures via clang
eng/gen-oracles.sh     Regenerates the compiler's clang oracles (ISA v3)
eng/fetch-uapi.sh      Downloads the kernel's UAPI headers at every release (bpf.h for the helper table, others for constants), and the networking ones of the
                       newest release (--newest: only those of the newest)
eng/gen-net-constants.cs  Generates the loader's networking constants and the netfilter enums from those headers, and CgroupIteratorOrder and a map flag from the pinned
                       kernel BTF (dotnet run; CI runs it with --check)
eng/gen-helpers.cs     Generates the compiler's helper table, the Bpf.* stubs and the layouts of the structures helpers take (dotnet run)
eng/gen-bpf-uapi.cs    Generates the loader's bpf(2) commands, attach types and info structures from the pinned kernel BTF (dotnet run; CI runs it with --check)
eng/gen-lsm-hooks.cs   Generates the compiler's list of the security hooks that answer a bool (the pinned release's kernel/bpf/bpf_lsm.c) and of the hooks and
                       security_* functions whose parameters newer releases changed (their headers), from sources it downloads once and checks against pinned
                       sha256s (dotnet run; CI runs it with --check)
eng/gen-vmlinux.cs     Generates the kernel-structure accessors (Vmlinux.g.cs, and each group's) from the pinned BTF in eng/vmlinux/ (dotnet run)
eng/gen-tracepoints.cs Generates the context types of the tracepoints from the formats in eng/tracefs/ and the pinned BTF (dotnet run; Group.csproj runs it)
eng/dump-tracefs.sh    Writes the formats of the running kernel's tracepoints (the content of a file in eng/tracefs/)
eng/gen-site-docs.sh   Writes the website's generated pages: the API reference (DefaultDocumentation, a tool in .config/dotnet-tools.json, from the libraries' XML docs)
                      and the project pages (the repository's Markdown files); eng/gen-site-docs.cs finishes them, writes the data of the availability
                      matrix, and checks that every code sample of the learning pages is the file of examples/Tutorial it names
eng/pack.sh            Makes every NuGet package into artifacts/packages (a local feed; the release job in ci.yml publishes them)
eng/pack-smoke.sh      Builds a program from those packages, restored from that feed alone, and runs the tool package on it
eng/tutorial-smoke.sh  Builds examples/Tutorial from those packages; with --run, runs each chapter's application and the tests as root and checks them
eng/interop-bpftool.sh, eng/interop-libbpf-objects.sh  Interop with libbpf in both directions (CI's `interop` job): bpftool loads every object our compiler writes; our loader runs the libbpf-style programs of tests/Interop
eng/interop-expected-failures.txt  The objects the first of them expects libbpf or the verifier to refuse
eng/interop-libbpf-oracle.sh  The differential oracle (DESIGN.md 8.2, same job): libbpf and our loader relocate every clang-built object of the tests, and the instructions are compared
eng/oracle-expected-differences.txt  Where the two are known to differ, with the issue that tracks it
eng/check-doc-links.sh  Checks that every docs.ebpf.io link in the sources is a page that exists (the weekly doc-links.yml workflow)
eng/cla.cs             Checks that the authors of a pull request agreed to the contributor agreement (CLA.md), records it when one signs with a comment, and sets the
                      commit status "CLA" (the CLA workflow, cla.yml; the record is signatures.json on the branch cla-signatures)
eng/version.sh         The version of the checked-out commit, from the git tags (MinVer, in eng/version/); eng/check-release-tag.sh refuses a release tag that must not be published
eng/build-kernel-types.sh  Builds the group packages (Nbpf.Kernel.Types.Net, ...) from it
eng/fetch-ubuntu-btf.sh  Writes the pinned kernel BTF, and that of the modules with kfuncs or a struct_ops structure of their own (every module package of Ubuntu's release, verified by apt and the hashes in eng/vmlinux/packages.sha256, which --pin rewrites), to eng/vmlinux/
eng/scan-module-btf.cs Finds those modules, by the BTF of every module in the packages; the script above runs it, and nothing names a module
eng/extract-vmlinux-btf.cs  Cuts the .BTF section out of a kernel boot image or a module (`dotnet run eng/extract-vmlinux-btf.cs -- <vmlinuz or .ko.zst> <out.btf>`); eng/fetch-ubuntu-btf.sh and eng/gen-kernel-btf.sh run it in the .NET SDK container
eng/verify-linux.sh    Loads BPF object files into the Linux container's kernel and reports refusals at the C# line
eng/gen-helper-probes.sh  Records which helpers each program type may call, on the running kernel
eng/kernel/versions.tsv  The kernels eng/build-kernel.sh can build (sha256, builder image, config fragments); Live kernels boots nine of them
eng/helper-probes/     The recorded results per kernel
eng/gen-kernel-btf.sh  Regenerates the minimized 5.4/6.8 kernel BTF fixtures
eng/btf-matrix.tsv     The distribution kernels of the CO-RE portability matrix (DESIGN.md 8.3): where their BTF is downloaded from, pinned by sha256
eng/btf-matrix-expected-failures.txt  The CO-RE relocations of the fixtures a kernel of the matrix cannot satisfy, and why
eng/fetch-btf-matrix.sh  Downloads that BTF to artifacts/btf-matrix (CI caches it)
eng/build-kernel.sh    Builds BPF-capable kernels: arm64 for Apple `container`, x86_64 for QEMU
eng/kernel/            Their base config (Apple's default kernel) and config fragments
eng/kernel/testmod/    The module the module BTF tests load (C), which eng/build-kernel.sh builds for the QEMU kernels from 6.1 on
eng/qemu-test.sh       Boots a kernel in QEMU and runs the Linux tests inside it (CI)
eng/qemu-init.sh       The QEMU guest's init: mounts, runs the tests, powers off
```

`Nbpf.Btf` and `Nbpf.Elf` target netstandard2.0 rather than net10.0 on purpose.
The Roslyn source generator (`src/Nbpf.SourceGen`, constraints in
[DESIGN.md §6.6](DESIGN.md#66-generator-engineering-constraints)) needs both —
it reads a `.bpf.o` and parses the BTF inside it — and a generator cannot
reference a net10.0 assembly. Note this puts the ELF reader in its own package
rather than in `Nbpf.Core` as
[DESIGN.md §10](DESIGN.md#10-package-layout) originally sketched; `Nbpf.Core`
references both and hosts the relocation engine on top of them.

## Current status

Phase 0 of the plan in [DESIGN.md](DESIGN.md#11-phasing) is complete:

- `bpf(2)` syscall layer with typed exceptions for common `errno`s
- Map create/read/update/delete
- Loading a hand-assembled instruction array (`BpfProgram.Load`)
- `BPF_PROG_TEST_RUN` support: `BpfProgram.TestRun`, with data and context in and out, repeat count and flags
  (`BpfTestRunOptions`); `Nbpf.Testing` has a typed run for every program type the kernel can test-run
- Ring buffer consumer (mmap + epoll)

Phase 1 is complete:

- **BTF parser** (`Nbpf.Btf`) — full type graph for all 19 `BTF_KIND_*` kinds,
  including bitfield members, signed/unsigned enums, `ENUM64`, datasecs, and
  decl/type tags. Handles both endiannesses and rejects malformed input with
  `BtfFormatException` rather than misparsing it. Verified against a checked-in
  `.BTF` section produced by a real clang. A kernel module's BTF is split BTF,
  whose type ids and string offsets continue the kernel's: `BtfReader.ReadSplit`
  parses it on top of the kernel's, and is tested on Ubuntu's `nf_conntrack`.

- **ELF reader** (`Nbpf.Elf`) — ELF64 relocatable objects: sections with their
  contents, symbols, and relocations already resolved back to the section they
  apply to. Verified against a checked-in clang-produced object, with the
  expectations taken from `llvm-readelf`. Malformed input yields
  `ElfFormatException` and never a raw index error, which is covered by
  truncating and corrupting the fixture across several hundred cases.

- **Object loader** (`Nbpf.Core.ObjectFile.BpfObject`) — loads a clang-compiled
  `.bpf.o` end to end: creates the BTF-defined `.maps` maps, materializes
  `.rodata`, `.data`, `.bss` and every `.rodata.*`, `.data.*` and `.bss.*` section
  (string literals, `SEC(".data.foo")`) as single-entry array maps named after their
  section, sized from the ELF (freezing the read-only ones, `.data.rel.ro` among
  them, so the verifier treats them as constant), a per-CPU array for each `.percpu` section (7.3), applies map,
  global-data, and subprogram-call relocations, gives a program that uses `callx` (7.4) its own copy of read-only data with pointers to
  functions in it, and loads every program. The
  relocation engine itself is pure and tested instruction-by-instruction on any
  host; the end-to-end load — real clang output accepted by the verifier, the
  phase 1 exit criterion — runs in the container tests. As libbpf, it refuses, before anything is made in the kernel, a big-endian object
  and a static function in a program section. An object with no `license` section is loaded with an
  empty license, as libbpf does, so the kernel refuses it GPL-only helpers; compiled C# objects always carry one
  (`[BpfObject(License = …)]`, `"GPL"` unless set).

- **The object's BTF in the kernel.** `BpfObject.Load` loads it (`BPF_BTF_LOAD`),
  once per object, and the object keeps the fd (`BpfObject.BtfHandle`).
  - First it fills in what clang leaves out: each `DATASEC`'s size, from the ELF
    section, and each global's offset, from its symbol. The same pass gives
    `Global<T>`, `BpfLoadOptions.Constants` and the skeleton generator the right
    offsets for a clang object with several globals in a section.
  - For an older kernel it rewrites records in place, as libbpf does: global
    functions become static (before 5.6), `FLOAT` an empty struct (5.13),
    `DECL_TAG` an integer (5.16), `TYPE_TAG` a `const` (5.17), and `ENUM64` a
    union, with enums losing their signedness flag (6.0). Each feature is probed
    once (`KernelFeatures.HasBtfFeature`), and only if the BTF uses it.
  - Programs are loaded with `func_info` and `line_info` from `.BTF.ext`, moved
    to the instructions of the linked program, so the verifier's log and
    `bpftool` show source lines. The kernel verifies a program's global
    functions on their own.
  - Maps are created with the BTF types of their keys and values (a global-data
    map's value is its `DATASEC`). Map types that take none (queue, stack, ring
    buffer and others) are created without.
  - Every other map type of the libbpf idiom loads too: `values` (the inner maps
    of a map of maps and a program array's programs, put in place at load),
    `map_extra`, an arena and its `__arena` variables, and `xdp/devmap` and
    `xdp/cpumap` programs (and their `xdp.frags/…` forms). A perf event array
    with no `max_entries` gets one for each possible CPU, as libbpf does; other
    sizes are the object's. A map or map feature the kernel is too old for says
    which release it needs.
  - `__arena` variables go where libbpf puts them: at the end of the arena, or,
    before Linux 7.0, at its start, since the verifier there takes no offset of
    512 MiB or more into a map's memory. The loader asks the kernel which.
  - **Typed views** (`BpfObjectMap.As…`): perf event array (`AsPerfEventArray`
    for counters, `AsPerfBuffer<T>` to consume events), stack traces, cgroup
    array, device, CPU and XSK maps, sockmap, sockhash and reuseport array,
    storage maps (by a descriptor of the socket, file, task or cgroup), maps of
    maps (with `CreateInner`), bloom filter, user ring buffer (a producer) and
    arena.
  - **Batch operations** on `BpfMap`, `BpfPerCpuMap` and `BpfMapOfMaps`: batched
    lookup, lookup-and-delete, update and delete into the caller's spans, and
    `ReadAll`, `ReadAndClear`, `UpdateMany` and `DeleteMany`. They are the
    kernel's batch commands where it has them for the map type, and the same one
    key at a time where it does not ([DESIGN.md §5.3](DESIGN.md#53-maps)).
  - Most views are of the object's map and hold nothing. The ring buffer
    consumer (`AsRingBuf<T>`), the perf buffer consumer (`AsPerfBuffer<T>`) and
    the user ring buffer producer (`AsUserRingBuf`) hold mappings and
    descriptors: the caller disposes them, and a map gives one at a time (a
    second call before the first is disposed throws). Disposing a consumer stops
    it, also while it is blocked. A record whose handler throws is consumed by a
    perf buffer, and the next read goes on after it.
  - If the kernel refuses the BTF, the object loads without it, and
    `BpfObject.BtfError` says why.
  Tested on 6.18.64 and 6.8.12 under Apple `container`; 5.4.302 runs in CI's
  QEMU, the only place it can.

Phase 2 (CO-RE) is complete. Its exit criterion, the same binary running on 5.4 and
6.8 unmodified, holds on booted kernels:

- **`.BTF.ext` parser** (`Nbpf.Btf.BtfExtReader`) — func info, line info, and
  CO-RE relocation records, grouped per ELF section, with strings resolved
  through the companion `.BTF` section's string table. Handles both the legacy
  24-byte and the modern 32-byte header, skips the unknown tail of oversized
  records from newer producers, and rejects malformed input (zero-record
  sections, undersized/misaligned record sizes, unknown relocation kinds) with
  `BtfFormatException`. Verified against the `.BTF.ext`/`.BTF` pair dumped from
  the checked-in clang object.

- **CO-RE engine** — `Nbpf.Btf.CoreReloResolver` resolves all thirteen
  relocation kinds against target BTF with libbpf's `relo_core.c` semantics:
  access-spec parsing, flavor-stripped candidate matching (cut at the last `___`, with the
  ambiguity check across agreeing candidates), anonymous-member traversal,
  bitfield load computation, and the exists-probe-zero vs. poison split for
  missing targets. `Nbpf.Core.ObjectFile.CoreRelocator.Patch` applies a
  resolved value to the right instruction field (memory offset, ALU
  immediate, or two-slot `ld_imm64`), validating baked-in values, giving a
  load or store the target field's width, and poisoning unresolvable or
  unsafely resized instructions, and ALU immediates a value does not fit, with the invalid-call marker.
  `Nbpf.Core.KernelBtf` loads `/sys/kernel/btf/vmlinux`, and
  `BpfObject.Load` applies it all automatically — kernel BTF is the default
  relocation target, or pass a `BpfLoadOptions` with an explicit graph for
  tests and cross-kernel tooling. Verified against blob-built type graphs
  case by case, a dedicated CO-RE clang fixture (`core-sample.bpf.c`), and
  end-to-end loads in the container tests, including the poison path (a
  wrong-target load is rejected by the verifier exactly because the
  unguarded access was poisoned). Note: the two tests needing the *running*
  kernel's BTF skip under Docker Desktop's linuxkit kernel and Apple
  `container`'s default kernel (neither has `CONFIG_DEBUG_INFO_BTF`); CI's
  Ubuntu kernel covers them, and so does the kernel from
  `eng/build-kernel.sh` locally (see Testing).

- **Cross-kernel resolution, offline** — one object
  (`core-kernels.bpf.c`) resolved against the real vmlinux BTF of Ubuntu's
  5.4.0-26 and 6.8.0-31 kernels, with expectations taken from `bpftool btf
  dump` of the full BTF: `task_struct` offsets and size, the `state` →
  `__state` rename via a `___old` flavor, `bpf_ringbuf` / `BPF_MAP_TYPE_RINGBUF`
  existence, and a real bitfield (`sk_buff.pkt_type`, nested in anonymous
  members on 6.8). The kernel BTF is minimized with `bpftool gen
  min_core_btf` to a few hundred bytes per kernel and committed, so these run
  on any host. A container test also loads the object relocated for each
  kernel to check that the side of the rename that kernel lacks is dead code
  to the verifier.

- **Feature probes** (`Nbpf.Core.KernelFeatures`) — answers whether the running
  kernel has a map type, a program type, or a helper for a given program type.
  Each probe creates or loads something tiny, and answers are cached per
  process. A helper counts as missing only when the verifier refuses it by
  name; kernels have worded that three ways, and all three are recognized. It
  counts as there only when the load succeeds or the verifier refuses the
  program for another reason. A probe the kernel gave no answer to (a load that
  signals interrupted, `ENOMEM`) throws and is not cached. Program loads that
  return `EAGAIN` are retried as libbpf does, up to 5 attempts.
  The probes feed two things:
  - Clear errors. A map create or program load that fails because something
    is missing throws `BpfFeatureUnsupportedException`, naming the feature and
    the release that introduced it (e.g. `BPF_MAP_TYPE_RINGBUF`, 5.8), instead
    of a bare `EINVAL`.
  - The first fallback. Before 5.5, `bpf_probe_read_kernel`/`_user` and their
    `_str` variants don't exist, so `BpfObject.Load` rewrites calls to them
    into the older `bpf_probe_read`/`bpf_probe_read_str`, as libbpf does. When
    neither exists it throws before loading.

  `BpfLoadOptions.Features` swaps in another set of answers, which is how the
  fallback is tested: the CO-RE sample loads through the real verifier while
  the loader believes it is on a pre-5.5 kernel. The Linux tests also skip by
  probed feature (`KernelFeatureFact`) rather than failing on kernels that
  lack it. `BPF_PROG_TYPE_TRACING` needs an attach target even to load, so it's
  probed the way libbpf does: an fentry load aimed at BTF id 1, which is never
  a function. A kernel with tracing programs answers "attach_btf_id 1 is not a
  function"; 5.4 rejects the program type itself. LSM programs are probed the same
  way, and struct_ops by the error an unnamed structure gets. Helpers of tracing,
  LSM and struct_ops programs still can't be probed.

- **Live 6.8** — the same Linux suite, including the CO-RE load against the
  booted kernel's own BTF, passes on a 6.8.12 kernel under Apple `container`
  (83 of 83, none skipped).

- **Live 5.4** — on a 5.4.302 kernel booted in QEMU in CI (the **Live
  kernels** workflow), 75 tests pass and 8 skip, none fail. The skips are the
  probes reporting no `BPF_MAP_TYPE_RINGBUF` (5.8): the ring buffer tests and
  the phase 1 object loads, whose sample has a ring buffer map. Among the
  passes is the CO-RE load against 5.4's own BTF, going through the
  `bpf_probe_read_kernel` fallback on a kernel that really lacks the helper.
  The two kernels run on different architectures (6.8 arm64, 5.4 x86_64); the
  `.bpf.o` files are the same.

Also built, from [DESIGN.md §9](DESIGN.md#9-deployment-and-privileges): the
**RLIMIT_MEMLOCK bump** (`Nbpf.Core.MemlockLimit`). Before 5.11 the kernel charges
BPF maps and programs against that limit, 64 KiB by default. So, like libbpf, the
first map or program created raises it to unlimited, but only on kernels that
still charge it: they're the ones without `bpf_ktime_get_coarse_ns`, which arrived
with memcg accounting in 5.11; where that probe is refused, the kernel's release
decides. If the limit can't be raised, an `EPERM` says so, and names capabilities
too unless the probe showed an old kernel. Set `MemlockLimit.AutoRaise = false`
first to manage it yourself.

Phase 3 (attachment) is done. XDP, tracepoint, kprobe, uprobe (one at a time
or many at once), USDT, cgroup, tc and fentry/fexit programs load and attach,
and so do raw and BTF tracepoints, fmod_ret, LSM (lsm_cgroup included), BPF
iterators, syscall, perf_event and struct_ops programs, and freplace, fentry and
fexit programs on other programs (below). XDP:

- `BpfObject.Load` recognizes XDP programs: `SEC("xdp")`, `SEC("xdp/...")`
  and their multi-buffer forms `SEC("xdp.frags")` and `SEC("xdp.frags/...")`,
  which are loaded with `BPF_F_XDP_HAS_FRAGS` (Linux 5.18; older kernels get a
  "needs kernel 5.18" error). Such a program takes packets that are not in one
  piece, so it can be attached natively to a device with jumbo frames (veth
  from 5.19). Other look-alikes are rejected.
- `BpfProgram.AttachXdp("eth0")` (or an interface index) attaches the program
  and returns an `XdpAttachment`; disposing it detaches. The mode is `Default`
  (the kernel picks), `Generic`, `Native` or `Offload`. There are two ways to
  attach, as DESIGN.md §4.6 plans:
  - a **bpf_link** (`BPF_LINK_CREATE`, 5.9+), the default where it exists. It
    belongs to the process: if the process exits, even by crashing, the program
    is detached.
  - **netlink** (`RTM_SETLINK` with `IFLA_XDP`), used automatically when the
    kernel has no XDP links, as on 5.4. It belongs to the interface and stays
    until it's detached, even after the process exits.
    `XdpAttachment.DetachesOnProcessExit` says which one you got. You can also
    ask for netlink on purpose, when the program should outlive the process.

  Netlink is spoken directly, with no libmnl or iproute2, and nBPF never
  replaces or detaches a program it didn't attach. Errors say what happened: an
  unknown interface, a program already attached, a driver without native XDP, or
  links missing (5.9). On kernels from 4.12, they also include the kernel's own reason.
- The `xdp-drop.bpf.o` fixture drops and counts UDP traffic to one port. Its
  packet logic is checked through `BPF_PROG_TEST_RUN` with hand-built frames:
  - VLAN and QinQ tags
  - IPv4 options
  - fragments
  - truncated packets
- **The loopback test** (`XdpAttachTests`) attaches the fixture to `lo` in
  generic mode, sends real UDP to the blocked port, and checks:
  - nothing arrives, and the drop counter matches what was sent
  - other ports still get through
  - after detaching, the same traffic arrives again

  It runs once through each attach mechanism. Both kernels pass it:
  - 6.18 under Apple `container`, through the link and through netlink
  - 5.4.302 in QEMU (the **Live kernels** run), where netlink is the only path
- **The native test** (`XdpNativeTests`) is phase 3's exit criterion, a drop
  counter on a live NIC, met on a veth pair. veth runs XDP in native (driver)
  mode, inside the driver before any socket buffer exists, unlike loopback's
  generic mode.
  - The test creates a throwaway pair over netlink (`TestVethPair`, with
    nBPF's own message builder). It attaches the fixture to one end with
    `XdpAttachMode.Native`, and injects raw Ethernet frames at the other end
    with an `AF_PACKET` socket (`TestPacketSocket`). That keeps both ends in
    one network namespace without the traffic short-circuiting through
    loopback.
  - It checks that every blocked frame is counted and none reaches a packet
    socket on the receiving end, that other frames still arrive, and that
    after detaching the blocked frame arrives too. It runs through each
    mechanism.
  - The kernels need `CONFIG_VETH`. Kata's config has it, but 5.4's x86
    defconfig doesn't, so `eng/kernel/nbpf.config` now turns it on.

  On 6.18 under Apple `container`, the whole Linux suite passes, 273 of 273.

The fixture is compiled with `-mcpu=v2`, because clang 20 defaults to v3. On v3
the counter increment becomes an `atomic_fetch_add`, which only 5.12+ accepts.

Tracepoints:

- **Attaching:** `BpfProgram.AttachTracepoint()` takes the tracepoint from the
  program's `SEC()` name, as libbpf's auto-attach does:
  `SEC("tracepoint/syscalls/sys_enter_execve")` or `SEC("tp/sched/sched_switch")`.
  `AttachTracepoint(category, name)` names it explicitly, e.g. for hand-assembled
  programs. `BpfProgram.SectionName` holds the `SEC()` name for programs loaded
  from an object.
- **Under the hood:** the tracepoint's id comes from tracefs, and a perf event is
  opened on it with `perf_event_open`. The program then goes on that event in one
  of two ways:
  - a **bpf_link** (`BPF_LINK_CREATE` with `BPF_PERF_EVENT`, 5.15+), the default
    where it exists
  - `PERF_EVENT_IOC_SET_BPF` and `PERF_EVENT_IOC_ENABLE`, the fallback before 5.15

  Both are owned by file descriptors, so a tracepoint program is detached when
  the process exits, even by crashing. Disposing the `TracepointAttachment`
  detaches it sooner.
- **tracefs:** nBPF reads tracefs (`/sys/kernel/tracing`, or
  `/sys/kernel/debug/tracing`) but never mounts it. Containers usually start
  without it, and attaching then fails with the `mount` command to run.
- **Tests** (`TracepointAttachTests`):
  - The `tracepoint-count.bpf.o` fixture counts `getpgid(pid)` calls that pass
    a magic pid no process has, so every count is exact. The test checks that
    the count matches the calls while attached and stops after detaching,
    through `Auto` and through the forced ioctl.
  - Two programs share one tracepoint.
  - `Auto` picks a link exactly when a forced link works.
  - The phase 1 clang sample attaches by its section name alone, and a real
    `execve` runs it.
  - Bad section names, unknown tracepoints and path-like names are refused
    before anything reaches the kernel.

  Filtering on the caller's thread id instead doesn't work: containers have
  their own PID namespace, and `bpf_get_current_pid_tgid()` reports the
  root-namespace id. Both kernels pass: 6.18 through the link and the ioctl,
  and 5.4.302 in QEMU, where the ioctl is the only path.

Kprobes:

- **Attaching:** `BpfProgram.AttachKprobe()` takes the probe from the `SEC()`
  name, as libbpf does:
  - `SEC("kprobe/do_sys_openat2")` probes the function's entry
  - `SEC("kprobe/do_sys_openat2+0x10")` probes an offset into it
  - `SEC("kretprobe/do_sys_openat2")` probes its return

  `AttachKprobe(function, offset)` and `AttachKretprobe(function)` name one
  explicitly.
- **Under the hood:** the probe is created through the kernel's kprobe perf PMU
  (4.17+; its type is read from `/sys/bus/event_source/devices/kprobe`), not by
  writing to tracefs, so kprobes need no tracefs. The program goes on the
  resulting perf event exactly as a tracepoint program does: a `BPF_PERF_EVENT`
  link on 5.15+, the two ioctls before. Tracepoints, kprobes and uprobes share
  `PerfEventAttachMechanism` (`Auto`, `Link`, `Ioctl`). The probe exists only as long as its perf event, so
  it disappears with the process.
- **Errors:** an unknown, inlined or blacklisted function is refused by the
  kernel. The error names the function and points at
  `available_filter_functions`.
- **Tests** (`KprobeAttachTests`):
  - The `kprobe-count.bpf.o` fixture probes the `getpgid` syscall wrapper
    (`__x64_sys_getpgid` / `__arm64_sys_getpgid`). That wrapper only gets a
    pointer to the caller's saved registers, so the program reads the real
    argument through it with `bpf_probe_read_kernel`. On 5.4 that helper is
    rewritten to `bpf_probe_read`.
  - The entry probe counts the magic-pid calls exactly. The return probe sees
    them fail with `-ESRCH`. Both stop counting after detaching, through `Auto`
    and through the forced ioctl.
  - An unknown function names itself in the error.
  - `Auto` picks a link exactly when a forced link works.
  - Section-name parsing has its own cases, offsets included.

  Both kernels pass: 6.18 through the link and the ioctl, and 5.4.302 in QEMU
  through the ioctl, where the `bpf_probe_read` rewrite also runs.

Uprobes:

- **Attaching:** `BpfProgram.AttachUprobe(binary, function)` probes a function
  in an executable or shared library, optionally at an offset into it.
  `AttachUretprobe(binary, function)` probes its return, and
  `AttachUprobeAtOffset` takes a raw file offset for binaries without symbols.
  `AttachUprobe()` takes the probe from libbpf's section names:
  `uprobe/<path>:<function>[+<offset>]` or `uretprobe/<path>:<function>`. Plain
  `SEC("uprobe")` and `SEC("uretprobe")` load too, for programs attached by
  hand.
- **Which file:** a binary without a slash (`uprobe/libc.so.6:malloc`) is searched for as libbpf does, in
  `LD_LIBRARY_PATH` and the library directories for a shared library and in `PATH` for a program; the same for USDT.
- **Which processes:** a probe fires in every process that maps the binary,
  unless `processId` limits it to one.
- **Under the hood:** it's the kprobe route with the uprobe perf PMU (4.17+):
  the binary's path and a file offset instead of a function name. The function
  is found by nBPF's own small ELF symbol resolver. It reads `.dynsym`, then
  `.symtab` for what isn't exported, and computes
  `st_value − sh_addr + sh_offset`, as libbpf does. A bare name picks the
  default symbol version over compat ones, then global over weak over local,
  and is refused if that leaves two addresses; `function@VERSION` selects a
  version. It reads only the headers, symbol and version tables, not the whole
  file. IFUNCs are refused with an explanation, since the symbol is the
  resolver, not the code that runs. What the binary says of sizes and indices
  (sections, symbols, USDT notes) is checked against the file before it is
  used, so a damaged or crafted one is an `InvalidDataException`, not a huge
  allocation.
- **Lifetime:** the probe disappears with the process, like a kprobe.
- **Tests:**
  - `ElfSymbolsTests` checks the resolver against the checked-in BPF fixture,
    cross-checked with Nbpf.Elf's own reading of it, and the choice between
    symbols of one name against hand-built files.
  - `CraftedElfTests` writes binaries with one size or index wrong each
    (a symbol in a section that is not there, a symbol table or notes larger
    than the file, note sizes that overflow) and checks each is refused.
  - `UprobeAttachTests` probes `getpgid` in the libc the test process has
    mapped, and calls it with yet another magic pid. The entry count is exact,
    and the uretprobe sees `-1`, through `Auto` and the forced ioctl.
  - A probe filtered to another process never sees this one's calls, and one
    filtered to this process counts them all.
  - An unknown function is refused before the kernel is involved.

  On 6.18 under Apple `container`, the whole Linux suite passes, 270 of 270,
  through the link path.

Many functions at once (kprobe_multi and uprobe_multi):

- **Attaching:** `BpfProgram.AttachKprobeMulti(pattern)` puts a kprobe program
  on every traceable kernel function that matches (`*` and `?`), and
  `AttachKprobeMulti(functions, cookies)` on the ones listed, each with its own
  `bpf_get_attach_cookie` value (5.15). `AttachKretprobeMulti` is the returns.
  `AttachUprobeMulti(binary, pattern)` and `AttachUprobeMulti(binary,
  functions, cookies)` do the same for the functions of an executable or
  library, optionally in one process; `AttachUretprobeMulti` is the returns.
  `AttachKprobeMulti()` and `AttachUprobeMulti()` take the functions from
  libbpf's section names: `kprobe.multi/<pattern>`,
  `kretprobe.multi/<pattern>`, `uprobe.multi/<path>:<pattern>` and
  `uretprobe.multi/<path>:<pattern>`.
- **Mechanism** (`MultiProbeMechanism`): one `kprobe_multi` (5.18, with
  `CONFIG_FPROBE`) or `uprobe_multi` (6.6) link where the kernel has it, and a
  kprobe or uprobe for each function otherwise. The attachment does the same
  either way. A program loaded for a multi link can be attached no other way, so
  forcing `PerProbe` for one is refused.
- **Patterns of kernel functions** are resolved as libbpf resolves them, and
  the link is given addresses, not names: from tracefs's
  `available_filter_functions_addrs` (6.5), or before it the symbols of
  `/proc/kallsyms` whose names `available_filter_functions` lists. The kernel
  does not find every listed name again by name, and one miss would fail a
  broad pattern's whole link. A list of names stays names; so does a pattern
  where the addresses cannot be read (`kptr_restrict`, no tracefs).
- **Loading:** an object's `.multi` programs are loaded for the link where the
  kernel has it; `BpfProgram.LoadKprobeMulti` and `LoadUprobeMulti` do it for
  hand-assembled ones.
- **Sessions:** a `kprobe.session` (6.12) or `uprobe.session` (6.13) program runs on entry to a function and again on its return, from one link:
  attach it with `AttachKprobeMulti` or `AttachUprobeMulti` (`LoadKprobeSession` and `LoadUprobeSession` load hand-assembled ones). Returning 1 on
  entry skips the second run. There is no fallback to a probe per function, also for a program opened from a pin without its section name: the kernel
  says nothing of what it was loaded for, so the loader asks it for a session link on a function and a file that do not exist.
- **Tests** (`MultiProbeAttachTests`): entries, returns and cookies counted
  exactly, by section, by pattern and by list, through the link and a probe for
  each function. The programs count the calls of a thread the test names:
  `bpf_get_current_pid_tgid` gives the root PID namespace's ids, which a test
  in a container does not see. The resolution of a pattern into addresses is
  tested on written lists, and in the kernel on its `bpf_fentry_test` functions.

USDT probes:

- **Attaching:** `BpfProgram.AttachUsdt(binary, provider, name)` attaches a
  kprobe-type program to every place the probe is compiled into an executable or
  shared library, in every process or in one, with a cookie of the program's
  own. `AttachUsdt()` takes the probe from the section name,
  `usdt/<path>:<provider>:<name>`; both take the process id, then the cookie,
  then the mechanism.
- **What the loader does,** as libbpf's `usdt.c`: it reads the
  `.note.stapsdt` notes (prelinked and position-independent binaries, probe
  semaphores), parses each place's argument specs for x86_64 or arm64
  (register, constant, memory at a register and offset, and base plus scaled
  index), and writes them into the object's `__bpf_usdt_specs` map, which
  libbpf's `usdt.bpf.h` (and a C# `[Usdt]` program) reads. Programs find their
  spec by attach cookie (5.15) or, before it, by address in
  `__bpf_usdt_ip_to_spec_id`. It uses a `uprobe_multi` link where the program was
  loaded for one, and uprobes otherwise. Whether the kernel has cookies, which
  is also what the object's `LINUX_HAS_BPF_COOKIE` is given, is probed as
  libbpf probes it and not read off the version, so a backport counts.
- **libbpf versions:** objects built against the `usdt.bpf.h` of libbpf 0.8 to
  1.6 (a 208-byte `struct __bpf_usdt_spec`) and of libbpf 1.7 and newer (304
  bytes, with the index register and scale of an indexed argument) are both
  read; the size of the map's values says which, and another size is refused
  at load. The older header cannot read an indexed argument, whoever loads it:
  its `bpf_usdt_arg` returns `-EINVAL` for that one.
- **Limits** are the kernel's and libbpf's: without BPF cookies, a probe in a
  shared library can only be attached in one process (its addresses differ from
  process to process), and two attachments of one object cannot be at the same
  address. The loader says so.
- A program opened from a pin takes no new USDT attachment: the specs belong to
  the object that was loaded.
- **Tests** (`UsdtAttachTests`): the notes and argument specs of both
  architectures, both layouts of the spec byte for byte, and live runs against
  `usdt-target.so` with two fixtures built against libbpf's own `usdt.bpf.h`,
  that of 1.6 (`usdt.bpf.o`) and that of 1.7 (`usdt-1.7.bpf.o`). The live runs
  are x86_64 only.

Replacing an attached program:

- `attachment.Update(program)` puts another program where the attachment's is,
  and `BpfLink.Update(program, expected)` does it for a link opened from a pin
  (optionally only if it still runs `expected`).
- A bpf_link uses `BPF_LINK_UPDATE` (5.7): cgroup, XDP, TCX and netkit links take it.
  An attachment that is no link replaces in its own way: cgroup with
  `BPF_F_REPLACE` (5.6; before it the new program is attached before the old
  one is detached, so both run for a moment, and if the old one cannot be
  detached the new one is taken off again and the update fails), XDP over
  netlink with
  `XDP_FLAGS_REPLACE` naming the old program (5.7; before it a plain replace),
  and tc by replacing the `cls_bpf` filter.
- Perf-event, tracing and probe attachments keep their program, and say so:
  attach the new one, then dispose the old.

cgroups:

- **Attaching:** `BpfProgram.AttachCgroup(path)` attaches a cgroup program to
  a cgroup v2 directory, at the hook its `SEC()` name gives.
  `AttachCgroup(path, attachType)` names the hook explicitly. The program runs
  for every process in that cgroup or below it (for socket hooks, every socket
  such a process created). It returns 1 to allow and 0 to deny, which the
  caller sees as `EPERM` (cgroup_skb: a dropped packet).
- **Hooks** (`CgroupAttachType`): every one, with libbpf's section names. A hook
  newer than 5.4 says the release it needs where the kernel lacks it.

  | Program type | Sections |
  |---|---|
  | cgroup_skb | `cgroup_skb/ingress`, `cgroup_skb/egress`; `cgroup/skb`, whose direction is given to `AttachCgroup` |
  | cgroup_sock | `cgroup/sock_create` (or `cgroup/sock`), `cgroup/post_bind4`, `cgroup/post_bind6`, `cgroup/sock_release` (5.9) |
  | cgroup_sock_addr | `cgroup/bind4`, `bind6`, `connect4`, `connect6`, `sendmsg4`, `sendmsg6`, `recvmsg4`, `recvmsg6`; `getpeername4`, `getpeername6`, `getsockname4`, `getsockname6` (5.8); `connect_unix`, `sendmsg_unix`, `recvmsg_unix`, `getpeername_unix`, `getsockname_unix` (6.7) |
  | cgroup_device | `cgroup/dev` |
  | cgroup_sysctl | `cgroup/sysctl` |
  | cgroup_sockopt | `cgroup/getsockopt`, `cgroup/setsockopt` |
  | sock_ops | `sockops` (4.13) |

  A program is loaded with its hook as `expected_attach_type`, which
  cgroup_sock_addr programs can't load without. `BpfProgram.LoadCgroup(hook,
  insns)` does the same for hand-assembled programs, and `Load` refuses
  cgroup_sock_addr. cgroup_sock and cgroup_sock_addr programs attach only at
  the hook they were loaded for. `AttachCgroup` refuses any other hook, and any
  program whose type the hook doesn't take. `BpfProgram.CgroupAttachType`
  says which hook a program was loaded for.
- **Two mechanisms**, as with XDP:
  - a **bpf_link** (`BPF_LINK_CREATE` on the cgroup's fd, 5.7+), the default
    where it exists. It goes away with the process.
  - **`BPF_PROG_ATTACH`** with `BPF_F_ALLOW_MULTI`, used automatically before
    5.7. It belongs to the cgroup, so it stays after the process exits until
    it's detached or the cgroup is removed.

  `CgroupAttachment.DetachesOnProcessExit` says which one you got.
  `BPF_F_ALLOW_MULTI` keeps programs other tools attached, such as systemd's.
  To detach, `BPF_PROG_DETACH` needs the program's fd, so the attachment keeps
  the program's handle open until it's disposed.
- **Duplicates differ by mechanism:** two links may carry the same program, but
  `BPF_PROG_ATTACH` refuses it a second time (`EINVAL`), and the error says so.
- **Tests** (`CgroupAttachTests`):
  - The `cgroup-drop.bpf.o` fixture drops and counts UDP to port 13133. It
    reads the headers with `bpf_skb_load_bytes`, which works on 5.4.
  - Each test makes a throwaway child cgroup and moves the test process into
    it just long enough to create one socket. Sockets belong to their
    creator's cgroup for life, so that socket stays in the test cgroup, and
    sockets created elsewhere are the control.
  - Egress: the cgroup's socket is dropped and counted exactly, while the
    control socket's datagram arrives.
  - Ingress: a receiver in the cgroup gets nothing.
  - Both work again after detaching, through `Auto` and the forced
    `BPF_PROG_ATTACH`.
  - `Auto` picks a link exactly when a forced link works.
  - `BPF_PROG_ATTACH` refuses a duplicate.
- **Tests of the other hooks** (`CgroupHookTests`): the `cgroup-hooks.bpf.o`
  fixture has one program per hook. Each acts only on something nothing else
  in the suite touches, and counts exactly what it acted on. Each test runs
  through `Auto` and the forced `BPF_PROG_ATTACH`:
  - sock_create denies `IPPROTO_RAW` sockets created in the cgroup and marks
    every other one (`SO_MARK`).
  - post_bind4 and bind4 each deny one port. When post_bind denies a bind, 5.4
    keeps the port held until the denied socket closes, so the test closes it
    before the control socket binds that port.
  - connect4 and connect6 redirect a connect to another port. connect6 skips
    where `::1` is unavailable, as in Docker without IPv6.
  - sendmsg4 redirects a datagram.
  - recvmsg4 rewrites the source port a receiver sees.
  - The device program denies opening `/dev/full`.
  - The sysctl program counts reads of `kernel.domainname` and denies writes
    to it.

  Each check compares the cgroup with a control outside it, and runs again
  after detaching.
- **Tests of the newer hooks** (`CgroupNewerHookTests`): sock_release, the name
  hooks of sockets and peers, the unix ones and the socket option ones, and a
  program replaced while attached.

  Moving the process into a test cgroup moves all its threads, so both cgroup
  test classes share one xunit collection and run one test at a time.

  The kernels need `CONFIG_CGROUP_BPF`. Kata's config has it, but 5.4's x86
  defconfig doesn't, so `eng/kernel/nbpf.config` now turns it on. Both kernels
  pass: 6.18 through the link and `BPF_PROG_ATTACH`, and 5.4.302 in QEMU
  through `BPF_PROG_ATTACH`.

tc:

- **Attaching:** `BpfProgram.AttachTc("eth0")` attaches a tc (`SchedCls`)
  program to the interface's ingress or egress, whichever its `SEC()` name gives
  (`tc/ingress`, `tc/egress`, or the `tcx/` spellings). Plain `SEC("tc")` and
  `SEC("classifier")` also load as tc programs, but name no direction, so they
  need `AttachTc(name, TcAttachType)`. There's also an interface-index overload.
  The program returns `TC_ACT_OK` (0) to pass a packet or `TC_ACT_SHOT` (2) to
  drop it, which means the same under both mechanisms.
- **Two mechanisms**, as with XDP:
  - a **TCX link** (`BPF_LINK_CREATE` with `BPF_TCX_INGRESS`/`EGRESS`, 6.6+),
    the default where it exists. It goes away with the process.
  - **netlink**, used automatically before 6.6: make sure the interface has a
    `clsact` qdisc, then add a direct-action `cls_bpf` filter, as `tc qdisc add
    … clsact` and `tc filter add … bpf da` do. The filter belongs to the
    interface and stays after the process exits, until it's deleted.

  `TcAttachment.DetachesOnProcessExit` says which one you got.
- **Order:** a TCX attach takes a `BpfAttachOrder` (first, before or after another
  program or link, an expected revision), as netkit does.- **Detaching a netlink filter:** the kernel chooses the filter's handle and
  priority, and echoes them back (`NLM_F_ECHO`), so disposing deletes exactly
  that filter. The `clsact` qdisc stays, since other filters may hang off it. A
  kernel without `clsact` or `cls_bpf` gets an error naming the missing config
  option.
- **Tests:**
  - `TcNetlinkTests` checks the `clsact`, filter and delete messages byte for
    byte, and the parsing of the echo.
  - `TcAttachTests` uses the `tc-drop.bpf.o` fixture, which drops UDP to port
    13134 on `lo`. Egress and ingress are each dropped with an exact count
    while another port flows, then work again after detaching, through `Auto`
    and forced netlink. `Auto` picks TCX exactly when a forced TCX attach works.
    Adding the `clsact` qdisc briefly takes `lo` down, dropping whatever any
    other test sends over loopback right then, so `TcAttachTests` runs in an
    xunit collection with parallelization disabled: alone, after the rest.

  Both kernels pass: 6.18 through TCX and netlink, and 5.4.302 in QEMU through
  netlink.

netkit (6.7, `CONFIG_NETKIT`):

- **Attaching:** `BpfProgram.AttachNetkit("nk0")` puts a tc (`SchedCls`) program on the
  end of the pair its section names (`netkit/primary`, `netkit/peer`), through the pair's
  primary device; an overload takes the end. The link updates, pins and takes a
  `BpfAttachOrder` as a TCX link does. A C# program is written with `[Netkit]` (`Peer =
  true` for the peer's end) and returns a `NetkitAction`.
- **Tests:** `NetkitAttachTests` and `KernelNetkitTests` make a netkit pair over
  rtnetlink and send frames across it; they are skipped where none can be made.
fentry/fexit:

- **Loading:** an fentry/fexit program is loaded *for* one kernel function: the
  kernel checks every argument access against that function's BTF prototype.
  So `BpfObject.Load` resolves `SEC("fentry/<function>")` or
  `SEC("fexit/<function>")` against the running kernel's BTF
  (`/sys/kernel/btf/vmlinux`), and loads the program with that function's type
  id. The kernel BTF is parsed at most once per load, and shared with CO-RE.
  `BpfProgram.LoadTracing(type, function, insns)` does the same for
  hand-assembled programs, and `BpfProgram.TracingTarget` says what each
  program was loaded for.
- **In a module:** a function the kernel's BTF has not is looked for in the
  loaded modules' (`/sys/kernel/btf/<module>`), and the program is loaded with
  that module's BTF (`attach_btf_obj_fd`, 5.11); `SEC("fentry/<module>:<function>")`
  names the module, as libbpf does, and `vmlinux:` keeps to the kernel. The same
  holds for `fexit`, `fmod_ret`, `tp_btf` and LSM targets, `LoadTracing` and
  CO-RE: a type the kernel has not is relocated against the modules' own.
  Listing the modules' BTF needs `CAP_SYS_ADMIN`.
- **Attaching:** `BpfProgram.AttachTracing()` attaches it with
  `BPF_RAW_TRACEPOINT_OPEN`, as libbpf does. That works wherever fentry does
  (5.5+), and returns a file descriptor, so the program detaches when the
  process exits. There's no fallback to choose: before 5.5 there's no fentry
  at all.
- **Errors:**
  - Loading on 5.4 fails with `BpfFeatureUnsupportedException`, naming
    `BPF_PROG_TYPE_TRACING` and 5.5.
  - A function missing from the kernel's BTF is refused before loading, with
    its name.
  - A kernel without BTF gets an error naming `CONFIG_DEBUG_INFO_BTF`.
- **Tests** (`TracingAttachTests`):
  - The `fentry-count.bpf.o` fixture traces `bpf_fentry_test1`, which the
    kernel calls once per `BPF_PROG_TEST_RUN` of a tracing program (exposed as
    `TestRunTracing()`), so the counts are exact. fentry and fexit each count
    every run while attached and none after detaching.
  - A hand-assembled fentry program loads, attaches and reattaches.
  - An unknown function is refused.
  - On a kernel without fentry, the load reports what's missing.
  - Targets, kfuncs and CO-RE in a module (`ModuleAttachTests`,
    `KernelConntrackTests`) use conntrack, which `ci.yml`'s `linux-tests` job
    loads first; how each is found is also tested on BTF built in the test
    (`ModuleResolutionTests`, `CoreReloModuleTests`).

  On 6.18 the fentry tests run for real. On 5.4.302 in QEMU the probe says no,
  they skip, and the load reports "needs 5.5".

Pinning to bpffs ([DESIGN.md §9](DESIGN.md#9-deployment-and-privileges)): maps,
programs and links can be pinned and opened again, by this process or another.
Without a pin, `BpfProgram.List()`, `BpfObjectMap.List()`, `BpfLink.List()` and
`BpfBtfInfo.List()` say what the kernel holds, and `OpenById` opens one
(CAP_SYS_ADMIN; [DESIGN.md §4.6](DESIGN.md#46-attachment)). `InterfaceAttachments.Query`
says what is attached to a network interface, and `BpfQuery` what is attached to a
cgroup, network namespace, sockmap or lirc device (CAP_NET_ADMIN).

- **The file system** is usually mounted at `/sys/fs/bpf` (`BpfFs.DefaultPath`);
  where it isn't, `mount -t bpf bpf /sys/fs/bpf` mounts it. Pinning to or opening
  from a directory that isn't bpffs says so (nBPF checks the file system's magic,
  as libbpf does, since `BPF_OBJ_PIN` only says `EPERM`). bpffs refuses names with
  a `.`, and nBPF names the one that has it. `BpfFs.Unpin` removes a pin, and
  refuses a path that isn't on bpffs, a symbolic link from another file system to
  a pin included (it goes by the directory the name is in). Opening a pin needs
  `/proc`: `BPF_OBJ_GET` doesn't say whether it opened a map, a program or a link,
  and no other command does, so nBPF reads the fd's name from `/proc/self/fd`,
  and says so where `/proc` isn't mounted.
- **Maps:** `BpfObjectMap.Pin(path)`, `BpfMap<,>.Pin` and so on. They open with
  `BpfObjectMap.Open`, or as their typed views: `BpfMap<K,V>.Open`,
  `BpfPerCpuMap<K,V>.Open`, `BpfSequenceMap<V>.Open` and `BpfRingBuf<E>.Open`.
  Opening reads the map's type and sizes from the kernel
  (`BPF_OBJ_GET_INFO_BY_FD`) and refuses a view that doesn't fit them.
  `BpfMapAccess.ReadOnly` and `WriteOnly` open for less. An opened view or map
  owns its fd and is disposed by the caller. A typed view taken from a loaded
  object's map doesn't, and disposing it leaves the object's map open.
- **Maps from a descriptor:** the same classes also open from a `SafeHandle` of a
  map, one this process holds or was passed over a Unix socket (`SCM_RIGHTS`):
  `BpfObjectMap.Open(handle)`, `BpfMap<K,V>.Open(handle)` and so on. They check
  the same things as `Open(path)`, work on a duplicate (the caller keeps the
  handle) and keep the read-only or write-only of what was passed.
- **Programs:** `BpfProgram.Pin(path)` and `BpfProgram.Open(path, sectionName)`.
  The kernel keeps a program's type but not what it was loaded for, so a cgroup
  tracing or LSM program needs its section name to be attached again.
- **Links:** `XdpAttachment`, `TcAttachment`, `CgroupAttachment`,
  `TracingAttachment`, `RawTracepointAttachment`, `IteratorAttachment`, `StructOpsAttachment` and the perf-event attachments derive from
  `BpfAttachment`. One that is a bpf_link has `Pin(path)`: the program then stays
  attached however the process ends, and `Dispose` only gives up this process's
  hold. `BpfLink.Open(path)` opens it, `Detach()` detaches it (5.9+), and removing
  the pin once nothing else holds the link detaches it too. Pinning links needs
  5.7. The other mechanisms have no object to pin, and `Pin` says so: netlink XDP
  and tc filters and `BPF_PROG_ATTACH` cgroup programs already outlive the
  process, and the perf-event ioctls go with it.
- **On load:** a map whose definition says `pinning` (libbpf's
  `__uint(pinning, LIBBPF_PIN_BY_NAME)`, `[PinByName]` in C#) is pinned at
  `<BpfLoadOptions.PinRootPath>/<name>`, `/sys/fs/bpf` by default.
  `MapPinPaths` pins maps at other paths, `.data` and `.bss` included, and
  `ProgramPinPaths` pins programs. A map already pinned is used instead of a new
  one, with what it holds, when its type, key size, value size, max entries,
  flags and `map_extra` match (libbpf's check, with what the kernel and the
  loader add to a map allowed for), and refused otherwise. `BpfObjectMap.Reused`
  says which happened. Two loaders that start together both find no pin and both
  make the map; the one whose `BPF_OBJ_PIN` then finds the other's pin (`EEXIST`)
  closes its own map and reuses the other's, as libbpf does. A map pinned by name
  whose name is no file name (it has a `/`, or is `.` or `..`) is refused with
  `InvalidDataException`, since it would be pinned outside the root. A program
  pin is not reused, as in libbpf: something already pinned at a
  `ProgramPinPaths` path fails the load, so a loader that starts again unpins its
  programs first. A load that fails removes what it had pinned. As in
  libbpf, a map of maps taken from a pin keeps the inner maps it holds (the
  object's `values` are for a map the load makes), and a program array, made or
  taken, gets the load's programs.
- **The other map types** are pinned and taken again in the same way, and
  `BpfObjectMap.Open(path)` gives the typed view of each (`AsDevMap()` and the
  rest). An arena is mapped at the same address by every process, so one taken
  from a pin is mapped only when it was made with an address (`map_extra`;
  `[ArenaAddress]` in C#).
- **Without privileges:** a pin is made with mode 0600, so give another user
  access with `File.SetUnixFileMode` or `chown`, and search permission on each
  directory above it (systemd mounts `/sys/fs/bpf` 0700, and nBPF makes
  directories 0700). Then it depends on the kernel.
  **Before 5.19**, a nonzero `kernel.unprivileged_bpf_disabled` (the default where
  the kernel is built with `CONFIG_BPF_UNPRIV_DEFAULT_OFF`) refuses every
  `bpf(2)` command to a process without `CAP_BPF` (`CAP_SYS_ADMIN` before 5.8),
  opening a pin and reading a map included, passed descriptors too. **From 5.19**
  it only refuses creating maps and loading programs: the pin's file mode decides
  who opens a pin, and whoever is passed a descriptor uses it.
- **Tests:** `PinningTests` (with the `pinning.bpf.o` fixture), `LoadPinsTests`
  (what needs no kernel: pin paths and fd names), the pinned-link tests in each
  attach test class, `MapDescriptorTests`, and `UnprivilegedPinTests`, which starts
  a child process as uid 65534 against its own bpffs mount, and another that is
  passed map descriptors. No CI kernel before 5.19 boots with
  `kernel.unprivileged_bpf_disabled` set, so in the QEMU guest that test sets it
  to 2 for a second child and clears it again.

Programs on sockets, tunnels and netfilter. Each section loads, each program type has a feature probe, and each attaches the way its kind does, as
a `BpfAttachment` (a bpf_link can be pinned and replaced as above):

| Program type | Sections | Attach | Notes |
|---|---|---|---|
| sk_msg (4.17), sk_skb (4.14) | `sk_msg`, `sk_skb/stream_parser`, `sk_skb/stream_verdict`, `sk_skb/verdict` (5.13), `sk_skb` | `AttachSockMap(map)`; for a bare `sk_skb`, `AttachSockMap(map, SockMapAttachType)` | a bpf_link from 6.10, else `BPF_PROG_ATTACH` |
| socket filter | `socket` | `AttachSocket(socket)`, or `AttachReuseport(socket)` to choose within a `SO_REUSEPORT` group | `SO_ATTACH_BPF`; `SO_ATTACH_REUSEPORT_EBPF`, the return value being the socket's index |
| sk_reuseport (4.19) | `sk_reuseport`, `sk_reuseport/migrate` (5.14) | `AttachSocket(socket)` | `SO_ATTACH_REUSEPORT_EBPF`; the socket has `SO_REUSEPORT`; detaching needs 5.3 |
| sk_lookup (5.9) | `sk_lookup` | `AttachSkLookup()` | a bpf_link on a network namespace |
| flow_dissector (4.20) | `flow_dissector` | `AttachFlowDissector()` | a bpf_link from 5.8, else `BPF_PROG_ATTACH` (this namespace only) |
| netfilter (6.4) | `netfilter` | `AttachNetfilter(family, hook, priority)` | a bpf_link; IP defragmentation from 6.6 |
| LWT (4.10), SRv6 `End.BPF` (4.18) | `lwt_in`, `lwt_out`, `lwt_xmit`, `lwt_seg6local` | `AttachLwtRoute(destination, interface)`; `alongside:` the programs of the other hooks | adds a route that runs up to one program of each of `lwt_in`, `lwt_out`, `lwt_xmit` (or one `lwt_seg6local`) and removes it on dispose; it never replaces a route |
| lirc_mode2 (4.18) | `lirc_mode2` | `AttachLirc("/dev/lirc0")` | `BPF_PROG_ATTACH` |

**What replaces what.** A bpf_link and a route are exclusive; the older mechanisms are not:

- `BPF_PROG_ATTACH` on a sockmap replaces the program the map has in that part, without saying so (a part a link holds refuses it, and a link
  created over a program attached this way replaces it). On a flow dissector it replaces too, from 5.8; before, a second one is refused. Disposing
  detaches only the attachment's own program, except before 5.8 on sockmaps and flow dissectors, where the kernel removes whatever is there.
- A socket has one filter and a reuseport group one program: attaching replaces, and disposing removes whatever is there by then. The kernel has no way
  to detach one program only, or to ask which is attached.
- A lightweight tunnel attachment names its programs uniquely in the route, and disposing removes the route only while it still has them: one replaced
  with `ip route replace` stays. IPv4 is compared by the kernel as it removes; IPv6, whose removal ignores what a route runs, is read back first.

The C# programs of each are loaded and attached in the kernel by `KernelProgramTypeTests`; the loader's attach paths are also tested from C objects, on
every kernel from 5.4, by `LwtAttachTests` and `NetworkAttachTests`. The numbers of the UAPI headers these use (netlink routes and encapsulations,
socket options, netfilter families and hooks) are generated by `eng/gen-net-constants.cs` into `Network/NetworkConstants.g.cs`, which CI checks.

The other tracing, hook and interface program types. `BpfObject.Load` reads each
from its section, as libbpf spells it; `BpfProgram` has the way to attach or run
it, and `TypedPrograms.Tracing.cs` a typed wrapper. A kernel too old for one is
told the release it needs (`BpfFeatureUnsupportedException`).

| Program | Sections | Since | Host side |
|---|---|---|---|
| Raw tracepoint | `raw_tp/`, `raw_tracepoint/` (`.w` writable) | 4.17 (5.2) | `AttachRawTracepoint()` |
| BTF tracepoint | `tp_btf/` | 5.5 | `AttachTracing()` |
| fmod_ret | `fmod_ret/`, `fmod_ret.s/` | 5.7 | `AttachTracing()` |
| LSM | `lsm/`, `lsm.s/` | 5.7 | `AttachTracing()` |
| lsm_cgroup | `lsm_cgroup/` | 6.0 | `AttachCgroup(path)` |
| Iterator | `iter/`, `iter.s/` | 5.8 | `AttachIterator(options)` |
| Syscall | `syscall` | 5.14 | `RunSyscall(ref context)`, which returns the program's `int` |
| perf_event | `perf_event` | 4.9 | `AttachPerfEvent(options)` |
| struct_ops | `struct_ops/`, `struct_ops.s/`; `.struct_ops`, `.struct_ops.link` | 5.6 | `BpfObject.StructOps[name].Attach()` |
| freplace | `freplace/`, `freplace` | 5.6 | `AttachFreplace()` |
| fentry, fexit on a BPF program | `fentry/`, `fexit/` | 5.5 | `AttachTracing()` |

- **Programs on programs.** `BpfLoadOptions.AttachTargets` says, by the object's
  program name, which loaded program (and which function of it, by default the one
  the section names) an freplace program replaces or an fentry or fexit program
  traces, as `bpf_program__set_attach_target` does; the loader finds the function
  in that program's BTF. The function is a global one (an XDP or tc program's own
  is); the kernel compares an freplace program's signature with it. An freplace
  program is a bpf_link; from 5.10 it can be attached again, and also to the same
  function of another program (`AttachFreplace(target, function)`). fentry and
  fexit on a program attach once per load. The kernel refuses fmod_ret on a BPF
  program, and takes no replacement of a function it traces.
- **LSM** programs run only where `bpf` is among the active security modules.
  The kernel loads and attaches them elsewhere too, so the attach reads
  `/sys/kernel/security/lsm` and fails there instead of never running.
- **Iterators** are a link (`IteratorAttachment`); `Open()` is one walk as a
  `Stream`, with `ReadAllText()` and `ReadAll<T>()`. `IteratorOptions` names the
  map of an element iterator (5.9), one thread or process for the task
  iterators, or the cgroup a cgroup iterator starts at (6.1, checked in the
  kernel's BTF first, since an older kernel would ignore it and walk everything)
  and how it walks from there (`CgroupIteratorOrder`; its immediate children from 7.0).
- **perf_event** programs go on perf events the loader opens (every online CPU,
  one CPU or one thread; period or frequency) or one the caller opened, by a
  link (5.15) or the ioctl.
- **struct_ops:** the object's variables name the programs that implement each
  member, and set the data members. Members are matched by name with the running
  kernel's `bpf_struct_ops_<structure>`, so `tcp_congestion_ops`, `sched_ext_ops`
  and any other structure the kernel registers from BPF work alike, a module's too
  (found in its BTF, 6.9). Each `Attach` makes a map and,
  from 6.4, a link, which goes with the process; before 6.4, on 6.4 and 6.5 for
  a structure they cannot link (one without `validate` and `update`), or with
  `StructOpsAttachMechanism.Map`, the registration stays until disposed. Linux
  5.10.276 panics when TCP first calls into a registered congestion control where
  the SRSO mitigation (AMD) or the indirect target selection one (Intel) is on: a
  kernel bug.
- **Tests:** `TracingProgramTypeTests` (hand-assembled, every type, with the
  release each is refused before), `StructOpsTests` (a clang object) and
  `TypedProgramTests` in the loader's project, `ProgramOnProgramTests` (clang
  objects, programs on programs) and `IteratorOptionsTests` there;
  `KernelTracingProgramTests` runs each compiled program type in a real kernel.

Deferred, by decision: the probes of
[DESIGN.md §4.5](DESIGN.md#45-feature-probes) that only matter once their
consumer exists (`bpf_link`, TCX). The attach code's `EINVAL` fallbacks already do their job
without them. Also deferred: XDP on a physical NIC, since neither CI nor the
dev container has one.
Not yet started:
the design-time tooling described in DESIGN.md (the attach surface, the
kernel-types generator for host code, the verifier analyzer); of its source
generators only the skeleton generator has a first slice (below). Programs are
hand-assembled, loaded from an object clang compiled, or compiled from C# by the
compiler of the next section.

### C# → BPF compiler (parallel track)

A C# → BPF compiler is a parallel track alongside phase 4 and later, planned in
[COMPILER.md](COMPILER.md) and
[DESIGN.md §11.1](DESIGN.md#111-parallel-track-compiling-c-to-bpf). Its
milestones M0 to M6 are done, M7 is mostly done, M8, M9, M11 and M12 are done on 6.8, 6.18 and 5.15 (and the compiled-program tests pass on CI's 7.0 runner kernel), and M13 is done:

- **`Nbpf.Kernel`**, the authoring surface programs are written against:
  `[BpfObject]`, `[Xdp]` (with `Frags = true` for `xdp.frags`), `[Tracepoint]`, `[Kprobe]` and the other probe attributes (below), `[Fentry]`, `[Fexit]` and
  `[MaxEntries]`; typed `ArrayMap<K,V>`, `HashMap<K,V>` (and `PerCpuArrayMap`, `PerCpuHashMap`, `LruHashMap`, `LruPerCpuHashMap`: the host reads a per-CPU map with `AsPerCpu`; `LpmTrieMap`, for longest-prefix match; and `QueueMap` and `StackMap`), `[PinByName]` to pin one, whose lookups return a
  `MapValue<V>` that must be checked with `IsNull`; `Bpf.*` helper stubs (see "Helpers" below); the flags, modes and levels they take are generated enums (`RedirectFlags`, `AdjRoomMode`, ...), as are the flags of a map `Update` (`MapUpdateFlags`) and of a ring buffer's `Output`, `Submit` and `Discard` (`RingbufFlags`), what an XDP program returns (`XdpAction`), what a traffic control program returns (`TcAction`), what a netkit program returns (`NetkitAction`) and what a map is created with (`MapCreateFlags`, set by `[MapFlags]`); `Atomic.*`; `XdpContext`, `XdpAction`, `SkBuffContext` (every field of `__sk_buff`, arrays, `sk`, the flow keys and the metadata before the packet included, generated from the UAPI header like the other contexts) and `TcAction` (a `[Tc]` program, or `NetkitAction` for a `[Netkit]` one), `KprobeContext` (a `[Kprobe]` or `[Kretprobe]` program: `ctx.Arg0` to `Arg5`, `ctx.ReturnValue`, portable between x86_64 and arm64 by a CO-RE "field exists" relocation), `FentryContext`, `FexitContext`, and a bounds-checked `Packet`
  cursor, `ctx.Data` and `ctx.DataEnd` for `unsafe` code, the `EtherType` and `IpProto` numbers, and headers that are generated (below). The maps and helpers are stubs that
  throw on the host. The packet cursor, headers and atomics run on the host, which
  is how their layouts are tested.
- **`Nbpf.Compiler`**, a console program with five commands (`dump`, `ir`, `asm`, `obj` and `verify`, each
  described below), and the IL reader behind the first (M1). The reader reads an assembly from its file without loading it:
  every method's instructions with their operands decoded, signatures and locals as
  types, custom attributes with their arguments, exception regions, and the
  source line of each statement from the portable PDB. Tokens are resolved to
  names, and followed into the other assemblies found next to the input
  (`Nbpf.Kernel`, for a fixture) where they are defined. References into the
  framework stay symbolic. `dump` prints all of it:

  ```bash
  dotnet run --project src/Nbpf.Compiler -c Release -- dump <assembly.dll> [--ref <dir>]... [--type <text>] [--method <text>] [--no-il]
  ```

  For example, `dump tests/Nbpf.Compiler.Fixtures/bin/Release/net10.0/Nbpf.Compiler.Fixtures.dll --method Filter`
  prints the XDP fixture's IL with each statement's source line. Its tests compare the reader
  against the runtime's own reflection over the fixtures and four larger assemblies,
  rather than against ILSpy as the plan first said.

  The front end (M2) turns each `[BpfObject]` into SSA IR (`ir` command):

  ```bash
  dotnet run --project src/Nbpf.Compiler -c Release -- ir <assembly.dll> [--ref <dir>]... [--type <text>] [--method <text>]
  ```

  It prints each program's IR, with the C# line of each statement and what every
  pointer points into (the context, the packet, the stack, a map value that is
  known to be non-null, or one a lookup returned and nothing has checked). It
  inlines the header getters, turns `Packet.TryRead`, the map calls and `Atomic.*`
  into IR operations, and keeps a struct local in a stack slot. A map lookup used
  without a null check is a compile error at the C# line, in MSBuild's format:

  ```
  NullChecks.cs(87,9): error NBPF1001: possible null dereference: reading Value of the result of counts.Lookup() on a path where it may be null; add a null check after the lookup (if (!value.IsNull) ...).
  ```

  Its tests run the compiled IR of 18 control-flow functions in an IR interpreter against
  the real C# methods, and check the null-check rule against C# programs that mark their
  own expected error lines.

  The restriction checker (M3) runs first, over each program and everything it calls,
  and reports every construct BPF cannot express as one named rule with the fix:
  allocation (NBPF2001), floating point (2002), exceptions and checked arithmetic
  (2003), virtual calls, delegates and function pointers (2004), calls that are not
  allowed, which is anything outside `Nbpf.Kernel` and your own static methods, or a program method (2005),
  strings, objects, arrays (2006), a bad signature or more than five register
  arguments (2007), recursion (2008), a stack over 512 bytes (2009), static state that
  is not the object's own (2010), copying a struct by value (2011), and `stackalloc`,
  `typeof` and the like (2012). Declaration mistakes are NBPF3001 to 3003, 3005 and 3007 to 3010 (3008: a `[BpfObject]` class that is not static; 3009: a name that would mean two things, such as two programs of one name; 3010: a static property where a field belongs), and a parameter the compiler cannot check is the warning NBPF3006. For example:

  ```
  Restrictions.cs(165,9): error NBPF2008: recursion is not supported (Factorial calls Factorial): the verifier must bound the stack. Use a bounded loop.
  ```

  The stack check adds up struct locals and map-call scratch along the deepest call chain
  (`ir` prints each function's frame; the backend, below, adds register spills). Every rule has a
  negative fixture in `tests/Nbpf.Compiler.NegativeFixtures` that marks the line it must be
  reported on, and a test fails if any diagnostic code lacks one.

  The backend (M4) compiles the IR to BPF instructions: instruction selection for ISA v3, phi copies,
  linear-scan register allocation with spills (R1 to R4 for short-lived values, R6 to R9 for those that
  live across a call), stack layout, and the verifier-shaped bounds check for a packet read.
  `asm` prints the result in `llvm-objdump` style, with the relocations the object writer turns into an object:

  ```bash
  dotnet run --project src/Nbpf.Compiler -c Release -- asm <assembly.dll> [--type <text>] [--method <text>] [--lines]
  ```

  For the XDP fixture it prints 69 instruction slots (clang's version is 38) beginning
  `w2 = *(u32 *)(r1 + 0x0)` / `w1 = *(u32 *)(r1 + 0x4)`, loading `data` and `data_end`, and counting
  the drop with `lock *(u64 *)(r1 + 0x0) += r2`. There is no kernel on a Mac, so the tests run the code on an eBPF
  interpreter that is as strict as the verifier about registers, stack alignment and packet bounds:
  the compiled `Filter` and clang's agree on every truncation of three frames and on 4,000 random ones;
  23 integer functions give the CLR's answers; and the disassembler matches `llvm-objdump`
  on 231 real instructions. Whether a kernel accepts the code is milestone M6.

  The object writer (M5) assembles the compiled functions into an ELF object in clang's shape: a section
  per program section name, `.text` for what the programs call, `.rodata`, `.data` and `.bss` for globals,
  `.maps` with BTF map definitions, `license`, `.BTF` and `.BTF.ext` (function and C# line info), and the
  relocations for maps, globals and calls.

  ```bash
  dotnet run --project src/Nbpf.Compiler -c Release -- obj <assembly.dll> [--out <dir>] [--type <text>]
  ```

  writes `XdpDrop.bpf.o` and its siblings. The tests read them back with `Nbpf.Elf`, `Nbpf.Btf` and the
  `.BTF.ext` reader, then run them through `Nbpf.Core`'s own map planner and linker. For the XDP fixture the
  planner builds the same maps from our object as from clang's, and the linked programs agree with clang's
  on every frame; a program that calls another links to one instruction stream that gives the CLR's
  answers.

  Loading (M6) is tested in the kernel: `KernelXdpTests` and `KernelProgramTests` load each compiled
  fixture with `BpfObject.Load`, so the verifier reads it, and run it with `BPF_PROG_TEST_RUN`. The XDP
  counter gives clang's answers on 11 frames and every truncation of three; the other fixtures (odd-offset
  fields, atomics, globals in all three data sections, values held across BPF-to-BPF calls) match a C# model.
  All 26 pass on a 6.8.12 kernel (locally, in Apple's `container`) and on 5.15.227, the compiler's floor,
  in QEMU (the **Live kernels** workflow), and the verifier rejects the object when the bounds check is
  loosened. They skip off Linux. The loader sends the kernel the compiler's BTF, and every fixture loads with it
  (`KernelObjectBtfTests`); names C# writes that no kernel takes (a local function's) are made identifiers. Run the tests with `TEST_PROJECT=tests/Nbpf.Compiler.Tests eng/test-linux.sh --filter
  Category=Kernel`.

  The helper table (M7) is generated from the kernel's own headers: `eng/fetch-uapi.sh` downloads `bpf.h` at every
  release from 3.19 to 6.18, and `dotnet run eng/gen-helpers.cs` writes all 211 helpers with their ids, prototypes
  and the release that added each into `src/Nbpf.Compiler/Helpers`, plus a `Bpf.*` stub for the 20 whose
  arguments and result are integers. Which program types may call a helper is not in any header, so
  `eng/gen-helper-probes.sh` measures it on a running kernel (`eng/helper-probes`; recorded for 5.15.227,
  6.8.12, 6.18.64, 7.3.11 and 7.4). Where the hooks of a program type may call different helpers (`cgroup_sockopt`, `cgroup_sock_addr`), each
  hook is measured. The recording of 6.8.12 is from before that and has only the getsockopt and connect4 hooks of
  those types, so nothing is said about their other hooks on that release. The compiler targets
  Linux 5.15 unless told otherwise:

  ```bash
  dotnet run --project src/Nbpf.Compiler -c Release -- obj <assembly.dll> --target-kernel 6.8
  ```

  and a helper that kernel does not have (`NBPF5001`), or that the program type may not call on the kernels
  measured (`NBPF5002`, `NBPF5003`), is an error at the C# line that names the release it needs. Nothing is
  said about program types below the oldest kernel measured (5.15), and `-p:NbpfCheckHelpers=false` (`--no-helper-check`) hands the
  decision to the verifier. XDP on 5.15 may call 58 helpers against 87 on 6.8. a program-return range check is not done.

  Tail calls (M8): `[MaxEntries(n)] static ProgramArray next;` declares a program array, and
  `next.TailCall(ctx, 1)` jumps to the program in slot 1 (`bpf_tail_call`), carrying on with the code after it when
  the slot is empty. The host fills the slots with the programs' file descriptors after load. `TailCalls` chains three
  XDP programs through one, and a kernel test checks it on 6.8.12 and 6.18.64, mixed with a BPF-to-BPF call, and on 5.15.227 in CI. Functions calling functions was done in M4 and verified in M6.

  Loops (M9): the verifier accepts a loop only if it can walk every iteration, so the compiler proves each loop
  bounded and reports one it cannot as `NBPF6001` at the loop, with how to bound it (a constant, a masked or
  checked limit, or a step cap in the condition), and a program whose loops would cost the verifier more than its
  million-instruction budget as `NBPF6002`. Eleven loop shapes run on 5.15.227, 6.8.12 and 6.18.64 against C# models, and
  the three the compiler refuses are refused by all three kernels. A loop bounded by a range in a register gets a constant exit, because
  5.15's verifier cannot decide that branch. The compiler can refuse a loop the verifier would
  take (a counter that doubles, a bound that is a callee's parameter); `--no-loop-check` turns the check off.

  **Skeleton generator** (built, first slice; experimental): `src/Nbpf.SourceGen` reads each object a host embeds (the targets also hand the objects to the C# compiler as additional files) with the loader's own
  parsers and writes `<Type>Skeleton` into the host's root namespace (or `NbpfSkeletonNamespace`; a name that is not C# is mapped part by part, `my-app` to `my_app`, `3d` to `_3d`, `class` to `@class`, and empty parts are dropped): the programs as `BpfProgram` members, the maps typed (`BpfMap<K,V>`, per-CPU and sequence maps and the typed views of the other map types; the map itself for an untyped ring buffer, a perf event array or a
  program array), a struct that is a key or a value as the host's own type when it has a public one of that name and members laid out as the object's (same size, each member at its offset with its size; one with the name and members but another layout is the error NBPFGEN002, unless a type that does match exists), otherwise written into the class at the object's offsets, the read-only integer globals as nullable `Options`
  properties (set before the verifier sees them) with their compiled-in values in `Defaults`, the writable integer globals (`.data`, `.bss`) as get/set properties (below), and `Load(options)`, which reads the object back from the resource the build embedded. An editor's background (design-time) build compiles nothing, but `NbpfGetObjects` still answers it with the objects the last real build wrote
  (listed in the program project's `obj/.../nbpf-objects.txt`), so the editor sees the skeleton classes too; before the first real build there are none, and the editor shows errors at their uses until `dotnet build` has run once.
  `XdpDropSkeleton.Load(new() { BlockedPort = 9999 })`, `skeleton.Filter`, `skeleton.Drops[0u]`. It is a package of its own, `Nbpf.SourceGen`, an analyzer that carries the two parsers beside it, and a dependency of `Nbpf.Userspace.All`,
  so it reaches an application the way the loader does (`eng/pack-smoke.sh` builds a Debug application from the packages and compiles code against a generated class). Checked: the object description and the writer on real
  objects, two host `dotnet build` tests (the class has the members; renaming the program's global is a compile error at the host's line that uses it), and, in a Linux container (6.18), a test that loads the generated class, runs the
  program, reads the typed map and sets the global before load (it needs the container's 4 GB: `CONTAINER_MEMORY=4G eng/test-linux.sh`; the default 1 GB hangs a build inside it). **Mutable globals**: `BpfObject.Global<T>(name)` is a `BpfGlobal<T>` (`Value` get and set) over a `static` field of the program that is not `readonly`
  (`.data`, `.bss`, and in clang's objects `.data.*` and `.bss.*`; a `static readonly` one can be read, and writing it throws, since `.rodata` is frozen), and the skeleton has each integer one as a property. On a kernel with `BPF_F_MMAPABLE` (5.5) the section's map is mapped into the host
  (as libbpf does), so the host reads and writes the memory the program uses, as single volatile accesses for 1, 2, 4 and 8 bytes, and never touches the globals beside it; the loader asks for the flag and falls back to a map without it on a kernel that refuses it, where
  every access reads or writes the whole section through the map syscalls and a write can undo a write the program made to a neighbour in between (documented on the type; `BpfLoadOptions.DisableGlobalDataMmap`, internal, runs that path in tests). Checked in the Linux container (6.18):
  the program's increments are seen, the host's write is what the program adds to, a read-only global is readable and not writable, a wrong size or name is an error, and the value is not usable once the object is unloaded, each with and without the mapping; and through
  a generated class. Not run on a kernel before 5.5 (the 5.4 job in CI is the check). **Typed ring buffer**: a `RingBuffer<TEvent>` is `BpfRingBuf<TEvent>` in the skeleton, ready to consume (the event is the program's own struct when the host references its project, otherwise one written into the class), and the class disposes it before the object. The object says it
  with a BTF decl tag on the event struct, `nbpf:ringbuf:<map name>` (a ring buffer's definition cannot carry a value type: libbpf would give the map a value size, which the kernel refuses), which the generator reads; the untyped `RingBuffer` has none and stays the map itself. libbpf reads the tag: `bpftool btf dump` lists it and
  `bpftool prog loadall` loads the object (bpftool 6.8, in a Linux container). **Typed attaching**: a program is the kind its section says it is, with only that kind's ways of attaching: `XdpProgram.Attach("eth0")`, `TcProgram`
  (`Attach(interface)` for the direction the section names, or with a `TcAttachType`), `NetkitProgram.Attach(primaryDevice)`, `TracepointProgram.Attach()` (the tracepoint the section names, or a category and name), `KprobeProgram` (`Attach()`, `Attach(function)`, `AttachReturn`), `UprobeProgram`, `KprobeMultiProgram`, `UprobeMultiProgram`, `UsdtProgram`, `CgroupProgram.Attach(cgroupPath)`
  `TracingProgram.Attach()` (fentry, fexit, fmod_ret, tp_btf), `RawTracepointProgram`, `LsmProgram`, `IteratorProgram`, `SyscallProgram` (`Run`), `PerfEventProgram` and `FreplaceProgram`, in `Nbpf.Core` (`TypedPrograms.cs`, `TypedPrograms.Tracing.cs`), each wrapping the `BpfProgram` (its `Program`, to which it converts implicitly; `XdpProgram` and `TcProgram` also have `TestRun`) and refusing a program of another type. The generator picks the kind from the program's section, as
  libbpf's names go (`xdp`, `tc`, `tcx/…`, `classifier`, `netkit/…`, `tracepoint/…`, `tp/…`, `kprobe/…`, `kretprobe/…`, `uprobe/…`, `kprobe.multi`, `uprobe.multi`, `usdt`, `xdp.frags`, `fentry/…`, `fexit/…`, `fmod_ret/…`, `tp_btf/…`, `raw_tp/…`, `lsm/…`, `iter/…`, `syscall`, `perf_event`, `freplace/…`, `cgroup…`, `lsm_cgroup/…`, and their return forms); a section none is for stays a `BpfProgram`. A wrong way of attaching is a compile error (an XDP program has no `AttachTracepoint`), and the attach
  methods of `BpfProgram` are unchanged. Checked: the wrappers' refusals and conversions (on any host), the generator's choice for every section name, and an XDP program attached to loopback through the wrapper in a Linux container. Not done: a load-time check of members and offsets, and the host-side use of the class under CI's kernels.
  **Shared types and typed ring buffers** (built; after M13): a struct that is a map's value, a longest-prefix key or an event can be declared in a third project, or in a package, that both the program and the host reference: the
  compiler reads its layout from the assembly it is in (the targets give it every reference that is not the framework's, as `--ref`, since a library does not copy a package's assemblies beside itself), and the host uses the very same CLR type with
  `AsTyped<,>` and `AsRingBuf<>`. Checked by two `dotnet build` tests (a project reference and a package, restored from a folder of its own) that read the struct's size and member offsets back out of the object's BTF. `RingBuffer<TEvent>`
  (`[MaxEntries(1 << 16)] static RingBuffer<PacketEvent> events;`) is a ring buffer that carries one kind of event: `Output(in e)`, `Reserve()`, `Submit` and `Discard` take no type argument, so sending anything else is a C# error, and it
  compiles to the same instructions and the same map as the untyped `RingBuffer` (checked, with the same programs written both ways). The untyped `RingBuffer` stays for a buffer that carries records of more than one type. **Struct keys of hash maps**: the hash-style maps (`HashMap`, `LruHashMap`,
  `PerCpuHashMap`, `LruPerCpuHashMap`) take their key by `in`, as the longest-prefix trie always has (a by-value struct was refused, NBPF2011), so `HashMap<FlowKey, ulong>` works and `flows.Lookup(key)` needs no change at the call;
  a scalar key still goes as before (the C# compiler makes a temporary for `Lookup(0)`). The `FlowCounts` fixture counts packets per (source, destination) and deletes a key, and passes in the kernel (6.18 in the Linux container). The array maps keep
  their by-value `uint` key. The object carries the event type (a decl tag, see the skeleton generator above).
  Events and configuration (M11): `[MaxEntries(1 << 16)] static RingBuffer events;` declares a ring buffer, and a
  program sends an event with `events.Output(value)` or fills one in place with `Reserve<T>()` and releases it with
  `Submit` or `Discard`; one left open on any path is `NBPF1002` at the `Reserve`, where the verifier would only say
  "Unreleased reference". On the host, `obj.Maps["events"].AsRingBuf<T>()` reads them, and
  `new BpfLoadOptions { Constants = ... }` sets the object's `static readonly` fields before the verifier sees the
  program. A fixture checks both on 5.15.227, 6.8.12 and 6.18.64. `Output` returns false when the buffer was
  full.

  **Map types** (COMPILER.md, "Map types beyond tables"): perf event array, stack trace, cgroup array, device, CPU and XSK maps (with
  `[XdpDevMap]` and `[XdpCpuMap]` programs), sockmap, sockhash, reuseport socket array, socket, inode, task and cgroup storage (and the
  legacy cgroup storage), maps of maps, bloom filter, user ring buffer and arena are declared as static fields like the others, with
  their helpers as members; the skeleton types each map that has one view. They are run in
  QEMU on the CI kernels that have them, the legacy cgroup storage from a cgroup program and inode storage from an LSM one.

  Verifier refusals (M12): when the kernel refuses a program, the compiler says why at the C# line.

  ```bash
  dotnet run --project src/Nbpf.Compiler -c Release -- verify <assembly.dll> [--type <text>]
  ```

  compiles each object, loads it into the running kernel (Linux, with BPF privileges; use `eng/test-linux.sh` from a
  Mac), and prints a refusal as `file(line,col): error NBPF7nnn: ...` with advice (a helper this kernel or program type
  lacks, a GPL-only helper in a non-GPL object, a loop the verifier gives up on, a record or a socket never released, and
  others), keeping the kernel's own words at the end. It works from the object's line info; the source lines the kernel's log has
  since the loader passes that info are left out of the reason. Tested on 5.15.227, 6.8.12 and 6.18.64 with hand-assembled refusals and compiled C#. The line
  is where the verifier stopped, which is not always where the mistake was made.

  `dotnet build` (M13): import `src/Nbpf.Compiler/build/Nbpf.Compiler.targets` at the end of a project that references
  `Nbpf.Kernel`, and set `NbpfCompilerPath` to the built `Nbpf.Compiler.dll`; the build then writes `<Type>.bpf.o` next to the
  assembly after the C# compiler runs, skips the work when nothing changed, reports the compiler's errors at the C# line, and
  `dotnet clean` removes the objects. `-p:NbpfVerify=true` also loads them into the kernel so the verifier reads them: directly
  on Linux, and from a Mac with `-p:NbpfVerifyCommand=$PWD/eng/verify-linux.sh` (the Linux container, and `CONTAINER_KERNEL`
  chooses its kernel). `NbpfTargetKernel`, `NbpfCheckLoopBounds` and `NbpfEnabled` set the other options. **Only
  optimized IL is compiled**: the build compiles a project that has programs with optimizations on in every configuration, Debug included (a
  target sets `Optimize` when the build runs, overriding even `-p:Optimize=false`), and the compiler refuses a Debug assembly itself (`NBPF3005`), because
  Debug IL hides patterns the compiler relies on and gave false errors in a test. **Loading by type** (built): a project that references the program's project and has `Nbpf.Core` (or `Nbpf.Userspace.All`: the targets ship in `build/` and `buildTransitive/`) is
  asked, after its references are built, for their objects (`NbpfGetObjects`, a target of `Nbpf.Compiler.targets`), and embeds each as the resource
  `Nbpf/<AssemblyName>/<Type>.bpf.o` of its own assembly; `BpfObject.Load(typeof(XdpDrop), options)` reads that resource, from the calling assembly first, then the entry assembly, then every
  loaded one, and a missing one is a `FileNotFoundException` that says what the build needs. The application builds as Debug and the
  program's project, which it references, still builds optimized, with nothing set in either (the application is not made optimized; a project that is both an application and a program is
  stopped by the compiler's `NBPF3005` unless it sets `Optimize` itself). `-p:NbpfEmbedObjects=false` embeds nothing. Checked by two `dotnet build` tests (the object is in the host's assembly and follows a change;
  it can be turned off and a program the compiler refuses stops the host's build), unit tests of the lookup, a Linux test that loads by type, and `eng/pack-smoke.sh` (an application that gets the targets through `Nbpf.Userspace.All`). The typed skeleton over it (names and types as C# members) is the skeleton generator above. **Packaging** (built; `0.1.0-preview.5` is on nuget.org): `eng/pack.sh` makes the packages and `eng/pack-smoke.sh` builds a program from them (see below). **Versions and releases:** the git tags are the only place a version is written. A tag `v<major>.<minor>.<patch>[-<prerelease>]` is that version (`v0.1.0-preview.2` is 0.1.0-preview.2, `v0.1.0` is stable; a suffix makes it a prerelease on nuget.org), and `eng/version.sh` works it out with MinVer (`eng/version/Nbpf.Version.csproj`, the only project that uses it): a commit after a tag is `<tag>.<commits since>` (0.1.0-preview.2.5), before any tag 0.1.0-preview.0.<commits>, and after a stable tag the next patch as `0.1.1-preview.0.<commits>`. `eng/pack.sh` passes that version to every pack and writes it to `artifacts/version.txt`; an ordinary build is 0.0.0-dev. To release: tag a commit of `main` and push the tag (`git tag v0.1.0-preview.2 && git push origin v0.1.0-preview.2`). **Publishing to nuget.org:** the tag runs `ci.yml`, whose `packages` job first runs `eng/check-release-tag.sh` (the tag is a version, its commit is on `main`, and the version worked out from the checkout is exactly the tag's, so nothing follows it), and its `publish` job, after build, packages, linux-tests, interop and the whole kernel matrix (`live-kernels.yml`, which `ci.yml` calls for a tag) pass, pushes every `.nupkg` and `.snupkg` with `dotnet nuget push --skip-duplicate`. There is no API key: the job runs in the `package` environment with `id-token: write`, and `NuGet/login` trades its OIDC token for a short-lived key under a trusted publishing policy on nuget.org (owner is the nuget.org user in the repository variable `NUGET_USER`, patterns `nBPF*` and `Nbpf.*`, repository `aarani/nBPF`, workflow `ci.yml`, environment `package`). Each package carries `PACKAGE.md` as its readme, its XML documentation (for what an editor shows; not the compiler's), a symbols package (none for the metas and the compiler, which have no assembly), and a deterministic build; `eng/pack.sh` turns on `ContinuousIntegrationBuild` in CI only (it rewrites the PDBs' source paths to `/_/`, which the tests, reading sources by those paths, cannot have).

  **Externs and kfuncs.** The loader resolves what an object declares with `__ksym` and `__kconfig` (libbpf's externs): kernel functions by name in the running
  kernel's BTF, or else a loaded module's (without a `___flavour` suffix, as libbpf; a module's kfunc is called through the program's fd array, 5.16), typed variables likewise, untyped symbols from `/proc/kallsyms`, and configuration values into a read-only map (weak ones the kernel lacks are
  zero). In C#, `Kfuncs.*` in `Nbpf.Kernel.Types` has a stub for each of the 302 kernel functions the pinned kernel and its modules tag (`eng/gen-kfuncs.cs`; a pointer to a structure of scalars only, which the verifier takes as a kernel object or as the program's own memory, has an overload for each): conntrack, task, cgroup and
  cpumask references, RCU locks, dynptrs, packet slices, open-coded iterators, crypto, work queues, casts, allocated objects in linked lists and red-black trees
  (`Kptr<T>` and `PercpuKptr<T>` in map values), arena pages and more. A per-CPU kernel variable is declared `[Ksym]` and read through `Bpf.ThisCpuPtr` and its siblings. Those of struct_ops interfaces (sched_ext,
  TCP congestion control, HID-BPF, qdiscs) are called from `[StructOps]` members. Run on real kernels (`ExternTests`, `KernelKfuncTests`,
  `KernelKfuncProgramTests`).

  **Helpers.** Every BPF helper is accounted for by `eng/gen-helpers.cs`: a `Bpf.*` stub (a buffer and its size are one `ref T` or `in T`), a `Vmlinux.*` one in
  `Nbpf.Kernel.Types` for those that take or give kernel structures, or a member of the maps (`ForEach`, `LookupOnCpu`, `InitTimer`, `SetTimerCallback`,
  `RingBuffer.Query`, the socket maps' `Redirect` and `Update`, `ReusePortSockArray.Select`, ...). Among them: probe reads and user memory, packet bytes and
  tunnel keys, stacks, `TracePrintk`, `Snprintf`, `Strncmp` (literal format strings), `SnprintfBtf`, `Bpf.Loop` and the other callbacks (static methods named as
  delegates), socket lookups (`BpfSocket`), dynptrs, spin locks and timers in map values (`BpfSpinLock`, `BpfTimer`), and sleepable fentry/fexit programs for
  `CopyFromUser`. Each kind is loaded and run on real kernels (`KernelHelperTests`; `SkAssign` steering TCP and UDP flows to a proxy's sockets from tc, and
  an `sk_lookup` program selecting a listener, in `KernelSkAssignTests`); the structures some helpers take (`bpf_fib_lookup`, a tunnel key, a socket tuple) are
  generated from the UAPI header into `Nbpf.Kernel.Structs`, with an overload that takes the size for a kernel that had a shorter one.
  The tunnel key helpers are run through VXLAN devices in external mode between two network namespaces, over IPv4 and IPv6 (`KernelTunnelKeyTests`, on all nine
  kernels of CI).
  The helpers of one kind of program take its context or kernel types: socket options (sockops and socket address programs
  give their context, a `cgroup/setsockopt` program the context's socket, `ctx.Sk`), `bind` and `sysctl` for
  cgroup programs, header options and callback flags for sockops, the sk_msg, lightweight tunnel, SRv6 and infrared ones, branch records for perf events, the
  sequence file of iterators, `SysBpf`, BTF and symbol lookups for syscall programs, `bprm` flags and IMA digests for LSM programs and `TcpSendAck` for a
  congestion control (`KernelProgramHelperTests`, `KernelProgramMapHelperTests`, `KernelSegmentRoutingTests`, `KernelTracingProgramTests`; reading
  branch records that are there needs a CPU that keeps them, which the CI guests have not). The levels and option names of the socket
  options are constants generated from the UAPI headers (`SockOptLevel`, `SocketOption`, `TcpSocketOption`, `IpSocketOption`,
  `Ipv6SocketOption`), so any other number can be given too.
  One kernel bug to know of: `Bpf.SysctlSetNewValue` returns success and the value written is applied instead on
  Linux 5.18 to 7.1 unless the kernel has commit `2566c3b24219` ("bpf: Restore sysctl new-value from 1 to 0"); it is in 7.2 and in the 6.1.178, 6.6.145,
  6.12.96, 6.18.39 and 7.1.4 stable releases, and distribution kernels may or may not carry it.

  **Tracing programs.** `[Fentry]` and `[Fexit]` (Linux 5.5) and `[Kprobe]` and `[Kretprobe]` programs take the probed function's arguments as parameters, after an
  optional `FentryContext`, `FexitContext` (`ctx.Arg(n)`, and `ctx.ReturnValue` for fexit) or `KprobeContext`: `static int Name(KPtr<Vmlinux.Sock> sk, ulong uaddr,
  int addrLen)`, and for fexit the return value after all of them (a kretprobe takes only it). The compiler checks each against the function's prototype in the pinned
  BTF, which it carries (NBPF2007); a function it does not have is a warning (NBPF3006), and `[Unchecked]` takes a `KPtr<T>` of another structure than the pinned
  kernel's (`tcp_v4_connect`'s address was a `sockaddr` before it was a `sockaddr_unsized`). An fentry or fexit program returns 0 (NBPF2007). The pointers an fentry or
  fexit program gets, and the structure pointers read from them, are read with plain loads; every other kernel pointer with `bpf_probe_read_kernel`
  (COMPILER.md, "Kernel pointers"). A kprobe takes the first six arguments, read from the registers of x86_64 or arm64 by CO-RE.
  **Probes and USDT.** `[KprobeMulti]`, `[KretprobeMulti]`, `[Uprobe]`, `[Uretprobe]`, `[UprobeMulti]`, `[UretprobeMulti]`
  and `[Usdt]` write libbpf's sections, with or without what they attach to (`[Uprobe]` or `[Uprobe("/usr/bin/app",
  "handle")]`). A uprobe takes an optional `KprobeContext` and up to six integer arguments (a pointer is a `ulong`, read with
  `Bpf.ProbeReadUser`); a kprobe_multi program that names one kernel function is checked against its prototype like a
  kprobe. A USDT program takes an optional `UsdtContext` (`Arg(n)`, `TryArg(n, out value)`, `ArgCount`, `Cookie`; `n` is
  a constant) and the probe's arguments as parameters, up to twelve; the compiler adds libbpf's `__bpf_usdt_specs` map to
  the object. An `xdp.frags` program's helpers are checked against Linux 5.18 at least. The skeleton has them as
  `KprobeMultiProgram`, `UprobeMultiProgram` and `UsdtProgram`. Tested in real kernels (`KernelProbeTests`, against
  libbpf's `usdt.bpf.h` reading the same probe, and `KernelXdpFragsTests`); the USDT and uprobe runs are x86_64 only.
  `[KprobeSession]` and `[UprobeSession]` are the session programs: `Kfuncs.BpfSessionIsReturn(ctx)` says which run it is and
  `Kfuncs.BpfSessionCookie(ctx)` is what the entry run leaves for the return run. libbpf loads such an object on Linux 7.0 and newer, or, built with
  `--target-kernel` 6.12 to 6.19, on those kernels (COMPILER.md, "Kernel functions").
  **Cgroup, socket, tunnel and netfilter programs.** `[CgroupSkb]`, `[CgroupSock]`, `[CgroupSockAddr]`, `[CgroupDevice]`, `[CgroupSysctl]`,
  `[CgroupSockopt]`, `[SockOps]`, `[SkMsg]`, `[SkSkb]`, `[SkReuseport]`, `[SkLookup]`, `[FlowDissector]`, `[SocketFilter]`, `[Lwt]`, `[LircMode2]` and
  `[Netfilter]`, each with the hook it needs (`[CgroupSockAddr(CgroupSockAddrHook.Connect4)]`). Every field of their contexts is generated from the
  UAPI header (`ctx.UserPort`, `ctx.Sk`, `ctx.SetCb(0, x)`, `ctx.FlowKeys`), with packet cursors over `data`, `optval` and `skb_data`; the values
  they return are generated enums, and where the verifier checks them a return the compiler cannot see is in range is NBPF2007 (COMPILER.md,
  "Program contexts and program types"). A netfilter program takes `(KPtr<Vmlinux.NfHookState> state, KPtr<Vmlinux.SkBuff> skb)`. The skeleton has
  a typed wrapper for each kind. Tested in real kernels (`KernelProgramTypeTests`).
  **Other tracing, hook and interface programs.** `[RawTracepoint]`, `[BtfTracepoint]`, `[FmodRet]`, `[Lsm]`, `[LsmCgroup]` and `[Iterator]` programs take the
  tracepoint's, function's, hook's or iterator's arguments as parameters, checked against the pinned BTF as for fentry. The hooks and `security_*`
  functions whose parameters newer kernels changed (7.4 put an idmap before the inode of `inode_permission` and five like it) take the `--target-kernel`'s,
  and the loader refuses the program on a kernel with others ([COMPILER.md](COMPILER.md#tracing-hook-and-interface-programs)). `[Syscall]` takes `ref` a struct of the
  host's (`Bpf.SysBpf` makes BPF system calls), `[PerfEvent]` a `PerfEventContext` (the sample and the interrupted registers), and iterators write with
  `Bpf.SeqPrintf`, `Bpf.SeqWrite` and `Vmlinux.SeqPrintfBtf`. `[RawTracepoint("...", Writable = true)]` (`raw_tp.w/`) may write the buffer a writable
  tracepoint hands it, taken by `ref`. A `[StructOps("tcp_congestion_ops")]` class nested in the object implements one of the kernel's
  interfaces: `[StructOpsMember]` methods are the functions, constants the data members (integers, bools, enums and character arrays only: a nested struct or
  union cannot be set, and in the pinned kernel the ones there are, `list` links, are the kernel's own), and the object has the `.struct_ops` (or
  `.struct_ops.link`) variable clang would write. `[Freplace("function")]` replaces a function of a loaded program, with that function's parameters (a context
  and numbers), and `[Fentry]` and `[Fexit]` with `BpfProgram = true` trace one, their parameters declared as the function has them and checked by the loader
  against its BTF. Values the verifier refuses to be returned are NBPF2007. Each is loaded and run on real kernels (`KernelTracingProgramTests`).
  **Tracepoint fields.** `Nbpf.Kernel.Types.Tracepoints` has a context type for each tracepoint of `eng/tracefs` (generated by `eng/gen-tracepoints.cs` from the
  tracefs formats and the pinned BTF): `[Tracepoint("sched", "sched_process_exec")] static int OnExec(Tracepoints.Sched.SchedProcessExec ctx)` reads `ctx.Pid`,
  copies `ctx.ReadFilename(ref name)`, and so on; the parameter must be the type of the tracepoint the attribute names. Numbers and pointers are loads from the
  context, arrays and variable-length data probe reads, with CO-RE relocations where the record's kernel structure has the field (the syscall events and events of
  modules have none, and read at the format's offsets). The pinned formats are those of the x86_64 7.0 kernel of CI's runner (Ubuntu's 7.0.0 azure kernel; the pinned BTF is its 7.0.0 generic kernel's), which the
  interop job uploads for refreshing them; events only arm64 has are not among them. Tested in real kernels (`KernelTracingTests`, `KernelTracepointReadTests`).

  **Packet headers and raw packet pointers** (COMPILER.md, "Packet headers, raw pointers and packet bounds"). Every structure of the pinned BTF also has a value type in
  `Nbpf.Kernel.Structs` (`Ethhdr`, `VlanHdr`, `Iphdr`, `Ipv6hdr`, `Tcphdr`, `Udphdr`, `Icmphdr`, `Icmp6hdr`, `Arphdr`, and about 13,000 more), with the kernel's
  size and offsets: bit-fields, unions, embedded structures, arrays (`eth.HDest[0]`, indexed by a constant) and `__be16`, `__be32` and `__be64` fields read and written in
  host order. They ship in the core and in the group packages (a structure one package embeds from another is in the core; `Udphdr` and `Tcphdr` are in `.Net`), and replace the
  hand-written `EthHdr`, `Ipv4Hdr`, `UdpHdr` and `MacAddress`. The namespace holds a `File` and a `Path` among the rest, so a
  file that also uses `System.IO` aliases the types it needs. A map whose value is one of these structures is typed with it in the host's skeleton class too. `EtherType` and `IpProto` are constants generated from the kernel's headers. A program reads them with the
  cursor (`TryRead`, `Has` then `RefAt`, in place and writable) or through `ctx.Data` and `ctx.DataEnd` in `unsafe` code (XDP and TC). The metadata before a packet,
  which an XDP program makes room for with `Bpf.XdpAdjustMeta` and the tc program behind it reads, has a cursor and a pointer of its own (`ctx.Metadata`,
  `ctx.DataMeta`), bounded by `ctx.Data`. What the verifier would refuse of a
  packet access is a compile error at the C# line: a `RefAt` no `Has` covers (`NBPF1003`), a raw read or write not proved inside the packet (`NBPF1004`), arithmetic on
  `DataEnd` or by an unbounded value (`NBPF1005`) and a pointer used after a helper that moved the packet (`NBPF1006`); `--no-packet-check`
  (`-p:NbpfCheckPacketBounds=false`) turns the check off. A `RefAt` at an offset that is not a constant takes the same variable its `Has` did. Fixtures `PacketParse`
  (XDP and TC, cursor and pointers, against clang's build of the same parse) and `PacketRewrite` pass on 6.8.12 and 6.18.64 (`KernelPacketTests`), where each program the
  analysis refuses is also refused by the verifier when compiled with the check off.

  **M10** (done): a `[Tracepoint]` program can read kernel fields through a `KPtr<T>`
  (`Vmlinux.CurrentTask().Pid`), compiled to `bpf_probe_read_kernel` with a CO-RE relocation the loader resolves. Every
  structure in the pinned kernel BTF has generated accessors (`eng/gen-vmlinux.cs`): `task_struct` and what it embeds in `Nbpf.Kernel.Types`, the rest in the
  `Nbpf.Kernel.Types.*` packages named for what is in them. Fields are integers, enums, bit-fields, pointers, embedded structures and arrays read by index. Direct loads through pointers the verifier knows (fentry and fexit) are described above. The pinned BTF is Ubuntu 26.04's 7.0.0-48-generic for x86_64.
  See COMPILER.md, "Kernel pointers (decision 9)".
- **A fixture and its oracle** (M0): `tests/Nbpf.Compiler.Fixtures` holds the XDP drop
  counter in C# (`XdpDrop.cs`) next to its clang-built twin
  (`Oracles/XdpDrop.bpf.c`, built for ISA v3). The tests check the C# metadata the
  compiler reads and the oracle's sections, symbols and constants. Since M6 the two are
  compared in a kernel: the kernel tests compile the C# fixture, load both objects and run them on
  the same packets with `BPF_PROG_TEST_RUN`.

## Building

```bash
dotnet build
```

### The website

`website/` is a [Docusaurus](https://docusaurus.io) site (Node 20 or newer). Its API reference comes from the XML documentation of `Nbpf.Core`, `Nbpf.Kernel`, `Nbpf.Btf`, `Nbpf.Elf` and
`Nbpf.Kernel.Types`, and its "Project" section from `README.md`, `STATUS.md`, `DESIGN.md`, `COMPILER.md` and `examples/README.md`; the
[availability page](website/src/pages/availability.js) shows what the repository records for each kernel (`eng/helper-probes`, the helper table, the kernel versions CI runs). None
of the generated pages is checked in, so generate them before the site is built or started.

The pages a newcomer reads are written by hand and checked in, in `website/docs/learn/`: `concepts/` (what eBPF is, in seven short pages, after the order of ideas of
[docs.ebpf.io](https://docs.ebpf.io), which `credits.md` acknowledges), `tutorial/` (a setup page and eight chapters, each adding one thing to a program and the application that loads it)
and `how-to/`. They are about nBPF and C#: nothing in them is built with clang. The code of the tutorial is `examples/Tutorial`, and a page shows it in a code block that follows a line
`<!-- sample: examples/Tutorial/... -->`; `eng/gen-site-docs.cs` stops if such a block is not, line for line, the file or a part of it, and the `packages` job of CI builds the
tutorial from the packed packages and runs every chapter on the runner's kernel (`eng/tutorial-smoke.sh --run`). So change a sample in `examples/Tutorial` and in its page together.

To build the site:

```bash
eng/gen-site-docs.sh
cd website && npm ci && npm run build     # or `npm start` for a live preview
```

The kernel structures of `Nbpf.Kernel.Types` are condensed into one table (there are about 12,000 of them), as are the value types of `Nbpf.Kernel.Structs`, and every page of that section carries a GPL-2.0-only notice,
because they are derived from the Linux kernel's BTF (`src/Nbpf.Kernel.Types/NOTICE.md`). The **Website** workflow (`.github/workflows/pages.yml`) builds the site on a pull request,
so a broken link fails it, and publishes it to GitHub Pages on a push to `main`; `website/static/CNAME` names the domain, `nbpf.io`. On `main` it also builds the
playground (`playground/README.md`, with the extension compiled ahead of time) into the site, where the [playground page](website/src/pages/playground.js) frames it and
the tutorial's chapters link to their samples; a pull request's site has the page without the playground behind it. The repository's Pages settings need
the source set to GitHub Actions and the custom domain, and the DNS needs to point at GitHub.

## Testing

The BTF and ELF tests are pure parsing with no syscalls, and the packet builder tests are pure bytes, so they run anywhere:

```bash
dotnet test tests/Nbpf.Btf.Tests tests/Nbpf.Elf.Tests tests/Nbpf.Testing.Tests
```

The CO-RE portability matrix is among them and is skipped until the kernels' BTF is there:
`eng/fetch-btf-matrix.sh` downloads it (a few hundred megabytes of kernel packages, once; it needs
`dpkg-deb`, `bsdtar`, `zstd`, `xz` and `lz4`, so Linux). CI's `build` job fetches it and requires it.
A new relocation that some kernel cannot satisfy goes in `eng/btf-matrix-expected-failures.txt`.

The C# compiler track's tests also run anywhere:

```bash
dotnet test tests/Nbpf.Compiler.Tests
```

The instructions every fixture compiles to are checked in (`tests/Nbpf.Compiler.Tests/Goldens`); after a change that is meant to alter them,
`NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests` rewrites them.
`IrFuzzTests` compiles random IR and compares what it computes; `NBPF_FUZZ_SEEDS=<seed or first-last>` replays a failure or runs more seeds.

Its oracles (`tests/Nbpf.Compiler.Fixtures/Oracles/*.bpf.o`) are checked in too.
After changing a `.bpf.c` there, run `eng/gen-oracles.sh` (needs clang with a BPF
target) and commit the result. CI's `build` job rebuilds them with its own clang before it runs
those tests, so the tests that need no kernel see fresh oracles there. The jobs that load
programs into a kernel (`linux-tests` and Live kernels) use the checked-in oracles as they are.

Their fixtures are checked in, so clang is not needed to run them. If you
change any of the `*.bpf.c` sources, regenerate them with `eng/gen-fixtures.sh` (needs
clang with a BPF target and `llvm-objcopy`) and commit the result. After a change
to `core-kernels.bpf.c`, also rerun `eng/gen-kernel-btf.sh`. It downloads the
pinned 5.4 (BTFHub) and 6.8 (Ubuntu kernel package) BTF, checks their sha256,
and minimizes them against the new object in a Debian container. Set
`DOWNLOAD_CACHE=<dir>` to avoid re-downloading.

The `Nbpf.Core` tests exercise real `bpf(2)` syscalls and need `CAP_BPF` (or
`CAP_SYS_ADMIN`) on a Linux kernel, so they won't run on macOS/Windows hosts
directly — they skip rather than fail. Run them in a privileged Linux
container instead:

```bash
eng/test-linux.sh
```

This runs `dotnet test` inside `mcr.microsoft.com/dotnet/sdk:10.0`, with NuGet
packages cached in a named volume. On macOS it uses Apple's `container` CLI
(`--cap-add ALL`; every container is its own VM, and `container system start`
must have run). Elsewhere, including CI, it uses `docker run --privileged`. Set
`CONTAINER_RUNTIME=docker|container` to choose. Containers start without
tracefs or bpffs, so the script mounts them at `/sys/kernel/tracing` and
`/sys/fs/bpf` before running the tests (the QEMU guest mounts them too). Where
that isn't possible, the tracepoint attach and pinning tests skip with the
reason.

Apple's runtime cannot boot 5.4 at all (its init needs a system call from 5.6),
so 5.4 is tested in CI's QEMU only.

Apple's default kernel has `bpf(2)` but no `CONFIG_FTRACE`/`KPROBES` and no
`CONFIG_DEBUG_INFO_BTF`, so tracepoint programs fail to load with `EINVAL` and
`/sys/kernel/btf/vmlinux` is absent. Under it, the tests that need tracepoint
programs (the object loads, the probe_read fallback) and the two kernel-BTF
tests skip with the reason, while maps, ring buffers and hand-assembled
programs pass. CI's Ubuntu kernel runs the full suite.

To run everything locally, boot a BPF-capable kernel instead (`container run
-k`) by setting `CONTAINER_KERNEL`:

```bash
run=$(gh run list -R aarani/nBPF -w container-kernel.yml -b main -s success -L 1 --json databaseId -q '.[0].databaseId')
```

```bash
gh run download "$run" -R aarani/nBPF -n container-kernel-6.18.64 -D artifacts/kernel
```

```bash
CONTAINER_KERNEL=artifacts/kernel/vmlinux-6.18.64-nbpf eng/test-linux.sh
```

The same works with `container-kernel-6.8.12` and `vmlinux-6.8.12-nbpf`, the 6.8
kernel phase 2's cross-kernel exit criterion boots.

Each kernel is Apple's default kernel config (`eng/kernel/kata-6.18.15.config`)
plus the BPF and tracing options in `eng/kernel/nbpf.config`, built from a pinned
kernel.org tarball by `eng/build-kernel.sh`. Options that exist only from a
release on are in `eng/kernel/nbpf-since-<version>.config`, merged for that
version and newer ones (LSM programs, HID-BPF, sched_ext, the BPF
qdisc), and those whose first release depends on the architecture in
`eng/kernel/nbpf-<flavor>-since-<version>.config`, merged for that flavor only
(fprobe: x86_64 from 5.18, arm64 from 6.14, so the 6.8 container kernel has
none). Kernels before 6.10 also
merge `eng/kernel/nbpf-pre-6.10.config`, which turns on module support: until
then, `BPF_JIT` and `KPROBES` depend on it. Prebuilt distro kernels
don't work here: they ship vsock, virtiofs and overlayfs as modules, and
`container` boots without an initramfs. Building takes a few GB of RAM, so it
runs in CI: the **Container kernel** workflow (`.github/workflows/container-kernel.yml`,
native arm64 runner) builds every pinned version on pushes to `main` that change
those files, or when run manually, and uploads each as a
`container-kernel-<version>` workflow artifact, as downloaded above. It doesn't run
on PRs: GitHub matches PR path filters against the whole PR, so every push would
rebuild every kernel. A manual run can name just the versions it needs:

```bash
gh workflow run container-kernel.yml -R aarani/nBPF -f kernels='["6.8.12"]'
```

Artifacts expire after 90 days; rerun the workflow from the Actions tab to get a
fresh one. To build locally anyway, run `eng/build-kernel.sh` (`KERNEL_VERSION`
picks the version; output in `artifacts/kernel/`, git-ignored). After editing a
fragment, `CONFIG_ONLY=1 eng/build-kernel.sh` checks in about a minute, without
compiling, that every option in it survives `make olddefconfig`.

### Older kernels, in QEMU (CI)

Apple's `container` can't run processes on kernels before 5.6: its in-VM agent
fails with `ENOSYS`, most likely on `openat2`. So the **Live kernels** workflow
(`.github/workflows/live-kernels.yml`) runs the Linux suite on those in QEMU/KVM
on a GitHub runner, on every push to `main` and every PR, and on a release tag before anything is published. It covers nine kernels:
5.4.302 and 5.10.276 (the loader suite and, of the compiled programs, the checksum rewrites of `KernelChecksumTests` and the tunnel keys of `KernelTunnelKeyTests`), and 5.15.227, the C# compiler's floor, 6.1.196, 6.6.166, 6.12.123,
6.18.64, 7.3.11 and 7.4 (the loader suite and the compiled-program tests). The test projects are built once, by a job of
their own, and each kernel job downloads their `bin/` as an artifact of the run and gives `eng/qemu-test.sh` the built
test DLLs. Each kernel comes from `KERNEL_FLAVOR=qemu eng/build-kernel.sh`: an
x86_64 bzImage from the kernel's own defconfig and KVM guest config, plus
`eng/kernel/qemu-x86.config` and the same BPF fragments. 5.4 builds in a Debian
bullseye container (gcc 10, pahole 1.20) and fetches bullseye from
`archive.debian.org`, now that its security updates are gone from the regular
mirrors. The kernel is cached on the build script and fragments, so it's only
rebuilt when they change. From 6.1 the build also makes the tests' module, `nbpf_testmod` (`eng/kernel/testmod`: kfuncs, a function and a
tracepoint to trace, a per-CPU variable and, from 6.12, a struct_ops), which the guest loads before the tests, so that the module BTF cases run
on kernels with no distribution modules. The workflow also uploads it as a workflow artifact,
`qemu-kernel-<version>-<hash of the script and fragments>`, which a later run
(another pull request, whose cache can't see this one's) downloads instead of
building.

To boot one on a Linux machine with KVM, download it from the latest run that
uploaded it and hand it to `eng/qemu-test.sh`, after building the test project:

```bash
gh api 'repos/aarani/nBPF/actions/artifacts?per_page=100' \
  --jq '.artifacts[] | select((.name | startswith("qemu-kernel-7.3.11-")) and (.expired | not) and .workflow_run.head_repository_id == .workflow_run.repository_id) | "\(.workflow_run.id) \(.name)"' | head -1
gh run download <run> -R aarani/nBPF -n <name> -D artifacts/kernel
dotnet build tests/Nbpf.Core.Tests -c Release
eng/qemu-test.sh artifacts/kernel/bzImage-7.3.11-nbpf
```

`eng/qemu-test.sh <bzImage>` boots it with no disk image. The guest's root
filesystem is the runner's own, shared read-only over 9p, so the same .NET SDK
and paths are there. The checkout is shared writable at its own path.
`eng/qemu-init.sh`, the guest's init, mounts `/proc`, `/sys`, `/dev`, tracefs, cgroup v2 and tmpfs,
brings up loopback (`dotnet test` talks to its test host over localhost), loads
the tests' module where the build made one, gives
IMA a policy that measures what is executed from tmpfs (for the LSM test that
asks for a digest), runs the prebuilt tests with `--no-build`, and powers off. The output is written to
`artifacts/qemu/output.log`, which the script prints, and the test exit code
becomes the script's.

`TEST_PROJECT=<path>` makes `eng/test-linux.sh` and `eng/qemu-test.sh` run another test project (the
compiler's kernel tests, `tests/Nbpf.Compiler.Tests`) instead of `tests/Nbpf.Core.Tests`. `eng/qemu-test.sh` also takes
a built test DLL there, which `dotnet test` runs without evaluating a project (CI's kernel jobs do this). A DLL needs at
least one extra argument (`--nologo` will do): given none, the script passes an empty one, which only a project tolerates.

Extra arguments are forwarded to `dotnet test`, e.g.:

```bash
eng/test-linux.sh --filter FullyQualifiedName~RingBufTests
```

## License

GPL-2.0-only — see [LICENSE](LICENSE) and [REUSE.toml](REUSE.toml). (Up to the commit tagged `gpl-3.0-final` the repository was GPL-3.0; copies of those versions stay under it.)
