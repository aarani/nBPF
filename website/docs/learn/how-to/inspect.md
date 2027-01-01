---
title: See what the compiler made
sidebar_position: 3
---

# See what the compiler made

`dotnet build` turns each `[BpfObject]` class into a file, `<Class>.bpf.o`, next to the project's assembly (`bin/Debug/net10.0/`).
When you want to know what is in it, or why something was refused, use the compiler's command line.

```bash
dotnet tool install -g Nbpf.Compiler.Tool --prerelease
```

This gives you `nbpf-compiler`.

## The BPF instructions

`asm` prints the instructions of every program in an assembly. This is `Hello` from the
[first chapter](../tutorial/hello.md) of the tutorial:

```bash
nbpf-compiler asm Kernel/bin/Debug/net10.0/Kernel.dll --type Hello \
    --ref ~/.nuget/packages/nbpf.kernel/0.1.0-preview.6/lib/net10.0
```

```text
object Hello

Hello.OnExec:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = global[execs] ll
    2: r2 = 0x1
    3: lock *(u64 *)(r1 + 0x0) += r2
    4: w0 = 0x0
    5: exit
        ; insn 0: GlobalData execs
```

The whole program is five instructions: take the address of the global, add 1 to it atomically, return 0.

- `--ref` names the folder of each `Nbpf.*` package the program uses, so the tool can read their types. A program that uses kernel
  structures needs a `--ref` for those packages too (`nbpf.kernel.types`, `nbpf.kernel.types.net`, ...). The build passes these by
  itself; on the command line you do.
- `--type` and `--method` narrow the output.
- `--lines` adds the C# line each instruction came from.

`ir` prints the step before: the compiler's own representation, with what it knows about every pointer.

## Ask the kernel

`verify` loads an object file into the running kernel, so the real verifier reads it. It needs Linux and root.

```bash
sudo nbpf-compiler verify Kernel/bin/Debug/net10.0/Hello.bpf.o
```

A refusal is reported at the C# line it came from, as an `NBPF7...` error with advice. The build can do the same on every
build:

```bash
sudo dotnet build Kernel -p:NbpfVerify=true
```

## Build settings

| Property | What it does |
|---|---|
| `-p:NbpfTargetKernel=6.1` | The oldest kernel the programs must load on. Helpers newer than it are compile errors. The default, and the minimum, is 5.15 |
| `-p:NbpfVerify=true` | Load every program into the running kernel during the build |
| `-p:NbpfOptimizePrograms=false` | Write the plain translation of the programs, without the compiler's optimizations: to tell what the optimizer did from what the program does |
| `-p:NbpfEmbedObjects=false` | In an application: do not carry the referenced projects' object files inside the assembly |
| `NbpfSkeletonNamespace` | In an application: the namespace of the generated skeleton classes. The default is the project's root namespace |

## Things to know about the build

- **Programs are always compiled optimized**, in Debug too. The compiler reads the optimized form of your C#, and the project
  with the programs sets this by itself.
- **The BPF code is optimized too**, unless you turn it off. A header you only read fields of is read from the packet instead of being copied to
  the stack, and needless moves, masks and duplicate returns are removed. A method a program calls from one place, or a very short one, becomes part
  of the program; mark it `[MethodImpl(MethodImplOptions.NoInlining)]` to keep it a function of its own. A short loop that walks the packet by its
  counter is written out round by round, which is the one case where the optimized program can be the longer one.
- **The object file is a normal one.** Other loaders, such as libbpf and `bpftool`, load what the compiler writes. CI checks this.
