---
title: How the pieces fit together
sidebar_position: 2
---

# How the pieces fit together

Anything built with eBPF has two halves:

- **The program**, which runs in the kernel. It is small and restricted, and it does the part that must happen where the event
  happens: count it, measure it, decide about it.
- **The application**, which runs like any other process (in *user space*). It puts the program into the kernel, and then reads what
  the program collected, shows it, stores it, or changes the program's settings.

The two share memory through [maps](maps.md). That is how they talk.

```text
   your application (.NET)                    the kernel
 ┌──────────────────────────┐          ┌────────────────────────────────┐
 │ load the program ────────┼────────► │ verifier: is it safe?          │
 │ attach it to a hook ─────┼────────► │ hook ──► your program runs     │
 │ read and write maps ◄────┼────────► │ maps                           │
 └──────────────────────────┘          └────────────────────────────────┘
```

## The life of a program

1. **Write it.** A function, in the restricted C# that nBPF compiles.
2. **Compile it.** The result is *BPF bytecode*: instructions for a small virtual machine the kernel defines. It is stored in an
   *object file*, which also describes the maps the program uses.
3. **Load it.** The application hands the bytecode to the kernel. The code that does this is called a *loader*.
4. **Verify it.** The kernel's [verifier](verifier.md) reads every instruction and refuses the program if it cannot prove it safe.
   An accepted program is translated to the machine's own instructions, so it runs at full speed.
5. **Attach it.** A loaded program does nothing yet. The application attaches it to a [hook](hooks.md), and from then on the
   kernel calls it whenever the event happens.
6. **Talk to it.** While it runs, the program and the application read and write the same maps.
7. **Detach it.** When the application lets go of the attachment, the kernel stops calling the program and frees it.

## Where nBPF comes in

Traditionally the two halves are written in different languages with different tools: the program in C, compiled with clang, and
the application in C, Go or Rust with a loader library. With nBPF both halves are C# and both are built by `dotnet build`:

| Step | With nBPF |
|---|---|
| Write | A `static` class marked `[BpfObject]`, in a class library project |
| Compile | `dotnet build`. The package `Nbpf.Compiler` turns the class into an object file. No clang |
| Load, verify | `HelloSkeleton.Load()` in your application. nBPF talks to the kernel directly. No libbpf, no native library |
| Attach | `hello.OnExec.Attach()` |
| Talk | Maps and global variables are typed members: `hello.Execs` |
| Detach | `Dispose`, or the end of a `using` |

So an nBPF solution is two ordinary projects:

```text
Kernel/   a class library: the programs.          References Nbpf.Kernel.All
Host/     an application: loads and talks to them. References Nbpf.Userspace.All and the Kernel project
```

The application's build finds the programs of the project it references, carries them inside its own assembly, and generates a
class for each (the *skeleton*) so that the program's maps, globals and entry points are C# members with the right types.

:::tip You can use one half without the other
The loader half of nBPF also loads object files made by other tools. See [Load an object file you already have](../how-to/load-an-object.md).
:::

Next: [hooks](hooks.md), the places a program can run.
