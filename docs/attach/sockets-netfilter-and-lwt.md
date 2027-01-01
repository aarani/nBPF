# Sockets, sockmaps, netfilter, LWT and lirc

Programs on sockets, tunnels and netfilter. Each section loads, each program type has a feature probe, and each attaches the way its kind does, as
a `BpfAttachment` (a bpf_link can be [pinned](pinning-and-privileges.md) and [replaced](replacing-programs.md)):

| Program type | Sections | Attach | Notes |
|---|---|---|---|
| sk_msg (4.17), sk_skb (4.14) | `sk_msg`, `sk_skb/stream_parser`, `sk_skb/stream_verdict`, `sk_skb/verdict` (5.13), `sk_skb` | `AttachSockMap(map)`; for a bare `sk_skb`, `AttachSockMap(map, SockMapAttachType)` | a bpf_link from 6.10, else `BPF_PROG_ATTACH` |
| socket filter | `socket` | `AttachSocket(socket)`, or `AttachReuseport(socket)` to choose within a `SO_REUSEPORT` group | `SO_ATTACH_BPF`; `SO_ATTACH_REUSEPORT_EBPF`, the return value being the socket's index |
| sk_reuseport (4.19) | `sk_reuseport`, `sk_reuseport/migrate` (5.14) | `AttachSocket(socket)` | `SO_ATTACH_REUSEPORT_EBPF`; the socket has `SO_REUSEPORT`; detaching needs 5.3 |
| sk_lookup (5.9) | `sk_lookup` | `AttachSkLookup()` | a bpf_link on a network namespace |
| flow_dissector (4.20) | `flow_dissector` | `AttachFlowDissector()` | a bpf_link from 5.8, else `BPF_PROG_ATTACH` (this namespace only) |
| netfilter (6.4) | `netfilter` | `AttachNetfilter(family, hook, priority)` | a bpf_link; IP defragmentation from 6.6 |
| LWT (4.10), SRv6 `End.BPF` (4.18) | `lwt_in`, `lwt_out`, `lwt_xmit`, `lwt_seg6local` | `AttachLwtRoute(destination, interface)`; `alongside:` the programs of the other hooks | adds a route that runs up to one program of each of `lwt_in`, `lwt_out`, `lwt_xmit` (or one `lwt_seg6local`) and removes it on dispose; it never replaces a route |
| lirc_mode2 (4.18) | `lirc_mode2` | `AttachLirc("/dev/lirc0")` | `BPF_PROG_ATTACH` |

**What replaces what.** A bpf_link and a route are exclusive; the older mechanisms are not:

- `BPF_PROG_ATTACH` on a sockmap replaces the program the map has in that part, without saying so (a part a link holds refuses it, and a link
  created over a program attached this way replaces it). On a flow dissector it replaces too, from 5.8; before, a second one is refused. Disposing
  detaches only the attachment's own program, except before 5.8 on sockmaps and flow dissectors, where the kernel removes whatever is there.
- A socket has one filter and a reuseport group one program: attaching replaces, and disposing removes whatever is there by then. The kernel has no way
  to detach one program only, or to ask which is attached.
- A lightweight tunnel attachment names its programs uniquely in the route, and disposing removes the route only while it still has them: one replaced
  with `ip route replace` stays. IPv4 is compared by the kernel as it removes; IPv6, whose removal ignores what a route runs, is read back first.

## How it works

- **One method per kind of target** (`AttachSockMap`, `AttachSocket`, `AttachSkLookup`, `AttachFlowDissector`, `AttachNetfilter`, `AttachLwtRoute`,
  `AttachLirc`), each giving a `BpfAttachment`. Where the kernel has a bpf_link for the target it is used, with `BPF_PROG_ATTACH` as the fallback
  where there is one (sockmap, flow dissector); socket programs are socket options.
- **The older mechanisms are not exclusive**, and nBPF does not pretend they are. `BPF_PROG_ATTACH` on a sockmap replaces the program there, as
  `SO_ATTACH_BPF` and `SO_ATTACH_REUSEPORT_EBPF` do on a socket; detaching names the program where the kernel honours it (a flow dissector and a
  sockmap from 5.8, lirc), and removes whatever is there where it cannot (the same two before 5.8, and sockets on every kernel). The XML docs of
  `TargetAttachment` and `SocketAttachment` say so.
- **A lightweight tunnel program is part of a route**, so attaching it adds one (netlink `RTM_NEWROUTE` with `NLM_F_EXCL`, so no route of anyone
  else's is replaced) and disposing removes it. One route takes up to one program for each of `lwt_in`, `lwt_out` and `lwt_xmit`, given in one call.
  Each attachment names its programs uniquely, and only a route that still carries the names is removed: the kernel compares them when it removes an
  IPv4 route (`bpf_encap_cmp`), and ignores them for IPv6, whose route is therefore read back first.
- **The numbers are generated** from the pinned UAPI headers (`eng/gen-net-constants.cs`), not copied.
