# How attaching works

| Target | Mechanism | Fallback |
|---|---|---|
| kprobe / uprobe / tracepoint | `BPF_LINK_CREATE` | `perf_event_open` + `PERF_EVENT_IOC_SET_BPF` |
| kprobe_multi | `BPF_LINK_CREATE` (5.18+) | individual kprobes |
| uprobe_multi | `BPF_LINK_CREATE` (6.6+) | individual uprobes |
| USDT | uprobe_multi link, or uprobes, with the argument specs in a map | — |
| fentry / fexit / fmod_ret / tp_btf / LSM | `BPF_RAW_TRACEPOINT_OPEN` after loading with `attach_btf_id` | — |
| raw tracepoint | `BPF_RAW_TRACEPOINT_OPEN` with the tracepoint's name | — |
| lsm_cgroup | `BPF_LINK_CREATE` on the cgroup | — |
| iter | `BPF_LINK_CREATE`, then `BPF_ITER_CREATE` for each read | — |
| perf_event | as kprobe, on events the caller describes | `PERF_EVENT_IOC_SET_BPF` |
| struct_ops | struct_ops map with `BPF_F_LINK` + `BPF_LINK_CREATE` (6.4+) | the map's update alone |
| XDP | `BPF_LINK_CREATE` | netlink `IFLA_XDP` |
| tc | TCX link (6.6+) | netlink `clsact` qdisc + filter |
| netkit | netkit link (6.7+) | — |
| cgroup | `BPF_LINK_CREATE` with cgroup dirfd | `BPF_PROG_ATTACH` |

The netlink fallbacks are the unpleasant part. Get an `AF_NETLINK` socket by
P/Invoking `socket()`. The plan was to wrap the fd in `new Socket(SafeSocketHandle)` so
.NET handles async I/O. `RtNetlink` uses plain `send`/`recv` P/Invokes instead: each
request is synchronous, a message and its ack (plus, for tc, the kernel's echo of the
created filter), so there is no async I/O to gain.

Two choices kept for both XDP and tc:

- The message encoders and the reply parsers are pure functions, tested byte for byte
  with no socket. Messages are built with a small `NetlinkMessageBuilder`: a family
  header, attributes, and nested attributes, all 4-byte aligned.
- The socket asks for `NETLINK_EXT_ACK`, so errors carry the kernel's own reason
  ("XDP program already attached") and not just an errno.

The tc/clsact messages were planned as the fiddliest part. Built this way they weren't:
the byte-exact tests caught the layout before any kernel saw it.

**Prefer `bpf_link` everywhere it exists.** Links are refcounted and auto-detach on
process death, which eliminates an entire class of "my program is stuck attached after
a crash" support tickets. Where a program is meant to stay, the link is pinned ([Pinning and privileges](pinning-and-privileges.md)).
