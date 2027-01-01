<p align="center">
  <img src="https://nbpf.io/img/logo.svg" alt="nBPF logo" width="96" height="96">
</p>

<h1 align="center">nBPF</h1>

<p align="center">
  eBPF in C#: write the program that runs in the Linux kernel and the application that loads it.<br>
  No clang, no libbpf.
</p>

<p align="center">
  <a href="https://nbpf.io">Website</a> ·
  <a href="https://nbpf.io/learn/tutorial/setup">Tutorial</a> ·
  <a href="https://nbpf.io/playground">Playground</a> ·
  <a href="https://www.nuget.org/packages?q=Nbpf">Packages</a> ·
  <a href="https://github.com/aarani/nBPF/releases">Releases</a>
</p>

<p align="center">
  <a href="https://github.com/aarani/nBPF/actions/workflows/ci.yml"><img
    src="https://github.com/aarani/nBPF/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI on main"></a>
  <a href="https://www.nuget.org/packages/Nbpf.Userspace.All"><img
    src="https://img.shields.io/nuget/vpre/Nbpf.Userspace.All" alt="NuGet version"></a>
  <a href="https://github.com/aarani/nBPF/blob/main/LICENSE"><img
    src="https://img.shields.io/badge/license-GPL--2.0--only-blue" alt="License: GPL-2.0-only"></a>
</p>

## Why nBPF

