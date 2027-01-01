# The authoring surface

- **`Nbpf.Kernel`**: attributes, helper stubs, map types, kernel context types.
  No logic. Referenced by user programs. Compiles as ordinary C# for host-side
  use too.
- **`Nbpf.Compiler`**: IL reader, IR, restriction checker, backend, ELF writer,
  BTF writer. Build-time only, so it may be heavy.
- `Nbpf.Core` is untouched; the compiler consumes its instruction model, BTF
  reader and loader.

## Authoring surface (decided)

- **One `[BpfObject]` static class is one `.o`.** Its maps and global data are
  shared by its programs; an assembly may hold several objects. A class that is not
  static is refused (NBPF3008), so every program and callback is a static method, with
  its context in R1, and every map and global a static field.
- **Maps are attributed fields, with no initializer:**
  `[MaxEntries(1)] static ArrayMap<uint, ulong> drops;`. No static-constructor IL
  to recognize.
- **Lookups return a ref struct.** Check `IsNull`, then use `ref v.Value`.
  Reading `Value` without the check is a compile error ([Pipeline, IL reader and IR](pipeline-il-reader-and-ir.md)'s null-check
  refinement). Ringbuf reservations work the same way, and a path that neither
  submits nor discards one is a compile error.
- **Packets are read through a bounds-checked cursor** (`ctx.Packet.TryRead`,
  `RefAt`). Raw `Data`/`DataEnd` pointers are available in `unsafe` code as an
  escape hatch; both lower to the same code, and the compiler proves both inside the packet
  (see "Packet headers, raw pointers and packet bounds").
- **Headers are generated, not written:** every structure of the pinned BTF has a value type in
  `Nbpf.Kernel.Structs` (`Ethhdr`, `Iphdr`, `Tcphdr`, ...) with the kernel's layout.
- **The context is passed by value:** `Filter(XdpContext ctx)`, a struct
  wrapping the R1 pointer.
- **`.rodata` config is a `static readonly` field with an initializer,** set by
  the host before load (M11). This is the one static-constructor shape the
  compiler recognizes, and only for constants stored in the class's own fields. A map or global is found by which field
  it is, never by the field's name alone.
- **Kernel types are generated, not hand-written, and all of them are there:** `Vmlinux.Sock` and the like,
  from the pinned BTF by P3 (decisions 8, 10 and 11). Each field access emits a CO-RE
  relocation (M10), so the offsets in the generated struct are only defaults.
- **Helpers are `Bpf.*`** (`Bpf.KtimeGetNs()`, `Bpf.GetCurrentPidTgid()`),
  PascalCase versions of the kernel names, generated (M7) from the kernel's own headers, with the release
  that added each one. Every helper is accounted for by the generator: a `Bpf.*` stub, a `Vmlinux.*` one in
  `Nbpf.Kernel.Types`, or a member of a map
  ("Helpers that take more than integers" below).
- **Atomics are `Atomic.*`,** not `Interlocked`. `Atomic.Add` returns nothing, so
  it emits a plain atomic add; `Atomic.FetchAdd` returns the old value.

The XDP drop counter, the M0/M6 fixture, in this surface:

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

And fentry with generated kernel types:

```csharp
[Fentry("tcp_v4_connect")]
static int OnConnect(KPtr<Vmlinux.Sock> sk)         // kernel BTF pointer
{
    ushort port = sk.SkCommon.SkcDport;             // CO-RE relocation
    return 0;
}
```

M0 fixed the names in the first sample (it is now `tests/Nbpf.Compiler.Fixtures/XdpDrop.cs`,
unchanged from above). The second sample shows how a kernel pointer is spelled, which decision 9 settled.

