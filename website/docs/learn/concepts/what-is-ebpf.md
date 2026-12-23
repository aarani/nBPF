---
title: What eBPF is
sidebar_position: 1
---

# What eBPF is

**eBPF lets you run a small program of your own inside the Linux kernel, safely, without changing the kernel and without restarting anything.**

## Why that matters

The kernel sees everything a machine does: every network packet, every file that is opened, every program that starts. An ordinary
application sees very little of that, and what it sees it gets late, after the kernel has done its work.

Before eBPF, there were two ways to get code into that position. You could change the kernel itself and wait years for the change
to reach your machines. Or you could write a kernel module, where one mistake crashes the whole machine.

eBPF is the third way. You write a small program, the kernel checks that it cannot do harm, and then it runs it at the place you
chose, at the speed of kernel code.

## What a program looks like

An eBPF program is a function. The kernel calls it when something happens, gives it a description of what happened, and reads what
it returns.

With nBPF the function is C#. This one runs every time any process on the machine starts a new program, and counts:

```csharp
[Tracepoint("sched", "sched_process_exec")]
public static int OnExec(TracepointContext ctx)
{
    Atomic.Add(ref execs, 1);
    return 0;
}
```

Three things are worth noticing, because every eBPF program has them:

- **An event.** The attribute says when the function runs. The place a program is attached to is called a *hook*.
- **A context.** The parameter is the kernel's description of the event. For a network program it is the packet.
- **A return value.** Here it means nothing. For a network program it decides what happens to the packet: let it through, or drop it.

## What people build with it

- **Observability.** See which programs start, which files are opened, how long a kernel function takes, with almost no cost.
- **Networking.** Filter, count, rewrite and redirect packets before the rest of the kernel touches them: firewalls, load balancers.
- **Security.** Watch for and refuse actions a process should not take.

## What a program cannot do

The kernel accepts a program only if it can prove the program is safe. So a program:

- must finish: a loop needs a limit the kernel can see;
- cannot read or write memory it was not given;
- cannot call arbitrary kernel functions, only the ones the kernel offers to eBPF programs;
- has a very small stack (512 bytes) and no heap: no `new`, no strings, no exceptions.

These rules are checked by a part of the kernel called the [verifier](verifier.md). They are also why nBPF compiles a *restricted*
C#: the parts of the language that need a heap or a runtime are compile errors in a program.

## The name

eBPF once stood for "extended Berkeley Packet Filter", after the packet filter it grew from. It has long outgrown packets and
filtering, and today the name is just a name. "BPF" and "eBPF" mean the same thing in practice, and the kernel's own interfaces say
`bpf`.

Next: [how the pieces fit together](how-it-fits-together.md).

:::note Further reading
[What is eBPF?](https://ebpf.io/what-is-ebpf/) on ebpf.io, and [eBPF on Linux](https://docs.ebpf.io/linux/) on docs.ebpf.io.
:::
