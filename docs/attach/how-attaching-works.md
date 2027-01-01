# How attaching works

One file per kind of hook has the calls and the details; this one has the overview.

| Target | Mechanism | Fallback | Details |
|---|---|---|---|
| kprobe / uprobe / tracepoint | `BPF_LINK_CREATE` | `perf_event_open` + `PERF_EVENT_IOC_SET_BPF` | [probes](tracepoints-kprobes-uprobes.md) |
| kprobe_multi | `BPF_LINK_CREATE` (5.18+) | individual kprobes | [multi](kprobe-multi-and-uprobe-multi.md) |
| uprobe_multi | `BPF_LINK_CREATE` (6.6+) | individual uprobes | [multi](kprobe-multi-and-uprobe-multi.md) |
| USDT | uprobe_multi link, or uprobes, with the argument specs in a map | — | [USDT](usdt.md) |
| fentry / fexit | `BPF_RAW_TRACEPOINT_OPEN` after loading with `attach_btf_id` | — | [fentry](fentry-and-fexit.md) |
| fmod_ret / tp_btf / LSM | as fentry | — | [others](lsm-iterators-struct-ops-freplace.md) |
| raw tracepoint | `BPF_RAW_TRACEPOINT_OPEN` with the tracepoint's name | — | [others](lsm-iterators-struct-ops-freplace.md) |
| lsm_cgroup | `BPF_LINK_CREATE` on the cgroup | — | [others](lsm-iterators-struct-ops-freplace.md) |
| iter | `BPF_LINK_CREATE`, then `BPF_ITER_CREATE` for each read | — | [others](lsm-iterators-struct-ops-freplace.md) |
| perf_event | as kprobe, on events the caller describes | `PERF_EVENT_IOC_SET_BPF` | [others](lsm-iterators-struct-ops-freplace.md) |
| struct_ops | struct_ops map with `BPF_F_LINK` + `BPF_LINK_CREATE` (6.4+) | the map's update alone | [others](lsm-iterators-struct-ops-freplace.md) |
| XDP | `BPF_LINK_CREATE` | netlink `IFLA_XDP` | [XDP](xdp.md) |
| tc | TCX link (6.6+) | netlink `clsact` qdisc + filter | [tc](tc-and-netkit.md) |
| netkit | netkit link (6.7+) | — | [netkit](tc-and-netkit.md) |
| cgroup | `BPF_LINK_CREATE` with cgroup dirfd | `BPF_PROG_ATTACH` | [cgroup](cgroup.md) |
| sockets, sockmaps, netfilter, LWT, lirc | per target | per target | [sockets](sockets-netfilter-and-lwt.md) |

## Prefer bpf_link

Links are refcounted and auto-detach on process death, which eliminates an entire class of "my program is stuck attached
after a crash" support tickets. Where a program is meant to stay, the link is [pinned](pinning-and-privileges.md).

## Netlink

The netlink paths (the XDP and tc fallbacks, and LWT routes) are the unpleasant part. The plan was to wrap an `AF_NETLINK` socket's fd
in `new Socket(SafeSocketHandle)` so .NET handles async I/O. `RtNetlink` uses plain `send`/`recv` P/Invokes (and
`socket()`) instead: each request is synchronous, a message and its ack (plus, for tc, the kernel's echo of the created
filter), so there is no async I/O to gain.

- The message encoders and the reply parsers are pure functions, tested byte for byte with no socket. Messages are built
  with a small `NetlinkMessageBuilder`: a family header, attributes, and nested attributes, all 4-byte aligned.
- The socket asks for `NETLINK_EXT_ACK`, so errors carry the kernel's own reason ("XDP program already attached") and
  not just an errno.

The tc/clsact messages were planned as the fiddliest part. Built this way they were not: the byte-exact tests caught the
layout before any kernel saw it.
