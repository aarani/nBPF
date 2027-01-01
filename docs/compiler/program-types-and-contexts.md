# Program types and contexts

- **Contexts are generated.**

  `eng/gen-helpers.cs` reads each context structure of `linux/bpf.h` at every release (`xdp_md`, `__sk_buff`,
  `bpf_sock`, `bpf_sock_addr`, `bpf_sock_ops`, `sk_msg_md`, `sk_reuseport_md`, `bpf_sk_lookup`, `bpf_sockopt`,
  `bpf_sysctl`, `bpf_cgroup_dev_ctx`, and `bpf_flow_keys` which a context points to) and writes `Contexts.g.cs`: a
  member per field with its offset, size and the release that added it (`[ContextField]`), anonymous unions and
  structures flattened.

  The sockets a context holds and the lookup helpers give (`bpf_sock` and `bpf_tcp_sock`, `Sockets.g.cs`) come from the
  same writer, so each has every field, and a test checks that every member the pinned kernel's BTF has is there.

  A field is one load at its offset; an array is a method that takes a constant index (`ctx.Cb(2)`, `ctx.SetCb(2,
  value)`, `ctx.Sk.SrcIp6(3)`, `ctx.UserPort`, `ctx.FlowKeys`), since the verifier reads a context at fixed offsets only.
- **Pointers to bytes.**

  A pair of pointers is a packet cursor and raw pointers, named from the kernel's fields (`[ContextPacket]`, with the
  width of the load: 4 bytes where `xdp_md` and `__sk_buff` hold 32-bit fields the kernel rewrites, 8 where the
  structure holds pointers): `data` and `data_end` (`ctx.Packet`, `Data`, `DataEnd`), `optval` and `optval_end`
  (`ctx.OptionValue`, `Optval`, `OptvalEnd`), `skb_data` and `skb_data_end` (`ctx.Headers`, `SkbData`, `SkbDataEnd`),
  and the metadata before the packet, `data_meta` up to `data` (`ctx.Metadata`, `DataMeta`; XDP and tc).

  `Bpf.XdpAdjustMeta` makes room for metadata, and the tc program behind the XDP one reads what was written there. The
  verifier types a pointer into it on its own and bounds it by `data`: a read needs `meta + n <= ctx.Data`.
- **Sockets.** A socket in a context is a `BpfSocket` that may be null and is checked like a map value's address; the flow dissector's keys are a pointer that is not
  null. The verifier knows the socket of `__sk_buff.sk` and `sk_reuseport_md.migrating_sk` as only the part every socket has, and refuses its type, protocol, mark and
  priority; `Bpf.SkFullsock` gives the whole socket.
- **Writes.** A field has a setter when some program type may write it. The headers do not say which in a form to generate from, so the generator lists them from the
  kernel's `*_is_valid_access` functions, and fails when a listed field does not exist or the headers' "no write" comments disagree. Which program and attach types
  may read or write each is still the verifier's to say, as for C (a tc program, for one, may not read the addresses and ports of `__sk_buff`, and reads them from
  `ctx.Sk`). A store to a context is always from a register.
- **BTF.** The object describes each program's context structure in full, from the same headers (`ContextLayouts.g.cs`). The kernel takes a context type only as a
  structure: with a forward declaration it would hold the program's prototype unreliable, and nothing could replace the program (`freplace`). A netfilter
  program's `bpf_nf_ctx` is no part of the UAPI header and is described from the pinned kernel BTF; an infrared decoder's context is a plain `unsigned int`.
- **A program type is an attribute** (`ProgramTypes` in `Nbpf.Kernel`), which names the libbpf section the loader reads, and a row in `Frontend/ProgramTypes.cs`: its
  context, what it may return besides an int (`SkAction`, `BpfRetCode`, `NfVerdict`, all generated from the headers) and the values the verifier takes. Where the
  verifier checks the return value (cgroup programs, sockops, sk_lookup, netfilter, fentry and fexit), a return the compiler cannot see is in the range is NBPF2007.
- **Netfilter** programs take the hook's two pointers as parameters (`KPtr<Vmlinux.NfHookState>`, `KPtr<Vmlinux.SkBuff>`), read from the two slots of `bpf_nf_ctx` as
  kernel pointers, so their fields are read directly.

## The attributes

- `[Xdp]`, `[Tc]` and `[Netkit]` are packet programs. A `[Tc]` program's context is a `struct __sk_buff *`
  (`SkBuffContext`, `TcAction`) whose `data` and `data_end` are at offsets 76 and 80, so `ctx.Packet` is the cursor an XDP
  program has. `[Netkit]` (`Peer = true` for `netkit/peer`, 6.7) is the same program type and context and returns a
  `NetkitAction`, generated from `enum netkit_action`: its own enum, since a netkit device drops what it does not know,
  which most `TC_ACT_*` values are.
- `[CgroupSkb]`, `[CgroupSock]`, `[CgroupSockAddr]`, `[CgroupDevice]`, `[CgroupSysctl]`, `[CgroupSockopt]`, `[SockOps]`,
  `[SkMsg]`, `[SkSkb]`, `[SkReuseport]`, `[SkLookup]`, `[FlowDissector]`, `[SocketFilter]`, `[Lwt]`, `[LircMode2]` and
  `[Netfilter]`, each with the hook it needs (`[CgroupSockAddr(CgroupSockAddrHook.Connect4)]`). The skeleton has a typed
  wrapper for each kind. Tested in real kernels (`KernelProgramTypeTests`).
- The tracing, probe and hook attributes are in [tracing programs](tracing-programs.md).

Reading a context field newer than the target kernel is refused by the verifier, not yet by the compiler.
