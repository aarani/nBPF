---
title: "7. Probe a kernel function"
sidebar_label: "7. Probe a kernel function"
sidebar_position: 7
---

# 7. Probe a kernel function

[Open this chapter in VS Code, in your browser](/playground?sample=Timing)

Tracepoints exist only where the kernel's developers put them. A **kprobe** runs your program when almost any function inside the
kernel is called, and a **kretprobe** when it returns. With the pair you can count calls, look at arguments and results, and
measure how long the function took.

The function here is `kernel_clone`, which creates every new process and every new thread. The program counts both kinds and
measures the time each call takes.

## Step 1: write the program

Create `Kernel/Timing.cs`:

<!-- sample: examples/Tutorial/Kernel/Timing.cs -->
```csharp title="Kernel/Timing.cs"
using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Timing
{
    // The kernel's CLONE_THREAD flag: the new task is a thread of the same process.
    const ulong CloneThread = 0x10000;

    // Thread id -> when its call to kernel_clone began. The entry probe writes it, the return probe takes it out.
    [MaxEntries(8192)] static HashMap<uint, ulong> started;

    static ulong processes;
    static ulong threads;
    static ulong failures;
    static ulong totalNanos;

    // Runs when kernel_clone is entered. The parameter is the function's own first argument.
    [Kprobe("kernel_clone")]
    public static int Enter(KPtr<Vmlinux.KernelCloneArgs> args)
    {
        if ((args.Flags & CloneThread) != 0)
            Atomic.Add(ref threads, 1);
        else
            Atomic.Add(ref processes, 1);

        var tid = (uint)Bpf.GetCurrentPidTgid();
        var now = Bpf.KtimeGetNs();
        started.Update(tid, now);
        return 0;
    }

    // Runs when kernel_clone returns. The parameter is what it returned: the new task's id, or a negative error.
    [Kretprobe("kernel_clone")]
    public static int Return(int child)
    {
        var tid = (uint)Bpf.GetCurrentPidTgid();
        var since = started.Lookup(tid);
        if (since.IsNull)
            return 0; // The call began before this program was attached.

        var took = Bpf.KtimeGetNs() - since.Value;
        started.Delete(tid);

        if (child < 0)
            Atomic.Add(ref failures, 1);
        else
            Atomic.Add(ref totalNanos, took);
        return 0;
    }
}
```

What is new:

- **Two programs in one object.** `Enter` and `Return` share the map and the globals, which is how they work together.
- **`[Kprobe("kernel_clone")]`** runs at the function's entry. The method's parameters are the function's own arguments, in order.
  `kernel_clone` takes a pointer to a `kernel_clone_args`, so the parameter is a `KPtr<Vmlinux.KernelCloneArgs>`. The compiler
  checks the types against the kernel's description of the function.
- **`args.Flags`** reads a field through that pointer, exactly as in chapter 4.
- **`[Kretprobe("kernel_clone")]`** runs when the function returns, and its parameter is the return value.
- **The map joins the two.** The entry and the return are separate runs of separate programs, with no shared local variables. So
  the entry stores the start time under the thread id, and the return looks it up, computes the difference and deletes the entry.
  This pattern, store at entry and collect at return, is how every latency tool in eBPF works.
- **`since.IsNull`** covers a call that was already in progress when the program was attached: it returns without ever having
  been seen entering.

## Step 2: write the application

Replace `Host/Program.cs`:

<!-- sample: examples/Tutorial/Host.Timing/Program.cs -->
```csharp title="Host/Program.cs"
using Host;

using var timing = TimingSkeleton.Load();
using var enter = timing.Enter.Attach();
using var exit = timing.Return.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Timing kernel_clone. Press Ctrl-C to stop.");

while (!stop.Token.WaitHandle.WaitOne(2000))
{
    var made = timing.Processes + timing.Threads - timing.Failures;
    var average = made == 0 ? 0 : timing.TotalNanos / made / 1000;
    Console.WriteLine($"{timing.Processes} processes, {timing.Threads} threads, {timing.Failures} failed, {average} microseconds each");
}
```

Each program is attached separately, and each attachment is disposed separately.

## Step 3: run it

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

```text
Timing kernel_clone. Press Ctrl-C to stop.
14 processes, 3 threads, 0 failed, 96 microseconds each
```

## Finding a function to probe

The functions you can probe are listed, by name, in a file:

```bash
sudo grep -w kernel_clone /sys/kernel/tracing/available_filter_functions
```

Keep in mind that these are internal functions. A name that exists on your kernel may be gone, or take different arguments, on
the next. If the function is missing, `Attach` throws, so the application can say so and carry on. When a tracepoint fits, it is
the steadier choice.

## fentry and fexit

Newer kernels have a faster way to do the same: `[Fentry("kernel_clone")]` and `[Fexit("kernel_clone")]`. They are written the same
way, with the function's arguments as parameters, and an fexit program gets the arguments *and* the return value, so the two
halves often fit in one program. They need the kernel to support them for the function and the architecture, which is why this
chapter uses kprobes: those work almost everywhere.

## Try it

- Keep the slowest call in a global and print it.
- Report each clone as an event through a ring buffer, with the time it took.
- Probe another function from the list, with no parameters at first, and count its calls.

Next: [when something fails](when-it-fails.md).
