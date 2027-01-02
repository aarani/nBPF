# Repository layout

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
src/Nbpf.Tool/         `dotnet nbpf` (Nbpf.Tool): boots kernels in QEMU and runs a project's programs and tests on them; also packed into Nbpf.Compiler, for NbpfVerify. Guest/Dockerfile is the guest's userland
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
                      examples/TestingPlatform: the firewall tests again as Microsoft.Testing.Platform applications (MSTest/, Xunit/), which dotnet nbpf runs in CI.
                      examples/Network: tests on a veth pair set up with ip, tc, nft and iptables, the firewall attached to it; dotnet nbpf runs them in CI on every series.
                      examples/Mistakes: one C# file for each mistake the compiler catches (an unbounded loop, a lookup used before its null check, ...),
                      with the errors marked on their lines; they have no project and are not meant to build: the browser playground opens them, and
                      its tests check that each raises exactly the errors it is marked with
docs/                   Design and reference documents, one topic to a file (docs/README.md is the index)
eng/                    Scripts and their data files (eng/README.md)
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

```
`Nbpf.Btf` and `Nbpf.Elf` target netstandard2.0 rather than net10.0 on purpose.
The Roslyn source generator (`src/Nbpf.SourceGen`, constraints in
[the verifier analyzer, pinned BTF and generator rules](design-time/verifier-analyzer-and-pinned-btf.md#generator-constraints)) needs both —
it reads a `.bpf.o` and parses the BTF inside it — and a generator cannot
reference a net10.0 assembly. Note this puts the ELF reader in its own package
rather than in `Nbpf.Core` as
[Packages](packages.md) originally sketched; `Nbpf.Core`
references both and hosts the relocation engine on top of them.
