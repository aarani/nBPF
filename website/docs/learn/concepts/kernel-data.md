---
title: "Kernel data: BTF and CO-RE"
sidebar_label: Kernel data
sidebar_position: 7
---

# Kernel data: BTF and CO-RE

Tracing programs often want more than a helper gives. The kernel keeps a record of every process in a structure called
`task_struct`, with hundreds of fields: its ids, its parent, its memory, its open files. A program can read them.

There is a problem, though. The kernel is not one thing. Every version, and every distribution's build of it, lays its structures
out differently. The parent pointer might sit at byte 2816 of `task_struct` on one kernel and at byte 2440 on another. A program
that reads "byte 2816" works on one machine and reads garbage on the next.

Two ideas solve this.

## BTF: the kernel describes itself

**BTF** (BPF Type Format) is a compact description of types: every structure, its fields, their types and where they are. A modern
kernel carries the BTF of all its own structures, in the file `/sys/kernel/btf/vmlinux`. So on any such machine, you can ask the
kernel where `real_parent` is in *its* `task_struct`.

## CO-RE: compile once, run everywhere

A program compiled with **CO-RE** does not say "read byte 2816". It says "read the field `real_parent` of `task_struct`", and
records that in its object file. When the program is loaded, the loader looks the field up in the running kernel's BTF and writes
the right number into the program. One object file then works on every kernel that has the field.

## In nBPF

You do not see any of this. Every structure of the kernel is a generated C# type, and every field is a property. Reading a
property is a CO-RE read:

```csharp
var task = Vmlinux.CurrentTask();      // the running process: a pointer to its task_struct
var parent = task.RealParent;          // follow a pointer
uint parentId = (uint)parent.Tgid;     // read a field
```

`task` is a `KPtr<Vmlinux.TaskStruct>`: a pointer into the kernel that can only be used through these properties. There is no way
to do arithmetic on it or read at an offset of your own, so there is no offset to get wrong. The names are the kernel's names in
C# style: `real_parent` is `RealParent`, `tgid` is `Tgid`.

The most common structures are in the package `Nbpf.Kernel.Types`. The rest are in packages named after the part of the kernel
they belong to (`Nbpf.Kernel.Types.Net`, `.Fs`, `.Mm`, and so on), and `Nbpf.Kernel.All` brings all of them.

Two things to know:

- **Reads cannot crash.** If a pointer is null or bad, the read gives zero.
- **The licence.** Reading kernel memory is only allowed to programs that declare a GPL-compatible licence, which is what
  `[BpfObject(License = "GPL")]` does. That licence is what the kernel sees on your compiled program.

## Packet headers are the same types

Network headers are kernel structures too, so they come from the same generator, as value types in `Nbpf.Kernel.Structs`:
`Ethhdr`, `Iphdr`, `Ipv6hdr`, `Tcphdr`, `Udphdr`. Fields that are big-endian on the wire, such as ports, are converted for you when
you read them.

The kernel also has structures named `file` and `path`. In a file that uses `System.IO` too, alias the ones you need, as in
`using Iphdr = Nbpf.Kernel.Structs.Iphdr;`.

## What you need on the machine

The kernel must have been built with BTF, so that `/sys/kernel/btf/vmlinux` exists. Current versions of the common distributions
all do this.

```bash
ls /sys/kernel/btf/vmlinux
```

That is the last of the concepts. Time to [write some code](../tutorial/setup.md).

:::note Further reading
[BTF](https://docs.ebpf.io/concepts/btf/) and [CO-RE](https://docs.ebpf.io/concepts/core/) on docs.ebpf.io.
:::
