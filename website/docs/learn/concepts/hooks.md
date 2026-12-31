---
title: "Hooks: where a program runs"
sidebar_label: Hooks
sidebar_position: 3
---

# Hooks: where a program runs

A *hook* is a place in the kernel where an eBPF program can be attached. The kernel has many, and each belongs to a *program
type*. The program type decides three things:

- **when** the program runs;
- **what it is given**: its context;
- **what its return value means**, and which [helpers](helpers.md) it may call.

In nBPF you choose the program type with an attribute on the method, and the method's parameter and return type follow from it.

## The hooks nBPF can write programs for

| You want to | Use | Attribute | The method looks like |
|---|---|---|---|
| See or drop packets as early as possible, as they arrive | XDP | `[Xdp]` | `XdpAction Name(XdpContext ctx)` |
| See or change packets arriving or leaving, with more of the kernel's information about them | tc (traffic control) | `[Tc]` | `TcAction Name(SkBuffContext ctx)` |
| See or drop what a container sends or receives, on a netkit device (Linux 6.7) | netkit | `[Netkit]`, `[Netkit(Peer = true)]` | `NetkitAction Name(SkBuffContext ctx)` |
| Run at a named event the kernel promises to keep | Tracepoint | `[Tracepoint("sched", "sched_process_exec")]` | `int Name(TracepointContext ctx)` |
| Run when any kernel function is called, or returns | Kprobe, kretprobe | `[Kprobe("kernel_clone")]`, `[Kretprobe("kernel_clone")]` | `int Name(...)`, with the function's arguments |
| The same, faster and with typed arguments, on newer kernels | fentry, fexit | `[Fentry("tcp_v4_connect")]`, `[Fexit("tcp_v4_connect")]` | `int Name(...)`, with the function's arguments |

The loader half of nBPF can also attach kinds of programs the compiler does not write yet, such as uprobes and cgroup programs,
from an object file made elsewhere.

## Network hooks

**XDP** runs in the network driver, before the kernel has done any work on the packet. The program sees the raw bytes and returns a
verdict:

- `XdpAction.Pass`: carry on as usual;
- `XdpAction.Drop`: throw the packet away;
- `XdpAction.Tx` and `XdpAction.Redirect`: send it back out.

It only sees packets that *arrive*. It is the place for dropping unwanted traffic cheaply. The tutorial writes one in
[chapter 5](../tutorial/packets.md).

**tc** runs a little later, for packets in both directions, and its context (`SkBuffContext`) knows more: the interface, marks,
priorities.

## Tracing hooks

**Tracepoints** are events the kernel developers placed on purpose and named: "a process started a program", "a TCP connection
changed state". They keep their names and their fields across kernel versions, so prefer one when it exists. On a Linux machine you
can list them:

```bash
sudo ls /sys/kernel/tracing/events/sched
```

**Kprobes** attach to almost any function inside the kernel. They reach everywhere, but a function can be renamed or removed in
the next kernel version, so a kprobe is a looser promise. A **kretprobe** runs when the function returns and sees what it returned.

**fentry and fexit** do the same job as kprobe and kretprobe with less overhead, and the kernel checks the argument types. They
need a newer kernel and are not available for every function on every architecture. A function of a kernel module works too: name it
alone, or with its module, as in `[Fentry("nf_conntrack:nf_conntrack_in")]`.

## How to choose

1. Is it about packets? Use XDP to drop or count early; use tc if you need outgoing packets or more context.
2. Is there a tracepoint for the event? Use it.
3. Otherwise attach to the kernel function: fentry/fexit if your kernels support them, kprobe/kretprobe if not.

Next: [the verifier](verifier.md).

:::note Further reading
docs.ebpf.io describes every [program type](https://docs.ebpf.io/linux/program-type/), including the many that nBPF's compiler
does not cover yet. The [availability page](/availability) shows which kernel has which.
:::
