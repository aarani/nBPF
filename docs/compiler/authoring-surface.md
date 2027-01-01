# The authoring surface

What a BPF program written in C# is written against.

- **`Nbpf.Kernel`**: attributes, helper stubs, map types, kernel context types, in the `Nbpf.Kernel` namespace, one file
  per concept. No logic beyond the few members inlined into programs. User programs reference it, and it compiles as
  ordinary C# for host-side use too.
- **`Nbpf.Compiler`**: IL reader, IR, restriction checker, backend, ELF writer, BTF writer. Build-time only, so it may be
  heavy.
- `Nbpf.Core` is untouched; the compiler consumes its instruction model, BTF reader and loader.

## The rules of the surface

- **One `[BpfObject]` static class is one `.o`.** Its maps and global data are shared by its programs; an assembly may
  hold several objects. A class that is not static is refused (NBPF3008), so every program and callback is a static
  method, with its context in R1, and every map and global a static field.
- **A program type is an attribute** on the method, and its context is passed by value
  (`Filter(XdpContext ctx)`, a struct wrapping the R1 pointer). See [program types and
  contexts](program-types-and-contexts.md) and [tracing programs](tracing-programs.md).
- **Maps are attributed fields, with no initializer:** `[MaxEntries(1)] static ArrayMap<uint, ulong> drops;`. There is no
  static-constructor IL to recognize. The typed maps are `ArrayMap`, `HashMap`, `PerCpuArrayMap`, `PerCpuHashMap`,
  `LruHashMap`, `LruPerCpuHashMap`, `LpmTrieMap` (longest-prefix match), `QueueMap`, `StackMap`, `ProgramArray`,
  `RingBuffer` and [the others](map-types.md). `[PinByName]` pins one.
- **Lookups return a ref struct.** `MapValue<V>`: check `IsNull`, then use `ref v.Value`. Reading `Value` without the
  check is a compile error ([the null-check analysis](pipeline-il-reader-and-ir.md)). Ring buffer reservations work the
  same way, and a path that neither submits nor discards one is a compile error
  ([events](ring-buffer-events-and-constants.md)).
- **Packets are read through a bounds-checked cursor** (`ctx.Packet.TryRead`, `RefAt`). Raw `Data`/`DataEnd` pointers are
  available in `unsafe` code as an escape hatch; both lower to the same code, and the compiler proves both inside the
  packet. Headers are generated, not written ([packet access](packet-access.md)).
- **`.rodata` config is a `static readonly` field with an initializer,** set by the host before load. This is the one
  static-constructor shape the compiler recognizes, and only for constants stored in the class's own fields. A map or
  global is found by which field it is, never by the field's name alone.
- **Kernel types are generated, not hand-written, and all of them are there:** `Vmlinux.Sock` and the like, from the
  pinned BTF ([kernel type generation](../design-time/kernel-type-generation.md)). Each field access emits a CO-RE
  relocation, so the offsets in the generated struct are only defaults ([kernel pointers](kernel-pointers.md)).
- **Helpers are `Bpf.*`** (`Bpf.KtimeGetNs()`, `Bpf.GetCurrentPidTgid()`), PascalCase versions of the kernel names,
  generated from the kernel's headers ([helpers](helpers.md)). Their flags, modes and return values are generated enums.
- **Atomics are `Atomic.*`,** not `Interlocked`. `Atomic.Add` returns nothing, so it emits a plain atomic add;
  `Atomic.FetchAdd` returns the old value.

## Samples

The XDP drop counter (`tests/Nbpf.Compiler.Fixtures/XdpDrop.cs`):

```csharp
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class XdpDrop
{
    static readonly ushort BlockedPort = 13132;        // .rodata
    [MaxEntries(1)] static ArrayMap<uint, ulong> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip) return XdpAction.Pass;
        if (!p.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp) return XdpAction.Pass;
        if (!p.TryRead(14 + ip.Ihl * 4, out Udphdr udp)) return XdpAction.Pass;
        if (udp.Dest != BlockedPort) return XdpAction.Pass;

        var n = drops.Lookup(0);
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return XdpAction.Drop;
    }
}
```

An fentry program with generated kernel types, where `KPtr<T>` is how a kernel pointer is spelled:

```csharp
[Fentry("tcp_v4_connect")]
static int OnConnect(KPtr<Vmlinux.Sock> sk)         // kernel BTF pointer
{
    ushort port = sk.SkCommon.SkcDport;             // CO-RE relocation
    return 0;
}
```

## On the host, and against clang

- **What runs on the host.** `XdpContext` and `Packet` are `ref struct`s. The packet cursor, headers and `Atomic.*` run
  (`RefAt` throws out of range), which is how the layouts are unit-tested without a compiler. Map and `Bpf.*` stubs
  throw `NotSupportedException`. Fixtures disable CS0649 and CS8618, since a map field has no initializer by design.
- **Oracles.** Each fixture's C twin lives in `Oracles/<Name>.bpf.c`, with identical names (map `drops`, `.rodata`
  `BlockedPort`, program `Filter`), built with `-mcpu=v3` by `eng/gen-oracles.sh`, checked in, and rebuilt by CI before
  the tests. Fixtures compile with `Optimize` on in every configuration, so the IL the compiler reads is Release IL
  ([risks](../risks.md)).
- **One known difference.** For an unused result, clang v3 emits `atomic_fetch_add` where `Atomic.Add` emits a plain
  atomic add. Both load on 5.15; the comparison tolerates it.
