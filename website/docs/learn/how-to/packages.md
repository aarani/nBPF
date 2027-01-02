---
title: Choose your packages
sidebar_position: 1
---

# Choose your packages

nBPF is split by where the code runs. Most projects need one of two meta packages.

| Your project | Add | It brings |
|---|---|---|
| Programs that run in the kernel, written in C# | `Nbpf.Kernel.All` | `Nbpf.Kernel` (attributes, maps, helpers), `Nbpf.Compiler` (compiles on `dotnet build`), `Nbpf.Kernel.Types` and every `Nbpf.Kernel.Types.*` package (the kernel's structures) |
| An application that loads programs | `Nbpf.Userspace.All` | `Nbpf.Core` (the loader), `Nbpf.Btf`, `Nbpf.Elf`, `Nbpf.SourceGen` (generates the skeleton classes) |

```bash
dotnet add package Nbpf.Kernel.All --prerelease      # in the project with the programs
dotnet add package Nbpf.Userspace.All --prerelease   # in the application
```

The releases are previews, so `--prerelease` (or an explicit `--version`) is needed.

## Taking less

You can reference the individual packages instead.

**For programs:**

| Package | You need it when |
|---|---|
| `Nbpf.Kernel` | Always |
| `Nbpf.Compiler` | Always: without it nothing is compiled to BPF |
| `Nbpf.Kernel.Types` | The program reads kernel structures (`Vmlinux.CurrentTask()`, `task_struct`) or packet headers (`Ethhdr`, `Iphdr`, `Udphdr`, `Tcphdr`) |
| `Nbpf.Kernel.Types.Net` | It reads sockets and other networking structures of the kernel |
| `Nbpf.Kernel.Types.Tracepoints` | A tracepoint program reads the fields of its event |
| `Nbpf.Kernel.Types.Fs`, `.Mm`, `.Sched`, `.Block`, `.Trace`, `.Bpf`, `.Security`, `.Drivers`, `.Virt`, `.Arch`, `.Misc` | It reads structures of that part of the kernel |

**For applications:**

| Package | You need it when |
|---|---|
| `Nbpf.Core` | Always. It brings `Nbpf.Btf` and `Nbpf.Elf` |
| `Nbpf.SourceGen` | You want the generated skeleton classes (`HelloSkeleton`). Without it, load with `BpfObject.Load(typeof(Hello))` and find maps and programs by name |
| `Nbpf.Testing` | In a test project: [packet builders, test runs and skip checks](test-a-program.md) |

## The command-line tool

`Nbpf.Compiler.Tool` is the compiler as a .NET tool, for looking at what it produces. It is in neither meta package:

```bash
dotnet tool install -g Nbpf.Compiler.Tool --prerelease
```

See [what the compiler made](inspect.md).

`Nbpf.Tool` is `dotnet nbpf`, which runs your programs and tests on Linux kernels booted in QEMU, from Linux, macOS or
Windows; see [test on every kernel](test-on-every-kernel.md). You need it installed to type its commands, not for
`NbpfVerify`: `Nbpf.Compiler` carries it.

## Licence

nBPF is GPL-2.0-only. The `Nbpf.Kernel.Types` packages are generated from the Linux kernel's type information, and the kernel is
GPL-2.0. Read the [notice](https://github.com/aarani/nBPF/blob/main/src/Nbpf.Kernel.Types/NOTICE.md) before you ship something
that includes them.
