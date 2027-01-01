# Packet headers, raw pointers and packet bounds

The generated headers, `ctx.Data`/`ctx.DataEnd` and a bounds analysis for packet memory (issue #41).

- **A value type for every structure of the pinned BTF**, in `Nbpf.Kernel.Structs`, written by `eng/gen-vmlinux.cs` next
  to the accessors (except those a helper takes on the stack, which `eng/gen-helpers.cs` writes from the UAPI header:
  [kernel type generation](../design-time/kernel-type-generation.md)): the kernel's size and offsets as an explicit layout, unions as overlapping fields,
  anonymous members flattened, a member of an unnamed struct type as a nested type, an array as an `Array{n}<T>` (an
  `[InlineArray]`), a pointer as a `KPtr<T>`, a bit-field as a property over the bytes that hold it, and a `__be16`,
  `__be32` or `__be64` (which BTF keeps as typedefs) read and written in host order (in an array, its elements are
  `Be16`, `Be32` or `Be64` with a `Value`).

  A structure is in the package its accessors are in, except one that another package's structure embeds, which is in
  the core, so no package needs another. A top-level one carries `[KernelLayout(size)]`, by which the skeleton generator
  gives a map value of that name and size this very type on the host, when the object's members are at its offsets.

  A few names are the generator's to refuse: `eng/vmlinux/names.txt` spells them (`value tc_action TcActionObject`,
  since `Nbpf.Kernel.TcAction` is what a program returns). The `EtherType` and `IpProto` numbers are generated from the
  kernel's `if_ether.h`, `in.h` and `in6.h` by `eng/gen-helpers.cs`, as constants, so that a header field compares with
  one with no cast (`eth.HProto == EtherType.Ip`).
- **What it cost**, measured on the pinned BTF: the group packages grew from 15.8 to 17.8 MB of assemblies (12 packages; the core is 1.3 MB), and building them one
  after another from 54 s to 75 s. The alternative considered was to view a packet position as a `KPtr<Vmlinux.X>`; it needs no new types but is read-only,
  kernel-only and leaves byte order to the program.
- **What the compiler gained:** explicit layouts, inline arrays (C# writes a helper into the program's assembly to index one; a variable index makes a span and is
  refused), `KPtr` fields, `Unsafe.SizeOf<T>()` (the one framework call a program may make) and a 64-bit byte swap.
- **Raw pointers.** `ctx.Data` and `ctx.DataEnd` are one 32-bit load of the context each (`xdp_md` at 0 and 4, `__sk_buff` at 76 and 80), typed in the IR as
  a packet pointer and the packet's end, and pointer arithmetic, comparison and loads and stores are the ordinary ones. A packet pointer keeps its kind through a
  call when every caller passes one. `ctx.DataMeta` is the same kind of pointer, into the metadata before the packet (`xdp_md` at 8, `__sk_buff` at 140).
- **The bounds analysis** (`Analysis/PacketBounds`) keeps, at each point, what the verifier would know.

  The verifier gives a checked range to the registers that hold a packet pointer when the comparison runs, so a
  `ctx.Data` or `ctx.Packet` loaded afterwards is unchecked: the analysis keeps, for each load of the context and each
  cursor passed in, how many bytes from the start of the packet have been checked of it (every pointer made from it with
  constant offsets may use them), how many after each other checked pointer (a pointer moved by a value has its own
  identity, and so does a `Has` at a variable offset), and which pointers were taken before a helper that moves the
  packet (the kernel's `bpf_helper_changes_pkt_data`, generated into the helper table from the header comments that say
  so plus the four the generator lists whose comments do not, and the kfunc `bpf_xdp_pull_data`; a tail call is one of
  them, since the program it jumps to may move the packet).

  A successful `Has` or `TryRead`, or a comparison of a pointer with `DataEnd`, adds to it, along the edge where it is
  true; a `bool` made of several (`a && b`) adds what all the ways to it checked; callers give callees the least they
  checked of each pointer and cursor they pass, and nothing of what a callee loads itself.

  Reported: `NBPF1003` (a `RefAt` that no `Has` covers), `NBPF1004` (a raw read or write not proved inside the packet),
  `NBPF1005` (arithmetic on `DataEnd`, or by a value with no bound) and `NBPF1006` (a pointer or cursor used after a
  helper that moved the packet). `--no-packet-check` (`NbpfCheckPacketBounds`) turns them off.

  The metadata before the packet is kept apart: it ends at `Data`, which a raw pointer into it is compared with, and
  what is checked of the one region says nothing of the other.
