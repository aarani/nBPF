---
title: "Helpers: asking the kernel"
sidebar_label: Helpers
sidebar_position: 6
---

# Helpers: asking the kernel

On its own, a program can do arithmetic on what it was given, and little else. It cannot call the kernel's functions freely: that
would defeat the [verifier](verifier.md). Instead the kernel offers a fixed list of functions that programs may call, the
**helper functions**. Each one is a small, safe service: "what time is it", "who is running", "look this key up in this map".

In nBPF the helpers are the static methods of the class `Bpf`. The kernel's `bpf_ktime_get_ns` is `Bpf.KtimeGetNs()`, and so on:
the same name in the C# style.

## A few you will use early

| Call | What you get |
|---|---|
| `Bpf.KtimeGetNs()` | Nanoseconds since the machine started. For measuring how long something takes |
| `Bpf.GetCurrentPidTgid()` | The running thread's id (low 32 bits) and its process's id (high 32 bits) |
| `Bpf.GetCurrentUidGid()` | The user id (low 32 bits) and group id (high 32 bits) of the running process |
| `Bpf.GetCurrentComm(ref buffer)` | The name of the running program, up to 16 bytes |
| `Bpf.GetSmpProcessorId()` | Which CPU the program is running on |
| `Bpf.TracePrintk("x is %d\n", x)` | A line in the kernel's trace log. For debugging |

Several helpers pack two numbers into one `ulong`, because a helper returns a single value. You take them apart with a cast and a
shift:

```csharp
var id = Bpf.GetCurrentPidTgid();
var thread = (uint)id;
var process = (uint)(id >> 32);
```

## Helpers you call without seeing them

Map operations are helpers too. `byUser.Lookup(uid)` is the kernel's `bpf_map_lookup_elem`, and `execs.Output(e)` is
`bpf_ringbuf_output`. nBPF gives them to you as methods of the map so that the key and value types are checked by the C# compiler.

## Not every helper, everywhere

Two things limit which helpers a program may call:

- **The program type.** A packet program may not ask "which process is running", because a packet arrives on behalf of no process.
- **The kernel version.** Helpers were added over many years.

nBPF knows both. A call to a helper that your program type or your target kernel does not have is a compile error (`NBPF5001` to
`NBPF5003`) that names the kernel release you would need. The target is Linux 5.15 unless you say otherwise:

```bash
dotnet build -p:NbpfTargetKernel=6.1
```

The [availability page](/availability) lists every helper and the kernel that introduced it.

## Flags and results have names

Many helpers take a `flags` number and return a code. In nBPF each is an enum generated from the kernel's own headers, so you
write `MapUpdateFlags.NoExist` and not `1`.

## Kfuncs

Newer kernels add functionality as **kfuncs**: ordinary kernel functions marked as callable from eBPF. They are used like helpers
but the kernel does not promise to keep them unchanged between versions. nBPF has C# forms for most of them, in `Nbpf.Kernel.Types`.
Some belong to a kernel module rather than the kernel itself: connection tracking's `bpf_skb_ct_lookup` and `bpf_ct_release` come with the
`nf_conntrack` module, which has to be loaded.
You will not need one in the tutorial.

Next: [kernel data](kernel-data.md).

:::note Further reading
Every [helper function](https://docs.ebpf.io/linux/helper-function/) and [kfunc](https://docs.ebpf.io/linux/concepts/kfuncs/) on
docs.ebpf.io. The documentation of each `Bpf.*` method in the [API reference](/api) links to its page there.
:::