- **`Nbpf.Kernel`**, the authoring surface programs are written against: `[BpfObject]`, `[Xdp]` (with `Frags = true` for
  `xdp.frags`), `[Tracepoint]`, `[Kprobe]` and the other probe attributes (below), `[Fentry]`, `[Fexit]` and
  `[MaxEntries]`; typed `ArrayMap<K,V>`, `HashMap<K,V>` (and `PerCpuArrayMap`, `PerCpuHashMap`, `LruHashMap`,
  `LruPerCpuHashMap`: the host reads a per-CPU map with `AsPerCpu`; `LpmTrieMap`, for longest-prefix match; and
  `QueueMap` and `StackMap`), `[PinByName]` to pin one, whose lookups return a `MapValue<V>` that must be checked with
  `IsNull`; `Bpf.*` helper stubs (see "Helpers" below); the flags, modes and levels they take are generated enums
  (`RedirectFlags`, `AdjRoomMode`, ...), as are the flags of a map `Update` (`MapUpdateFlags`) and of a ring buffer's
  `Output`, `Submit` and `Discard` (`RingbufFlags`), what an XDP program returns (`XdpAction`), what a traffic control
  program returns (`TcAction`), what a netkit program returns (`NetkitAction`) and what a map is created with
  (`MapCreateFlags`, set by `[MapFlags]`); `Atomic.*`; `XdpContext`, `XdpAction`, `SkBuffContext` (every field of
  `__sk_buff`, arrays, `sk`, the flow keys and the metadata before the packet included, generated from the UAPI header
  like the other contexts) and `TcAction` (a `[Tc]` program, or `NetkitAction` for a `[Netkit]` one), `KprobeContext` (a
  `[Kprobe]` or `[Kretprobe]` program: `ctx.Arg0` to `Arg5`, `ctx.ReturnValue`, portable between x86_64 and arm64 by a
  CO-RE "field exists" relocation), `FentryContext`, `FexitContext`, and a bounds-checked `Packet` cursor, `ctx.Data`
  and `ctx.DataEnd` for `unsafe` code, the `EtherType` and `IpProto` numbers, and headers that are generated (below).

  The maps and helpers are stubs that throw on the host. The packet cursor, headers and atomics run on the host, which
  is how their layouts are tested.

## Settled with the first fixture (M0)

- **Where things are.** Types are in the `Nbpf.Kernel` namespace, one file per concept in `src/Nbpf.Kernel`. Attributes:
  `BpfObject`, `MaxEntries`, `Xdp`, `Tracepoint`, `Kprobe`, `Fentry`, `Fexit`; cgroup and TC attributes wait for the
  fixture that needs them.

  Maps: `ArrayMap<K,V>` and `HashMap<K,V>`, sealed classes whose lookups return `MapValue<V>` (`IsNull`, `ref Value`);
  `ProgramArray` (M8), a program array whose `TailCall(ctx, index)` jumps to the program in a slot; `RingBuffer` (M11),
  whose `Output`, `Reserve`, `Submit` and `Discard` send events to the host; and the map types of "Map types beyond
  tables", below. Fixtures disable CS0649 and CS8618, since a map field has no initializer by design.
- **Packet.** `XdpContext` and `Packet` are `ref struct`s. `Packet` has `TryRead<T>(out)`,
  `TryRead<T>(offset, out)`, `Has<T>(offset)` and `RefAt<T>(offset)`; on the host
  `RefAt` throws out of range. `ctx.Data` and `ctx.DataEnd` are `byte*`, for `unsafe` code.
- **Headers** were three hand-written `readonly struct`s (`EthHdr`, `Ipv4Hdr`, `UdpHdr`) until they were replaced by generated
  ones (see "Packet headers, raw pointers and packet bounds"). The shape carried over: private wire-order fields and
  properties that return host-order values, which the compiler inlines from their IL (M2), with `NetworkOrder.ToHost`/`ToNetwork`
  as intrinsics, one byte swap each, so `BitConverter.IsLittleEndian` never reaches it.
- **What runs on the host.** The packet cursor, headers and `Atomic.*` run; map and
  `Bpf.*` stubs throw `NotSupportedException`. That keeps the layouts unit-testable
  without a compiler.
- **Oracles.** Each fixture's C twin lives in `Oracles/<Name>.bpf.c`, with identical
  names (map `drops`, .rodata `BlockedPort`, program `Filter`), built with
  `-mcpu=v3` by `eng/gen-oracles.sh`, checked in, and rebuilt by CI before the tests.
  Fixtures compile with `Optimize` on in every configuration, so the IL the compiler
  reads is Release IL ([Risks](../risks.md)).
- **One known difference.** For an unused result, clang v3 emits `atomic_fetch_add`
  where `Atomic.Add` emits a plain atomic add. Both load on 5.15; the M5/M6
  comparison must tolerate it.
