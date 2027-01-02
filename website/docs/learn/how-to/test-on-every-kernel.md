---
title: Test on every kernel
sidebar_position: 5
---

# Test on every kernel

Only a Linux kernel can load an eBPF program, and each kernel's verifier decides for itself. A program that loads on your machine can be refused on an older
kernel, and on Windows or macOS you have no kernel to ask. `dotnet nbpf` boots Linux kernels in [QEMU](https://www.qemu.org), an emulator that runs a whole
computer as an ordinary program on yours, and runs your programs and tests inside them. You need no Linux, no administrator rights, and nothing set up in the
virtual machine: the tool does all of it.

## 1. Install QEMU

It is the one thing you install by hand.

| Your system | Command |
|---|---|
| Windows | `winget install SoftwareFreedomConservancy.QEMU`, or the installer from [qemu.weilnetz.de](https://qemu.weilnetz.de/w64/) |
| macOS on Apple silicon | `brew install qemu`, with [Homebrew](https://brew.sh) |
| macOS on Intel | `sudo port install qemu`, with [MacPorts](https://www.macports.org): Homebrew compiles it from source there, which takes a long while |
| Ubuntu, Debian | `sudo apt install qemu-system-x86` (on an arm64 machine: `qemu-system-arm`) |
| Fedora, RHEL | `sudo dnf install qemu-kvm` |

The tool looks on your `PATH` and where these install it, so there is nothing to configure. If yours is somewhere else, name it with `--qemu` or the
`NBPF_QEMU` environment variable.

## 2. Install the tool

```bash
dotnet tool install -g Nbpf.Tool --prerelease
```

It comes with the releases after `0.1.0-preview.6`. Until the next one is on nuget.org, run it from a checkout of nBPF instead, with
`dotnet run --project src/Nbpf.Tool -- test examples/Tutorial` where this page says `dotnet nbpf test`.

On Windows your projects need packages newer than `0.1.0-preview.6` too: up to that release the compiler could not build a program there.

## 3. Run it

In the folder of your solution, or of the [tutorial](../tutorial/setup.md)'s code:

```bash
dotnet nbpf test
```

It builds your projects, finds the ones with [programs](../tutorial/hello.md) and the ones with [tests](test-a-program.md), and then, for each kernel, starts
a virtual machine, loads every program into it and runs the tests there. The first run downloads the kernels (11 to 19 MB each) and the virtual machine's image, .NET and the
network commands (about 110 MB), some 270 MB for all the series, and keeps them; later runs download nothing.

You choose the kernels:

| Command | The kernels |
|---|---|
| `dotnet nbpf test` | every [supported series](https://github.com/aarani/nBPF/blob/main/KERNELS.md) your programs can load on: from 5.15, or from your `NbpfTargetKernel` |
| `dotnet nbpf test --kernels target` | your target alone, which is quick: one virtual machine |
| `dotnet nbpf test --kernels 5.15,6.12` | the ones you name |

You can also give it one project, `dotnet nbpf test Tests/Tests.csproj`, and pass `--filter` as you would to `dotnet test`.

A kernel older than your target runs nothing of the project, even when you name it: the report says `not run`. Tests that load none of your compiled programs
run there from the built assembly, `dotnet nbpf test Tests/bin/Release/net10.0/Tests.dll --kernels 5.4`.

Test projects of both kinds that `dotnet test` knows work: those with `Microsoft.NET.Test.Sdk` (VSTest), and those of Microsoft.Testing.Platform, such as
[MSTest's and xunit v3's](https://github.com/aarani/nBPF/tree/main/examples/TestingPlatform), which are programs of their own.

### Tests that set up a network

The virtual machine has .NET, a shell, the basic commands of Microsoft's Ubuntu runtime image, and `ip`, `tc`, `ss`, `bridge`, `ping`, `nft`, `iptables`,
`ethtool`, `bpftool` and `modprobe`. Your tests run as root in it, so one can make a network namespace and a veth pair, attach your program to it and send
real packets through. [`examples/Network`](https://github.com/aarani/nBPF/tree/main/examples/Network) does that with the tutorial's firewall:

```bash
dotnet nbpf test examples/Network
```

`iptables` there is the one that writes nftables rules, as on Ubuntu. To try a program on a single packet without any of this, use
[`Nbpf.Testing`](test-a-program.md).

## 4. Read the report

Each kernel gets a section, and a table at the end has one line for each:

```text
== Linux 5.15.227 (x86_64, KVM), 4 s: passed
  verify: 8 of 8 object(s) accepted
  tests Tests: 3 passed, 0 failed, 0 skipped

   ... a section for each kernel ...

Linux      arch    verify         tests                                time  result
5.15.227   x86_64  8/8 accepted   3 passed, 0 failed, 0 skipped         4 s  passed
6.1.196    x86_64  8/8 accepted   3 passed, 0 failed, 0 skipped         4 s  passed
6.6.166    x86_64  8/8 accepted   3 passed, 0 failed, 0 skipped         4 s  passed
6.12.123   x86_64  8/8 accepted   3 passed, 0 failed, 0 skipped         4 s  passed
6.18.64    x86_64  8/8 accepted   3 passed, 0 failed, 0 skipped         4 s  passed
7.3.11     x86_64  8/8 accepted   3 passed, 0 failed, 0 skipped         4 s  passed
7.4        x86_64  8/8 accepted   3 passed, 0 failed, 0 skipped         4 s  passed
```

That is the tutorial's code: eight object files and three tests.

- **verify** is how many of your programs' object files the kernel's verifier accepted. A refusal is printed as an error at the line of C# it came from,
  ending in the kernel that refused, such as `[Linux 5.15.227]`.
- **tests** counts your tests on that kernel. A failed one is printed with its message and stack trace.
- The command's exit code is 1 if any kernel failed, so a script or a CI job stops there.

With `--results <folder>` the tool keeps each kernel's test report (`.trx`), the output of each step and the kernel's own messages (`console.log`). If a
virtual machine does not start, the last lines of those messages are printed.

## 5. Check every build

The build can ask a kernel about your programs each time. This is the tutorial's project with the programs:

<!-- sample: examples/Tutorial/Kernel/Kernel.csproj -->
```xml title="Kernel/Kernel.csproj"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <!-- A map is a field with no initializer: the nBPF compiler gives it its meaning. -->
    <NoWarn>CS0649;CS8618</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Nbpf.Kernel.All" Version="0.1.0-preview.6" />
  </ItemGroup>
</Project>
```

Add one line to its `PropertyGroup`:

```xml
<NbpfVerify>true</NbpfVerify>
```

Or turn it on for one build:

```bash
dotnet build -p:NbpfVerify=true
```

On Windows and macOS the build now boots your target's kernel and loads every program into it. A program the kernel refuses fails the build, at the C# line,
and your editor shows it there. Nothing else is needed: the package that compiles your programs has the tool in it, so you only installed QEMU. (This needs
`Nbpf.Kernel.All` newer than `0.1.0-preview.6`.) To ask more kernels, set `NbpfVerifyKernels` in the project to `all` or a list such as `5.15,6.12`.

On Linux, `NbpfVerify` loads into the kernel you are running, which needs root; set `NbpfVerifyKernels` to boot kernels there too.

## How fast it is

The virtual machine runs at close to your machine's speed when the system lets QEMU use the processor's virtualization support:

| Your system | What is used | If it is not available |
|---|---|---|
| Linux | KVM | give your user access to `/dev/kvm`: `sudo usermod -aG kvm $USER`, then log in again |
| macOS | Hypervisor framework (HVF) | nothing to turn on |
| Windows | Windows Hypervisor Platform (WHPX) | turn it on in "Turn Windows features on or off", and restart |

Where none works, QEMU emulates the processor. The tool says so and why, and everything still runs, only slower. It also emulates on an Intel Mac that is
itself a virtual machine, such as GitHub's `macos-15-intel` runner: Apple's hypervisor stops such a machine altogether after a couple of dozen guests.
`--accel hvf` uses it anyway.

What one kernel costs, from boot to report, for the tutorial's eight programs and three tests on GitHub's runners:

| The kernel runs | Time |
|---|---|
| with KVM (Linux) | 3 to 5 s |
| with WHPX (Windows) | 9 to 15 s |
| emulated, of the machine's own architecture | 31 to 120 s |
| emulated, arm64 on an x86_64 machine | 27 to 31 s |
| emulated, x86_64 on an arm64 machine | 63 to 70 s |

Seven kernels take about half a minute with KVM and about five minutes emulated. A larger test suite takes longer in proportion, and emulation
magnifies it: `--kernels target` while you work, and all of them before you push, is a reasonable habit.

The kernel has your machine's architecture. `--arch arm64` or `--arch x86_64` boots the other one, which is always emulated.

## Without a network

Download everything once, then forbid the tool to fetch:

```bash
dotnet nbpf kernels --fetch
dotnet nbpf test --offline
```
