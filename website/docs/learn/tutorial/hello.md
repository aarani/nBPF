---
title: "1. Your first program"
sidebar_label: "1. Your first program"
sidebar_position: 1
---

# 1. Your first program

[Open this chapter in VS Code, in your browser](/playground?sample=Hello)

You will write a program that runs inside the kernel every time any process on the machine starts a new program, and counts.
Your application will load it and print the count once a second.

## Step 1: write the program

Create `Kernel/Hello.cs`:

<!-- sample: examples/Tutorial/Kernel/Hello.cs -->
```csharp title="Kernel/Hello.cs"
using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Hello
{
    // A global variable. It lives in the kernel, and the application can read it.
    static ulong execs;

    // Runs in the kernel every time a process starts a new program.
    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        Atomic.Add(ref execs, 1);
        return 0;
    }
}
```

Line by line:

- **`[BpfObject]`** marks the class as a unit that is compiled for the kernel. The class is `static partial`, and everything in
  it is `static`: there are no objects in the kernel. `License = "GPL"` is the licence the kernel sees on the compiled program;
  some kernel features are only open to GPL-compatible programs.
- **`static ulong execs`** is a global variable. It keeps its value between runs of the program, and your application can read it.
- **`[Tracepoint("sched", "sched_process_exec")]`** chooses the [hook](../concepts/hooks.md): a tracepoint named
  `sched_process_exec`, in the group `sched`, which the kernel passes every time a process starts running a new program.
- **`OnExec`** is the program. The kernel calls it at the hook. A tracepoint program takes a `TracepointContext` and returns
  `int`; the value is not used, so return 0.
- **`Atomic.Add`** adds 1. Processes start on many CPUs at once, so two copies of `OnExec` can run at the same moment. A plain
  `execs += 1` could lose a count; `Atomic.Add` cannot.

## Step 2: build it

```bash
dotnet build Kernel
```

Among the output you will see the nBPF compiler at work:

```text
wrote .../Kernel/bin/Debug/net10.0/Hello.bpf.o (1464 bytes, 1 functions)
nbpf: 1 BPF object(s) in .../Kernel/bin/Debug/net10.0/
```

`Hello.bpf.o` is the *object file*: your program as BPF bytecode, in the same format clang produces. You will not handle this file yourself.

## Step 3: write the application

Replace `Host/Program.cs` with:

<!-- sample: examples/Tutorial/Host.Hello/Program.cs -->
```csharp title="Host/Program.cs"
using Host;

// Load the program into the kernel, then attach it to its tracepoint.
using var hello = HelloSkeleton.Load();
using var attachment = hello.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Counting new programs. Press Ctrl-C to stop.");

// Once a second, read the program's global variable.
while (!stop.Token.WaitHandle.WaitOne(1000))
    Console.WriteLine($"{hello.Execs} programs started");
```

- **`HelloSkeleton`** is a class the build generated for you from `Hello`. Each `[BpfObject]` class of the `Kernel` project gets one,
  named after it, in the application's namespace (`Host`). The object file travels inside `Host.dll`, so there is no file to find at run
  time. (If two projects you reference each have a `Hello`, their classes get the project's name in front, such as `KernelHelloSkeleton`.)
- **`Load()`** hands the program to the kernel. This is the moment the [verifier](../concepts/verifier.md) checks it.
- **`hello.OnExec.Attach()`** attaches the program to its tracepoint. Until this line the program is loaded but never called.
- **`hello.Execs`** is the program's global variable `execs`, read from the kernel each time you ask.
- Both are in `using` statements. Disposing the attachment detaches the program, and disposing the skeleton removes it from the
  kernel, so nothing is left behind when the application exits.

## Step 4: run it

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

```text
Counting new programs. Press Ctrl-C to stop.
0 programs started
0 programs started
```

Open a second terminal and run a few commands: `ls`, `date`, anything. Each one is a process starting a program, and the count
goes up:

```text
3 programs started
7 programs started
```

On a busy machine it climbs by itself. Press Ctrl-C to stop.

## What just happened

1. `dotnet build` compiled `Hello` twice: once to .NET code as usual, and once, by the nBPF compiler, to BPF bytecode.
2. The application gave the bytecode to the kernel, which verified it and translated it to machine code.
3. The application attached it to the tracepoint.
4. From then on, the kernel ran your function at every exec, on whichever CPU it happened, with no switch to your process.
5. Your application read the counter out of kernel memory once a second.

No clang, no C, no native library: one language and one build.

## Try it

- Change the tracepoint to `("sched", "sched_process_exit")` and count processes that end.
- Add a second global and a second method on another tracepoint in the same class. The skeleton gets a property for each.
- Write `execs.ToString()` inside `OnExec` and build. The compiler tells you that a program cannot call into the .NET class
  library ([why](../concepts/verifier.md#what-c-you-can-use)).

Next: [remember things in a map](maps.md).
