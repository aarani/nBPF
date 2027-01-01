# Packages

## `Nbpf.Core`

**Contents:** syscalls, maps, links, ring and perf buffers, relocation engine. Zero native deps. **Built.**

**TFM:** net10.0+

## `Nbpf.Btf`

**Contents:** BTF parser, shared with generator. **Built.**

**TFM:** netstandard2.0

## `Nbpf.Elf`

**Contents:** ELF64 reader, shared with generator. **Built.**

**TFM:** netstandard2.0

## `Nbpf.Build`

**Contents:** MSBuild targets, clang orchestration, `vmlinux.h`. Not built: the targets that exist ship inside `Nbpf.Compiler` (compile on build) and `Nbpf.Core` (embed the objects in the host).

## `Nbpf.SourceGen`

**Contents:** incremental generator — P1, P2, P3. **Built (first slice of P1, the skeleton).**

**TFM:** netstandard2.0

## `Nbpf.Analyzers`

**Contents:** not planned: the design-time verifier analyzer it was for is replaced by a refusal that names the C# line at run time (#246) and by `dotnet nbpf`
([the verifier as a design-time oracle](design-time/verifier-analyzer-and-pinned-btf.md#the-verifier-as-a-design-time-oracle-p4)).

## `Nbpf.Testing`

**Contents:** for a program's tests: packet builders and a packet reader, over the header structures of `Nbpf.Kernel.Types` and the constants of `Nbpf.Kernel`, which it depends on. It references no test framework (xunit is Apache-2.0, incompatible with GPL-2.0-only). Also typed `PROG_TEST_RUN` for every program type the kernel can test-run (over `BpfProgram.TestRun` of `Nbpf.Core`, which it depends on too) and framework-neutral requirement checks, which a test's own attribute turns into a skip. **Built.**

**TFM:** net10.0+

## `Nbpf.Tool`

**Contents:** `dotnet nbpf` global tool: verifies a project's programs and runs its tests on kernels booted in QEMU, on Linux, macOS and Windows
([running on other kernels](design-time/running-on-other-kernels.md)); its files are in `Nbpf.Compiler` too, for `NbpfVerify`. **Built** (`test`, `verify`, `kernels`; the rest of
[the planned commands](design-time/build-pipeline-and-cli.md#72-dotnet-nbpf-global-tool) is #51).

**TFM:** net10.0

## `Nbpf.LibBpf`

**Contents:** libbpf P/Invoke backend, a second backend of the loader. Not built (#65); the oracle of [Testing strategy](testing/testing-strategy.md) does not need it.

**TFM:** net10.0+

## *(the website)*

**Contents:** not a package: `website/`, a Docusaurus site at nbpf.io that holds pages written for people learning eBPF
and nBPF (concepts, a tutorial whose code is `examples/Tutorial`, how-to pages), the project pages (these Markdown
files), a blog, the API reference generated from the libraries' XML documentation, an availability matrix by kernel
built from `eng/helper-probes`, and the browser playground (`playground/`, VS Code for the Web with an nBPF extension,
framed on `/playground`).

Published to GitHub Pages by `.github/workflows/pages.yml`. The kernel structures in its API reference carry the
GPL-2.0-only notice of `Nbpf.Kernel.Types`.

**TFM:** Docusaurus (Node)

## `Nbpf.Kernel.Types`

**Contents:** the generated kernel structures and their field accessors (`Vmlinux.TaskStruct`, `task.Pid`), from the pinned kernel BTF; a separate assembly so that `Nbpf.Kernel` holds nothing derived from the kernel's internals ([Generating the kernel's types](design-time/kernel-type-generation.md), `NOTICE.md` there). **Built:** every structure of the pinned BTF has a marker type, with the accessors of `task_struct` and what it embeds.

**TFM:** net10.0

## `Nbpf.Kernel.Types.<Group>`

**Contents:** the accessors of the other structures, one package per group named for what is in it (`.Net`, `.Fs`, `.Mm`, `.Sched`, `.Block`, `.Trace`, `.Bpf`, `.Security`, `.Drivers`, `.Virt`, `.Arch`, `.Misc`), and `Nbpf.Kernel.Types.Tracepoints`, a context type for each tracepoint; generated at pack time from the pinned BTF (`src/Nbpf.Kernel.Types.Groups`). **Built.**

**TFM:** net10.0

## `Nbpf.Kernel`

**Contents:** authoring surface for BPF programs in C#: attributes, typed maps, helper stubs, context types; no logic beyond the host-runnable packet cursor, headers and atomics ([Roadmap and phases](roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf)). **Built (M0).**

**TFM:** net10.0

## `Nbpf.Compiler`

**Contents:** build-time C# → BPF compiler: IL reader, IR, backend, ELF/BTF/BTF.ext writers; run by `dotnet build` as
its own process ([Roadmap and phases](roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf)).

The IL reader, the SSA front end, the restriction checker, the backend and the object writer are built (M1 to M5;
commands `dump`, `ir`, `asm`, `obj`), and the objects load and run on 6.8 and 5.15 (M6); the helper table (M7) is
generated from the kernel headers with a `--target-kernel` check; subprograms, loops, CO-RE, the `verify` command and
the MSBuild integration are built (M8 to M13). **Built, experimental.**

**TFM:** net10.0

## `Nbpf.Compiler.Tool`

**Contents:** the compiler's command line as a .NET tool, `nbpf-compiler`. **Built.**

**TFM:** net10.0

## `Nbpf.Kernel.All`

**Contents:** meta package, the kernel side: `Nbpf.Kernel`, `Nbpf.Compiler` and every kernel types package. **Built.**

**TFM:** net10.0

## `Nbpf.Userspace.All`

**Contents:** meta package, the userspace side: `Nbpf.Core`, `Nbpf.Btf`, `Nbpf.Elf` and `Nbpf.SourceGen`. **Built.**

**TFM:** net10.0
