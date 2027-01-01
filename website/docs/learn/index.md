---
title: Start here
sidebar_label: Start here
sidebar_position: 1
slug: /learn
---

# Start here

nBPF lets you write eBPF programs in C# and load them from a .NET application. These pages teach both things at once: what
eBPF is, and how to use it with nBPF. You need to know C#. You do not need to know eBPF, C, or how the Linux kernel is built.

## If you are new to eBPF

Read [eBPF in small steps](concepts/what-is-ebpf.md) first. It is seven short pages, each about one idea, with no setup and nothing
to install:

1. [What eBPF is](concepts/what-is-ebpf.md): a small program of yours that runs inside the Linux kernel.
2. [How the pieces fit together](concepts/how-it-fits-together.md): the program, the application that loads it, and what nBPF does.
3. [Hooks](concepts/hooks.md): the places in the kernel where a program can run.
4. [The verifier](concepts/verifier.md): the check every program must pass, and why your code has to follow some rules.
5. [Maps](concepts/maps.md): how a program remembers things and talks to your application.
6. [Helpers](concepts/helpers.md): how a program asks the kernel for something.
7. [Kernel data](concepts/kernel-data.md): how a program reads the kernel's own structures on any kernel version.

## If you want to write code now

Go to the [tutorial](tutorial/setup.md). You start with a program of ten lines that counts how many programs your machine starts, and
each chapter adds one thing:

| Chapter | You learn |
|---|---|
| [Before you start](tutorial/setup.md) | What you need, and how to make the two projects |
| [1. Your first program](tutorial/hello.md) | Write a program, load it, attach it, read a number from it |
| [2. Remember things in a map](tutorial/maps.md) | Count by user with a hash map |
| [3. Send events to your application](tutorial/events.md) | Report each event as it happens, through a ring buffer |
| [4. Read the kernel's structures](tutorial/kernel-structures.md) | Follow pointers inside the kernel |
| [5. Look at network packets](tutorial/packets.md) | An XDP program that reads packet headers |
| [6. Drop packets, with a setting](tutorial/firewall.md) | Decide what happens to a packet; configure and test a program |
| [7. Probe a kernel function](tutorial/probes.md) | Run code when any kernel function is called and when it returns |
| [8. When something fails](tutorial/when-it-fails.md) | Read the compiler's errors and the verifier's, and debug a program |

All the code of the tutorial is in the repository, in [`examples/Tutorial`](https://github.com/aarani/nBPF/tree/main/examples/Tutorial), and
it is built and run on every change to nBPF.

## If you already know eBPF

- [Choose your packages](how-to/packages.md)
- [Load an object file you already have](how-to/load-an-object.md), with no libbpf
- [See what the compiler made](how-to/inspect.md)
- [Test on every kernel](how-to/test-on-every-kernel.md), from Linux, macOS or Windows
- The [API reference](/api) and [which kernel has what](/availability)
- The [project documents](/guide/docs), one topic to a page

## Is nBPF ready?

It is early software, and nothing has a stable API yet. The loader is the mature part. Writing programs in C# is experimental: it
covers XDP, tc, tracepoint, kprobe and fentry/fexit programs, and needs Linux 5.15 or newer. The
[overview](/guide/overview) lists what does not work yet.

## Thanks

The explanations of eBPF here owe a lot to [docs.ebpf.io](https://docs.ebpf.io), the eBPF documentation by Isovalent and its
contributors. When you want the full detail of a program type, a map type or a helper, that is the place to look, and these pages link
to it often. See [Credits](credits.md).
