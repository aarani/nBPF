# nBPF

eBPF for C#, with no libbpf and no native dependencies.

- **A loader.** Load a compiled BPF object (`.bpf.o`) into the kernel, read and write its maps, consume its ring
  buffers, and attach its programs, all from managed code. It speaks `bpf(2)` directly and parses ELF and BTF itself,
  much as [`cilium/ebpf`](https://github.com/cilium/ebpf) does for Go. This part is the mature one.
- **A compiler (experimental).** Write the BPF program itself in C#, as a restricted subset, and `dotnet build` turns it
  into a `.bpf.o` with no clang involved. Today it handles XDP, tc, cgroup, socket, tunnel, netfilter, tracepoint, kprobe, uprobe, USDT, fentry/fexit, LSM, iterator, syscall, perf_event, struct_ops and freplace programs, with typed maps (array, hash,
  per-CPU, LRU, LPM trie, queue and stack, ring buffer), every helper flag and return value as a generated enum, and the kernel's
  own structures as generated types that programs read with CO-RE. libbpf loads what it writes, which CI checks. [COMPILER.md](COMPILER.md) lists
  what remains.

> **AI disclosure:** nBPF is developed with [Claude](https://claude.com/claude-code), Anthropic's AI model, working
> through Claude Code. Across the whole project (library code, tests, fixtures, build scripts and these docs), the
> majority of the code is written by Claude under the maintainer's supervision. Evaluate it as you would any other
> dependency before relying on it, especially code that loads programs into a kernel.
>
> If you contribute with Claude's help, please leave its attribution trailers (`Co-Authored-By: Claude …`,
> `Claude-Session: …`) out of your commits and pull requests. This note already covers it.

## Is it ready for me?

| | State |
|---|---|
| Load a clang-built `.bpf.o`, with maps, global data and CO-RE | Works, tested on Linux 5.4 to 7.4; programs built with libbpf's headers are loaded and run in CI too |
| Maps (array, hash, per-CPU, LRU, LPM trie, queue and stack, program array, redirect, socket, storage, maps of maps, bloom filter, stack trace, arena), ring, perf and user ring buffers, `BPF_PROG_TEST_RUN` | Works |
| Attach: XDP (multi-buffer too), tc, netkit, cgroup hooks and socket options, sock_ops, sockmaps, sockets, sk_lookup, flow dissectors, netfilter, LWT routes, lirc, tracepoints, kprobes and uprobes (one or many at once), USDT, fentry/fexit, raw and BTF tracepoints, fmod_ret, LSM, BPF iterators, perf events, functions of other BPF programs (freplace, fentry, fexit); running syscall programs; registering struct_ops; replacing an attached program | Works; [STATUS.md](STATUS.md) lists exactly which |
| Ask the kernel what is attached to an interface, a cgroup, a network namespace or a sockmap; list its programs, maps and links | Works |
| Pin maps, programs and links to bpffs, and open them from another, less privileged, process | Works ([STATUS.md](STATUS.md) says what privileges each kernel asks for) |
| Write programs in C# | **Experimental.** XDP, tc, netkit, cgroup, socket, tunnel and netfilter programs, and tracepoint, kprobe, uprobe (and their sessions), USDT, fentry, fexit, fmod_ret, LSM, iterator, syscall and perf_event programs, with arguments typed from the kernel's prototypes and tracepoint fields as typed members; struct_ops (TCP congestion controls; sched_ext schedulers, with their kfuncs); freplace, and fentry and fexit on other programs; typed maps (the kinds above) with their flags, helpers (with callbacks, format strings, timers and socket lookups), and every helper flag, mode and return value as a generated enum (socket levels and options as generated constants); kernel 5.15 or newer; the packages are on nuget.org, as a preview (`0.1.0-preview.5`). libbpf (`bpftool`) loads what the compiler writes: checked in CI ([session programs](COMPILER.md#kernel-functions-kfuncs) need kernel 7.0 for it, or `--target-kernel`) |
| Packet headers in C# (XDP, tc) | Every structure of the kernel's BTF is also a value type (`Ethhdr`, `Iphdr`, `Ipv6hdr`, `Tcphdr`, `Udphdr`, `Icmphdr`, ...), read with a bounds-checked cursor (`TryRead`, `Has` and `RefAt`) or with raw pointers from `ctx.Data` in `unsafe` code; a read the verifier would refuse is a compile error |
| C# programs reading kernel structs (tracing, CO-RE) | Every structure of the kernel's BTF has generated, typed accessors (`task_struct` and what it embeds in the core, the rest in packages named for what is in them), read with a CO-RE relocation and followed through pointers. The pinned BTF is x86_64's, so fields only arm64 has are not there yet. Every helper and every kernel function (kfunc) the pinned kernel has is callable from C#; [COMPILER.md](COMPILER.md) lists what remains |
| Load a C# program from the host by its type, `BpfObject.Load(typeof(XdpDrop))` | Works: the host's build embeds the objects of the projects it references |
| A struct shared by the program and the host (declared once, in a project or a package both reference): map values, events, hash and longest-prefix keys | Works. `RingBuffer<TEvent>` types a ring buffer's events |
| A generated class for a program, with its programs, maps and read-only globals as typed C# members: `XdpDropSkeleton.Load(new() { BlockedPort = 9999 })` | **Experimental.** Programs, maps (typed by their BTF) and integer globals, read-only and writable; typed ring buffers; programs typed by kind, with their own `Attach` |
| Test your programs (`Nbpf.Testing`, [how to](https://nbpf.io/learn/how-to/test-a-program)) | Packet builders (Ethernet, VLAN, ARP, IPv4, IPv6 and its extension headers, TCP, UDP, ICMP, ICMPv6, VXLAN, Geneve) with lengths and checksums computed, and a reader that says whether each checksum is right; a typed `BPF_PROG_TEST_RUN` for every program type the kernel can test-run; checks that say why a test must be skipped. Works with any test framework |
| Sign programs written in C#, for kernels that verify BPF signatures (6.18) | **New.** A signed loader that `BpfObject.LoadSigned` loads, or a `.upatch` for [Shirudo](https://github.com/shirudo-dev/shirudo); [not every program can be signed](https://nbpf.io/learn/how-to/sign#what-cannot-be-signed) |

It is early software. Nothing here has a stable API.

## Requirements

- the .NET 10 SDK
- Linux at runtime: 5.4 or newer for the loader, **5.15 or newer for programs compiled from C#** ([which kernels are supported](KERNELS.md))
- to [sign programs](#sign-what-you-build): Linux 6.18 or newer to verify them, and `bpftool` 7.7 or newer (or Shirudo's builder) to build them
- root or `CAP_SYS_ADMIN`, to load and attach programs; on 5.8 and newer `CAP_BPF` with `CAP_NET_ADMIN` (networking) and `CAP_PERFMON` (tracing) is enough

macOS and Windows can build the solution and run the parsing and compiler tests, but anything that loads a program needs
a Linux kernel (see [Testing](STATUS.md#testing)).

## Quick start: load an object and attach it

Given an XDP object `xdp_drop.bpf.o` with an array map `drops` and a program `Filter`:

```csharp
using Nbpf.Core;
using Nbpf.Core.ObjectFile;

using var obj = BpfObject.Load(File.ReadAllBytes("xdp_drop.bpf.o"));
using var attachment = obj.Programs["Filter"].AttachXdp("eth0");   // detaches when disposed

Console.WriteLine("dropping, press Enter to stop");
Console.ReadLine();

var drops = obj.Maps["drops"].AsTyped<uint, ulong>();
Console.WriteLine($"dropped {drops[0u]} packets");
```

`BpfObject.Load` takes an optional `BpfLoadOptions`, for example to set `static readonly` constants (`.rodata`) before
the verifier sees them. A program the verifier refuses throws `BpfVerifierException` with the kernel's log.

## Packages

The packages are on nuget.org. The current release, `0.1.0-preview.5`, is a preview, so add `--prerelease` (or a version) when you install one. (`eng/pack.sh` makes every package into `artifacts/packages/`, a folder you can use as a NuGet source, if you build them yourself.) Two meta packages split them by where the code runs:

| Meta package | Code that runs | Brings |
|---|---|---|
| `Nbpf.Kernel.All` | in the kernel (BPF programs written in C#) | `Nbpf.Kernel` (the authoring surface), `Nbpf.Compiler` (the build tool, which compiles on `dotnet build`), `Nbpf.Kernel.Types` and every `Nbpf.Kernel.Types.*` package (the kernel's structures: `.Net`, `.Fs`, `.Mm`, `.Sched`, `.Block`, `.Trace`, `.Bpf`, `.Security`, `.Drivers`, `.Virt`, `.Arch`, `.Misc`) |
| `Nbpf.Userspace.All` | in your program (loading and talking to BPF programs) | `Nbpf.Core` (the loader), `Nbpf.Btf`, `Nbpf.Elf`, and `Nbpf.SourceGen` (a build-time generator of a typed class for each program the project embeds) |

`Nbpf.Compiler.Tool` is the compiler's command line as a .NET tool (`dotnet tool install -g Nbpf.Compiler.Tool` gives `nbpf-compiler`, with `dump`, `ir`, `asm`, `obj`, `verify` and the rest); it is not in either meta package. Reference the individual packages instead to take only what you use: a program that reads no kernel structures or packet headers needs `Nbpf.Kernel` and `Nbpf.Compiler`, one that reads `task_struct` fields or a packet header (`Ethhdr`, `Udphdr`, `Tcphdr`, ...) needs `Nbpf.Kernel.Types` as well, and one that reads the fields of a socket through a kernel pointer needs `Nbpf.Kernel.Types.Net`. `Nbpf.Testing` is for a program's tests: it builds packets, runs programs on them with `BPF_PROG_TEST_RUN` and reads what they send out.

## Quick start: write the program in C#

```bash
dotnet new classlib -n XdpDrop && cd XdpDrop
dotnet add package Nbpf.Kernel.All --prerelease
```

`XdpDrop.csproj`, once the package is added (and the default `Class1.cs` deleted):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <NoWarn>CS0649;CS8618</NoWarn> <!-- a map field has no initializer by design -->
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Nbpf.Kernel.All" Version="*-*" />
  </ItemGroup>
</Project>
```

`Program.cs`, a program that drops UDP datagrams to port 13132 and counts them. The headers (`Ethhdr`, `Iphdr`, `Udphdr`, `Tcphdr`, `Ipv6hdr`, ...) are
every structure of the kernel, generated, in `Nbpf.Kernel.Structs`, with `__be16` and `__be32` fields read in host order. The kernel also has
structures named `file` and `path`: in a file that uses `System.IO` too, alias the ones you need (`using Iphdr = Nbpf.Kernel.Structs.Iphdr;`).

```csharp
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class XdpDrop
{
    static readonly ushort BlockedPort = 13132;               // set by the host before load, if it wants
    [MaxEntries(1)] static ArrayMap<uint, ulong> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip) return XdpAction.Pass;
        if (!p.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp) return XdpAction.Pass;
        if (!p.TryRead(14 + ip.Ihl * 4, out Udphdr udp)) return XdpAction.Pass;
        if (udp.Dest != BlockedPort) return XdpAction.Pass;

        var n = drops.Lookup(0);
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return XdpAction.Drop;
    }
}
```

```bash
dotnet build -c Release
```

The build writes `XdpDrop.bpf.o` next to the assembly (`bin/Release/net10.0/`), ready for the loader code above, or for the next section, which
needs no file name at all. Things to know:

- **Always optimized.** The build compiles the project with optimizations on in every configuration, Debug included, because Debug IL hides patterns the
  compiler relies on and produces errors that are not real.
- **Mistakes are compile errors, at the C# line.** A map lookup used before its null check, a packet read the verifier would refuse, a loop the verifier can't
  prove bounded, a helper the target kernel lacks, and unsupported C# constructs each have a numbered diagnostic
  (`NBPF1001`, `NBPF1004`, `NBPF6001`, `NBPF5003` and so on). `-p:NbpfTargetKernel=5.15` picks the kernel it checks against.
- **See what it produced.** The command line can print the IR and the BPF instructions, and load the result into a real
  kernel to see whether the verifier accepts it:

  ```bash
  dotnet tool install -g Nbpf.Compiler.Tool --prerelease
  nbpf-compiler asm bin/Release/net10.0/XdpDrop.dll --ref ~/.nuget/packages/nbpf.kernel/<version>/lib/net10.0
  nbpf-compiler verify bin/Release/net10.0/XdpDrop.bpf.o
  ```

  `asm` (and `ir`) need `--ref` for the folder of each `Nbpf.*` package the program uses, which the build passes by itself; `<version>` is
  the version of `Nbpf.Kernel` you restored. `verify` needs Linux and root; with `-p:NbpfVerify=true` the build runs it for you.

## Quick start: load a C# program by its type

A program that loads what a C# project compiled references that project, and has `Nbpf.Userspace.All` (or `Nbpf.Core`). Its build then carries the
objects of the projects it references inside its own assembly, so the loader finds the program by its type: no file name, nothing copied next to
the executable, and it still works published as a single file.

```xml
<!-- Host.csproj: an ordinary application -->
<ItemGroup>
  <ProjectReference Include="../XdpDrop/XdpDrop.csproj" />
  <PackageReference Include="Nbpf.Userspace.All" Version="*-*" />
</ItemGroup>
```

```csharp
using var obj = BpfObject.Load(typeof(XdpDrop));   // a type, not a type argument: a [BpfObject] class is static
using var attachment = obj.Programs["Filter"].AttachXdp("eth0");
```

Nothing else is set, in the application or in the reference: the program's project builds optimized in every configuration by itself (BPF is compiled
only from optimized IL, and an application builds as Debug), and the application is left as it is. `-p:NbpfEmbedObjects=false` turns the embedding off.

**A class for the program.** With `Nbpf.Userspace.All` the build also writes a typed class for each program it embeds, `<Type>Skeleton`, in the application's root
namespace (`NbpfSkeletonNamespace` changes it), so the names and types of the program's members are C# and not strings. Experimental:

```csharp
using var xdp = XdpDropSkeleton.Load(new() { BlockedPort = 9999 });   // the program's static readonly ushort, set before the verifier sees it
using var attachment = xdp.Filter.Attach("eth0");                     // an XdpProgram: only the ways an XDP program attaches
Console.WriteLine(xdp.Drops[0u]);                                     // a BpfMap<uint, ulong>: the types come from the object
```

A struct that is a key, a value or an event is the application's own type when it has a public one of that name (a struct declared once, in a project
or a package both sides reference; one laid out differently from the object's is a build error), and otherwise is written into the class at the offsets the object has. A global the program writes (a `static` field that is not `readonly`) is a get/set property: the host reads and writes the memory the program uses (a kernel from 5.5 maps it
into the host; an older one goes through the map syscalls). A `RingBuffer<TEvent>` is a ready `BpfRingBuf<TEvent>` (the untyped `RingBuffer` stays the map itself, to read with `AsRingBuf<T>()`). A program is the kind its section says (`XdpProgram`, `TcProgram`, `TracepointProgram`, `KprobeProgram`, `UprobeProgram`, `CgroupProgram`, `TracingProgram`), so attaching it a way its kind does not have is a compile error; the plain `BpfProgram` is its `Program`.

## Sign what you build

Linux 6.18 and newer can check a signature on a BPF program as it is loaded, so that a system can refuse programs that nobody it trusts signed. Set
`NbpfSign` in the program's project and `dotnet build` signs what it compiles:

```bash
# A key and its certificate, kept outside the repository.
openssl req -new -x509 -nodes -newkey rsa:4096 -days 3650 -subj "/CN=my BPF signer" \
  -addext basicConstraints=critical,CA:FALSE -addext keyUsage=digitalSignature \
  -keyout bpf.key -outform DER -out bpf.der
```

```xml
<!-- XdpDrop.csproj -->
<PropertyGroup>
  <NbpfSign>kernel</NbpfSign>
  <NbpfSigningKey>$(HOME)/keys/bpf.key</NbpfSigningKey>
  <NbpfSigningCertificate>$(HOME)/keys/bpf.der</NbpfSigningCertificate>
  <NbpfTargetKernel>6.18</NbpfTargetKernel>
</PropertyGroup>
```

The build writes `XdpDrop.bpf.signed` beside `XdpDrop.bpf.o`: a signed loader program, which creates the maps and loads the programs from inside the
kernel, generated and signed by `bpftool` (7.7 or newer; `NbpfBpftool` says where it is). An application that references the project embeds it, and
loads it where the certificate is in a keyring the kernel trusts:

```csharp
using var obj = BpfObject.LoadSigned(typeof(XdpDrop), new() { KeyringId = 1 });   // or XdpDropSkeleton.LoadSigned(...)
```

Linux 7.3 changed what is signed, so a signed loader works on one side of it: `NbpfTargetKernel` of 7.3 or later needs `bpftool` 7.8 or newer. Before
7.3, whoever runs a signed loader can still give it other map sizes and initial values. A signature by itself refuses nothing; a security module that
requires one does.

**[Shirudo](https://github.com/shirudo-dev/shirudo)** (open source, pre-release) is a platform that delivers signed BPF programs, which it calls
upatches, to machines that then accept no others. With `<NbpfSign>shirudo</NbpfSign>` the build has Shirudo's own builder write `XdpDrop.upatch`, which
`shirudo upatch load` loads. It signs with ML-DSA-87 keys only (`shirudo genkey`), targets its own kernel (`NbpfTargetKernel` 7.4), takes only the program
types it attaches (not tc, for one), and wants XDP programs to say which devices they are for (`NbpfShirudoXdpDevices`).

[How to sign programs](https://nbpf.io/learn/how-to/sign) has the keyrings, the settings and what cannot be signed.

## Building and testing

```bash
dotnet build
```

Tests that need no kernel run anywhere:

```bash
dotnet test tests/Nbpf.Btf.Tests tests/Nbpf.Elf.Tests tests/Nbpf.Testing.Tests tests/Nbpf.Compiler.Tests
```

The loader tests need a Linux kernel with BPF. On a Mac, `eng/test-linux.sh` runs them in a privileged Linux container
(Apple's `container`; Docker otherwise), and extra arguments go to `dotnet test`:

```bash
eng/test-linux.sh --filter FullyQualifiedName~RingBufTests
```

CI boots nine kernels in QEMU, from 5.4 to 7.4, and runs the loader suite on all of them and the compiled-program
tests on 5.15 and newer. Another job has libbpf's `bpftool` load every object the compiler writes, has the loader run
programs built with libbpf's headers, and checks that libbpf and the loader relocate the same objects into the same
instructions. CO-RE relocations are also resolved against the BTF of two dozen distribution kernels, without loading
anything. `eng/` has the scripts, and [STATUS.md](STATUS.md) has the details of each kind of test.

## Where things are

```
src/Nbpf.Core/        the loader: syscalls, programs, maps, ring and perf buffers, object loading, attach
src/Nbpf.Btf/         BTF parser and CO-RE relocation engine
src/Nbpf.Elf/         ELF reader for BPF objects
src/Nbpf.Kernel/      what C# BPF programs are written against: attributes, maps, helpers, the contexts of the program types, generated flags and enums
src/Nbpf.Kernel.Types/ the generated kernel structures (task_struct and so on), for programs that read kernel memory; its own assembly
                      because it is derived from the Linux kernel (NOTICE.md there). The accessors of the other structures are packages named
                      for what is in them (Nbpf.Kernel.Types.Net, .Fs, .Mm, ...), built from the pinned kernel BTF by eng/build-kernel-types.sh, as is the
                      context type of each tracepoint (Nbpf.Kernel.Types.Tracepoints)
src/Nbpf.SourceGen/   the skeleton generator: a typed class for each program an application embeds (an analyzer, run by the C# compiler)
src/Nbpf.Testing/     for a program's tests: packet builders and a reader, typed BPF_PROG_TEST_RUN, skip checks
src/Nbpf.Compiler/    the C# to BPF compiler and its MSBuild targets
src/Nbpf.Compiler.Tool/  the compiler's command line as a .NET tool (nbpf-compiler)
src/Nbpf.Kernel.All/, src/Nbpf.Userspace.All/  the two meta packages: everything for writing programs, and everything for loading them
tests/                one test project per library, plus the compiler's fixtures and, in tests/Interop, programs built with libbpf's headers and libbpf's side of the differential oracle
examples/             programs built from the nuget.org packages alone, outside nBPF.sln (examples/README.md): the Playground, and the code of the
                      website's tutorial; and Mistakes, programs the compiler refuses, which the browser playground shows
eng/                  scripts: Linux test runner, kernel builds, generators, packaging, the interop checks
playground/           the browser playground: C# in VS Code for the Web, with no server (playground/README.md)
website/              the documentation site, https://nbpf.io (Docusaurus): pages for learning eBPF and nBPF (concepts, a tutorial), the API reference,
                      a blog, which kernels have what, and the page that frames the playground
```

## Example

[`examples/Playground`](examples/README.md) is a program and the application that loads it, which reference only the packages (no project in `src/`) and use
the generated classes above. What it has: bounded loops of every shape, XDP programs checked with `BPF_PROG_TEST_RUN`, tracepoints on exec and
on KVM, and a kprobe and kretprobe on `kernel_clone`.

## Reading further

- [nbpf.io](https://nbpf.io): the website. Start there if you are new to eBPF: [eBPF in small steps](https://nbpf.io/learn/concepts/what-is-ebpf) explains the ideas, and the [tutorial](https://nbpf.io/learn/tutorial/setup) builds a program and its application chapter by chapter. It also has the API reference, a blog and a matrix of which helpers, program types and map types each kernel has (`website/`, built by the **Website** workflow; [STATUS.md](STATUS.md#the-website) says how to build it).
- [STATUS.md](STATUS.md): what exists and works today, milestone by milestone, with every limit that is known.
- [DESIGN.md](DESIGN.md): the plan, the architecture and why.
- [COMPILER.md](COMPILER.md): the C# to BPF compiler's plan, decisions and what each milestone settled.
- [AGENTS.md](AGENTS.md): rules for contributors and AI agents, including which docs to keep in sync.
- [KERNELS.md](KERNELS.md): which kernels are supported, and how one stops being.
- [CONTRIBUTING.md](CONTRIBUTING.md): how to build, test and send a pull request.
- [CLA.md](CLA.md): the contributor agreement, which a first pull request asks you to agree to with one comment.
- [SECURITY.md](SECURITY.md): how to report a vulnerability, privately.
- [Releases](https://github.com/aarani/nBPF/releases): the changelog, as the notes of each release.

## License

GPL-2.0-only, see [LICENSE](LICENSE): the kernel's own license, so the generated kernel types
(`src/Nbpf.Kernel.Types`, derived from the kernel's BTF) sit in the repository under the same terms as the rest. Per-file licensing is
in [REUSE.toml](REUSE.toml); the only file under another license is the contributor agreement, [CLA.md](CLA.md), which is CC-BY-3.0 like
the template it adapts. The `License = "GPL"` of a `[BpfObject]` is separate: it is the license the kernel sees on the compiled
program, and what decides whether GPL-only helpers (reading kernel memory is one) are allowed.