- **A load after a check reuses the checked register.** Where the same field was loaded on every path to a later `ctx.Data`, `ctx.DataMeta` or `ctx.Packet`, and a
  check has run since, the later one is given the earlier load's register instead of reading the context again, as clang does with `ctx->data`, so
  `if (ctx.Data + 14 > ctx.DataEnd) return ...; var data = ctx.Data;` loads. Where there is no one earlier load (each branch checked a pointer of its own, or a
  called function reads the context itself), the access is `NBPF1003` or `NBPF1004`.
- **A `RefAt` at a variable offset** must be given the same value its `Has` was (`var at = ...; p.Has<T>(at); p.RefAt<T>(at)`): the backend computes the
  pointer the `Has` compared and uses it again, because the verifier knows the range of that pointer only. A `TryRead` or `Has` at a variable offset is guarded to
  `0xFFFF - size`, not `0xFFFF`: past the verifier's `MAX_PACKET_OFF` a comparison teaches it nothing.
- **Tested** on the host: every generated structure, in the core and in each built package, has the kernel's size at run
  time (`Unsafe.SizeOf`) and the same size and field offsets in the compiler's reading of it (`GeneratedStructTests`),
  and the headers' fields are read and written against real packet bytes.

  In the interpreter and on real kernels, XDP and TC programs parse Ethernet, VLAN, IPv4, IPv6, TCP, UDP, ICMP and
  ICMPv6 with the cursor and with raw pointers and agree with clang's build of the same parse on every frame and
  truncation; writes into the packet change what they say; and each program the analysis refuses is refused by the
  verifier when compiled with the check off, while each it accepts loads.
- **Not covered.** The analysis follows pointers it can trace: one read back from memory, or returned by a function, it says nothing about (the verifier still
  checks). A check of the packet's length by subtracting (`data_end - data >= 14`) teaches neither the verifier nor the analysis anything. A structure's array is
  indexed by constants only. The BTF's floats and a few unnamed or zero-length members have no field.

**Packet headers and raw packet pointers** ([Packet headers, raw pointers and packet bounds](packet-access.md)).

Every structure of the pinned BTF also has a value type in `Nbpf.Kernel.Structs` (`Ethhdr`, `VlanHdr`, `Iphdr`,
`Ipv6hdr`, `Tcphdr`, `Udphdr`, `Icmphdr`, `Icmp6hdr`, `Arphdr`, and about 13,000 more), with the kernel's size and
offsets: bit-fields, unions, embedded structures, arrays (`eth.HDest[0]`, indexed by a constant) and `__be16`, `__be32`
and `__be64` fields read and written in host order.

They ship in the core and in the group packages (a structure one package embeds from another is in the core; `Udphdr`
and `Tcphdr` are in `.Net`), and replace the hand-written `EthHdr`, `Ipv4Hdr`, `UdpHdr` and `MacAddress`. The namespace
holds a `File` and a `Path` among the rest, so a file that also uses `System.IO` aliases the types it needs.

A map whose value is one of these structures is typed with it in the host's skeleton class too. `EtherType` and
`IpProto` are constants generated from the kernel's headers. A program reads them with the cursor (`TryRead`, `Has` then
`RefAt`, in place and writable) or through `ctx.Data` and `ctx.DataEnd` in `unsafe` code (XDP and TC).

The metadata before a packet, which an XDP program makes room for with `Bpf.XdpAdjustMeta` and the tc program behind it
reads, has a cursor and a pointer of its own (`ctx.Metadata`, `ctx.DataMeta`), bounded by `ctx.Data`.

What the verifier would refuse of a packet access is a compile error at the C# line: a `RefAt` no `Has` covers
(`NBPF1003`), a raw read or write not proved inside the packet (`NBPF1004`), arithmetic on `DataEnd` or by an unbounded
value (`NBPF1005`) and a pointer used after a helper that moved the packet (`NBPF1006`); `--no-packet-check`
(`-p:NbpfCheckPacketBounds=false`) turns the check off.

A `RefAt` at an offset that is not a constant takes the same variable its `Has` did. Fixtures `PacketParse` (XDP and TC,
cursor and pointers, against clang's build of the same parse) and `PacketRewrite` pass on 6.8.12 and 6.18.64
(`KernelPacketTests`), where each program the analysis refuses is also refused by the verifier when compiled with the
check off.