- **One language, one build.** `dotnet build` compiles your C# program to BPF. No clang, kernel headers or Makefile.
- **Nothing native to ship.** The loader calls `bpf(2)` and reads ELF and BTF itself, as
  [`cilium/ebpf`](https://github.com/cilium/ebpf) does for Go: no libbpf, libelf or zlib.
- **Verifier mistakes at your C# line.** A map value used before its null check, an unchecked packet read or a loop with
  no bound [fails the build](https://nbpf.io/learn/tutorial/when-it-fails).
- **The kernel as C# types.** [Kernel structures](https://nbpf.io/learn/concepts/kernel-data), packet headers, helpers,
  kernel functions and flags come from the kernel's headers and BTF, and one compiled object runs on different kernels.
- **Both halves typed.** The application gets a class for each program, with its programs, maps and integer globals
  as members.
- **Tests without traffic.** [`Nbpf.Testing`](https://nbpf.io/learn/how-to/test-a-program) builds packets and runs your
  program on them in the kernel.
- **Run on real kernels.** CI boots nine of them, from 5.4 to 7.4, and has libbpf load what the compiler writes.

Curious first? The [playground](https://nbpf.io/playground) compiles C# programs in your browser.

It is not for you yet if you need a stable API, Windows eBPF or a tested architecture other than x86_64.

## Quick start

`Kernel/XdpDrop.cs`, a program that drops UDP datagrams for one port and counts them:

```csharp
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class XdpDrop
{
    static readonly ushort BlockedPort = 13132;               // the application may set it before load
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

`Host/Program.cs`, which loads it through the class the build generates for it:

```csharp
using Host;

using var xdp = XdpDropSkeleton.Load(new() { BlockedPort = 9999 });
using var attachment = xdp.Filter.Attach("lo");           // detached when disposed
Console.ReadLine();
Console.WriteLine($"dropped {xdp.Drops[0u]} packets");
```

With the .NET 10 SDK, on Linux 5.15 or newer:

```bash
dotnet new classlib -n Kernel      # the programs
dotnet new console -n Host         # the application that loads them
dotnet add Kernel package Nbpf.Kernel.All --prerelease
dotnet add Host package Nbpf.Userspace.All --prerelease
dotnet add Host reference Kernel
# add the two files above, then
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

In another terminal, `echo hi > /dev/udp/127.0.0.1/9999` sends it a datagram to drop; Enter then stops the program and
prints the count. The build warns that the map field is never assigned, which is by design: the
[tutorial](https://nbpf.io/learn/tutorial/setup) silences it and goes on from here.

### A `.bpf.o` you already have

The loader does not care who compiled a program. With `Nbpf.Userspace.All`, on Linux 5.4 or newer
([more](https://nbpf.io/learn/how-to/load-an-object)):

```csharp
using Nbpf.Core;
using Nbpf.Core.ObjectFile;

using var obj = BpfObject.Load(File.ReadAllBytes("xdp_drop.bpf.o"));
using var attachment = obj.Programs["Filter"].AttachXdp("eth0");
var drops = obj.Maps["drops"].AsTyped<uint, ulong>();
```

## Is it ready?

It is early software: the packages are previews and no API is stable. The **loader** is the mature part. The
**compiler**, for programs written in C#, and the **generated classes** are experimental.

> **AI disclosure:** nBPF is developed with [Claude](https://claude.com/claude-code), Anthropic's AI model, working
> through Claude Code. Across the whole project (library code, tests, fixtures, build scripts and these docs), the
> majority of the code is written by Claude under the maintainer's supervision. Evaluate it as you would any other
> dependency before relying on it, especially code that loads programs into a kernel.
>
> If you contribute with Claude's help, please leave its attribution trailers (`Co-Authored-By: Claude …`,
> `Claude-Session: …`) out of your commits and pull requests. This note already covers it.

## What does not work yet

### Where it runs

- Nothing below Linux 5.4, and no programs written in C# below 5.15 ([KERNELS.md](KERNELS.md)).
- The test suite runs on x86_64 only. arm64, where CI boots `dotnet nbpf` with the examples, and other architectures are
  best effort ([KERNELS.md](KERNELS.md)).
- No eBPF for Windows ([goals](docs/goals-and-scope.md#goals-and-non-goals)).
- Programs do not build on Windows with the published packages; the next release fixes that ([#275]).
- NativeAOT is untested; `BpfObject.Load(typeof(T))` throws under it, which the generated classes avoid ([#61]).

### Programs written in C#

- Only a subset: no `new` objects or arrays, strings, floats, exceptions or recursion
  ([open items](docs/compiler/open-items.md#language)).
- Signed `/` and `%` do not compile; use unsigned operands ([#56]).
- Structs cannot be copied, and maps cannot be passed to methods ([#57]).
- Tail calls work from XDP programs only ([#50]).
- Some loops the kernel would accept are refused, such as `i *= 2` ([#55]).
- Some other valid code is refused too ([#154], [#125], [#203]).
- Some programs build and the kernel refuses them, such as one that never releases a socket ([#213], [#204], [#50]).
- A misspelled tracepoint or kernel function name can build, and fail only at load or attach ([#60]).
- Kernel structures and functions that only arm64 or a kernel newer than 7.0 has are missing ([#62], [#160]).
- A few generated kernel functions cannot be used, `BpfIterNumNext` among them ([#160]).
- `__kconfig` values cannot be declared ([#233]).
- libbpf loads a probe session program only on 7.0 or newer, unless built for an older target
  ([kfuncs](docs/compiler/kfuncs-and-externs.md)).

### Loading and tools

- A refusal at run time gives the kernel's log, not your C# line ([#246]).
- The generated classes fail to compile for some names ([#161]).
- clang objects with jump tables (indirect jumps) do not load ([#209]).
- XDP hardware offload cannot succeed ([#159]).
- A malformed object file can crash the process, so load only files you trust ([#158]).
- No benchmarks, and XDP has not been tested on a physical network card ([#61]).

## Requirements

- The .NET 10 SDK. Building needs no Linux kernel, so a Mac can build too.
- To run: Linux 5.4 or newer, and 5.15 or newer for programs compiled from C# ([KERNELS.md](KERNELS.md)).
- Root or `CAP_SYS_ADMIN`; from Linux 5.8, `CAP_BPF` with `CAP_NET_ADMIN` (networking) and `CAP_PERFMON` (tracing).

## Packages

| For | Add |
|---|---|
| Programs that run in the kernel, written in C# | `Nbpf.Kernel.All` |
| An application that loads programs | `Nbpf.Userspace.All` |
| Tests of your programs | `Nbpf.Testing` |
| Seeing what the compiler made (`nbpf-compiler`) | `Nbpf.Compiler.Tool`, a .NET tool |
| Running your tests on every supported kernel (`dotnet nbpf`) | `Nbpf.Tool`, a .NET tool |

All are on [nuget.org](https://www.nuget.org/packages?q=Nbpf) as previews, so add `--prerelease`; `Nbpf.Tool` is there
from the release after `0.1.0-preview.6`.
[Choose your packages](https://nbpf.io/learn/how-to/packages) says what each brings and how to take less.

## Building and testing

```bash
dotnet build
for t in Btf Elf Testing Compiler Tool; do dotnet test "tests/Nbpf.$t.Tests"; done   # these need no kernel
eng/test-linux.sh                                  # the loader tests, in a privileged Linux container
eng/test-linux.sh --filter FullyQualifiedName~RingBufTests      # extra arguments go to dotnet test
```

The container is Apple's `container` on a Mac and Docker otherwise. CI also boots the [supported kernels](KERNELS.md) in
QEMU with `dotnet nbpf`, which [does the same from a checkout](docs/testing/test-kernels.md#older-kernels-in-qemu) on
Linux, macOS or Windows, and compares with libbpf; [running the tests](docs/testing/running-tests.md) describes each kind
of test.

## Where things are

```
src/Nbpf.Core/            the loader: syscalls, programs, maps, ring and perf buffers, attach
src/Nbpf.Btf/             BTF parser and CO-RE relocation engine
src/Nbpf.Elf/             ELF reader for BPF objects
src/Nbpf.Kernel/          what C# BPF programs are written against
src/Nbpf.Kernel.Types*/   the generated kernel structures, derived from the Linux kernel (NOTICE.md there)
src/Nbpf.Compiler/        the C# to BPF compiler and its MSBuild targets
src/Nbpf.Compiler.Tool/   the compiler's command line, nbpf-compiler
src/Nbpf.Tool/            dotnet nbpf: your programs and tests on kernels booted in QEMU
src/Nbpf.SourceGen/       generates a typed class for each program an application embeds
src/Nbpf.Testing/         packet builders, test runs and skip checks, for a program's tests
src/Nbpf.*.All/           the two meta packages
tests/                    the tests, the compiler's fixtures and the libbpf interop programs
examples/                 the tutorial's code, a playground program and deliberate mistakes (examples/README.md)
eng/                      scripts: test runners, kernel builds, generators, packaging
playground/               the browser playground (playground/README.md)
docs/                     design and reference documents, indexed in docs/README.md
website/                  the documentation site, https://nbpf.io
```

## Reading further

- [nbpf.io](https://nbpf.io): [eBPF in small steps](https://nbpf.io/learn/concepts/what-is-ebpf), the
  [tutorial](https://nbpf.io/learn/tutorial/setup), the API reference and which kernel has what.
- [docs/](docs/README.md): the design and reference documents, one topic to a file: the loader, attaching, the compiler,
  testing and the plan.
- [CONTRIBUTING.md](CONTRIBUTING.md), [CLA.md](CLA.md) and [AGENTS.md](AGENTS.md): how to contribute.
- [SECURITY.md](SECURITY.md): how to report a vulnerability, privately.

## License

GPL-2.0-only, see [LICENSE](LICENSE): the kernel's own license, so the generated kernel types
(`src/Nbpf.Kernel.Types`, derived from the kernel's BTF) sit in the repository under the same terms as the rest.
Per-file licensing is in [REUSE.toml](REUSE.toml); the only file under another license is the contributor agreement,
[CLA.md](CLA.md), which is CC-BY-3.0 like the template it adapts. The `License = "GPL"` of a `[BpfObject]` is separate:
it is the license the kernel sees on the compiled program, and what decides whether GPL-only helpers (reading kernel
memory is one) are allowed.

[#50]: https://github.com/aarani/nBPF/issues/50
[#55]: https://github.com/aarani/nBPF/issues/55
[#56]: https://github.com/aarani/nBPF/issues/56
[#57]: https://github.com/aarani/nBPF/issues/57
[#60]: https://github.com/aarani/nBPF/issues/60
[#61]: https://github.com/aarani/nBPF/issues/61
[#62]: https://github.com/aarani/nBPF/issues/62
[#125]: https://github.com/aarani/nBPF/issues/125
[#154]: https://github.com/aarani/nBPF/issues/154
[#158]: https://github.com/aarani/nBPF/issues/158
[#159]: https://github.com/aarani/nBPF/issues/159
[#160]: https://github.com/aarani/nBPF/issues/160
[#161]: https://github.com/aarani/nBPF/issues/161
[#203]: https://github.com/aarani/nBPF/issues/203
[#204]: https://github.com/aarani/nBPF/issues/204
[#209]: https://github.com/aarani/nBPF/issues/209
[#213]: https://github.com/aarani/nBPF/issues/213
[#233]: https://github.com/aarani/nBPF/issues/233
[#246]: https://github.com/aarani/nBPF/issues/246
[#275]: https://github.com/aarani/nBPF/issues/275
