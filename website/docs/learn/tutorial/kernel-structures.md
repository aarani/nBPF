---
title: "4. Read the kernel's structures"
sidebar_label: "4. Read kernel structures"
sidebar_position: 4
---

# 4. Read the kernel's structures

[Open this chapter in VS Code, in your browser](/playground?sample=Family)

Helpers answer a few fixed questions. For everything else, a tracing program can read the kernel's own data. In this chapter the
program reports, for every new program, which process started it and which process started *that* one. No helper knows this, but
the kernel's record of each process does.

Read [Kernel data](../concepts/kernel-data.md) first if the words BTF and CO-RE are new.

## Step 1: write the program

Create `Kernel/Family.cs`. It reuses `Name16` from the last chapter.

<!-- sample: examples/Tutorial/Kernel/Family.cs -->
```csharp title="Kernel/Family.cs"
using Nbpf.Kernel;

public struct FamilyEvent
{
    public uint Pid;
    public uint Parent;
    public uint Grandparent;
    public Name16 Command;
}

[BpfObject(License = "GPL")]
public static partial class Family
{
    [MaxEntries(1 << 16)] static RingBuffer<FamilyEvent> execs;

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        // The kernel's own record of the running process: a task_struct.
        var task = Vmlinux.CurrentTask();

        // Each task points at the task that started it.
        var parent = task.RealParent;
        var grandparent = parent.RealParent;

        FamilyEvent e = default;
        e.Pid = (uint)task.Tgid;
        e.Parent = (uint)parent.Tgid;
        e.Grandparent = (uint)grandparent.Tgid;
        Bpf.GetCurrentComm(ref e.Command);

        execs.Output(e);
        return 0;
    }
}
```

What is new:

- **`Vmlinux.CurrentTask()`** gives a pointer to the `task_struct` of the running process: the kernel's whole record of it.
  `Vmlinux` is where nBPF puts everything generated from the kernel's types.
- **`task.RealParent`** reads the field `real_parent`, which is itself a pointer to a `task_struct`. So you can read the same
  field again from the result and walk up the family.
- **`task.Tgid`** reads the field `tgid`, the process id as the kernel names it. (What the kernel calls `pid` is the id of one
  thread.)

Every one of these property reads is relocated when the program is loaded: the loader asks the running kernel where the field
is and fixes the program up. You wrote no offsets, and the same `Family.bpf.o` works on kernels that lay `task_struct` out
differently.

Your editor's completion is the best way to explore: type `task.` and look at what a process has.

## Step 2: write the application

Replace `Host/Program.cs`:

<!-- sample: examples/Tutorial/Host.Family/Program.cs -->
```csharp title="Host/Program.cs"
using System.Text;
using Host;

using var family = FamilySkeleton.Load();
using var attachment = family.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Watching new programs and who started them. Press Ctrl-C to stop.");

family.Execs.Consume(
    (scoped ref readonly FamilyEvent e) =>
        Console.WriteLine($"{Text(e.Command)} ({e.Pid}) <- {NameOf(e.Parent)} ({e.Parent}) <- {NameOf(e.Grandparent)} ({e.Grandparent})"),
    stop.Token);

static string Text(in Name16 name) => Encoding.UTF8.GetString(name).TrimEnd('\0');

// The name of a process that is still running, from /proc.
static string NameOf(uint pid)
{
    try { return File.ReadAllText($"/proc/{pid}/comm").Trim(); }
    catch (IOException) { return "?"; }
}
```

The program sends ids. The application turns the parents' ids into names by reading `/proc`, which is easy from user space and
impossible from the kernel side. This split is typical: the program collects the facts that are only visible in the kernel, as
cheaply as it can, and the application does the rest.

## Step 3: run it

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

Run `ls` in another terminal:

```text
Watching new programs and who started them. Press Ctrl-C to stop.
ls (42310) <- bash (3921) <- sshd (3920)
```

## Try it

- Report how many threads the process has: `task.Signal.NrThreads`.
- Follow one more `RealParent`. On most machines every chain ends at process 1.

Next: [look at network packets](packets.md).
