# Attaching XDP programs

- `BpfObject.Load` recognizes XDP programs: `SEC("xdp")`, `SEC("xdp/...")`
  and their multi-buffer forms `SEC("xdp.frags")` and `SEC("xdp.frags/...")`,
  which are loaded with `BPF_F_XDP_HAS_FRAGS` (Linux 5.18; older kernels get a
  "needs kernel 5.18" error). Such a program takes packets that are not in one
  piece, so it can be attached natively to a device with jumbo frames (veth
  from 5.19). Other look-alikes are rejected.
- `BpfProgram.AttachXdp("eth0")` (or an interface index) attaches the program
  and returns an `XdpAttachment`; disposing it detaches. The mode is `Default`
  (the kernel picks), `Generic`, `Native` or `Offload`. There are two ways to
  attach, as [How attaching works](how-attaching-works.md) plans:
  - a **bpf_link** (`BPF_LINK_CREATE`, 5.9+), the default where it exists. It
    belongs to the process: if the process exits, even by crashing, the program
    is detached.
  - **netlink** (`RTM_SETLINK` with `IFLA_XDP`), used automatically when the
    kernel has no XDP links, as on 5.4. It belongs to the interface and stays
    until it's detached, even after the process exits.
    `XdpAttachment.DetachesOnProcessExit` says which one you got. You can also
    ask for netlink on purpose, when the program should outlive the process.

  Netlink is spoken directly, with no libmnl or iproute2, and nBPF never
  replaces or detaches a program it didn't attach. Errors say what happened: an
  unknown interface, a program already attached, a driver without native XDP, or
  links missing (5.9). On kernels from 4.12, they also include the kernel's own reason.

## How it works

- **Mechanism.** `Auto` tries `BPF_LINK_CREATE` and falls back to netlink only on
  `EINVAL`, which is how 5.4–5.8 answer an XDP link. The interface index is checked
  first, so that `EINVAL` can't mean a bad index. Callers can force either mechanism.
- **Not replacing other programs.** Netlink attaches with `XDP_FLAGS_UPDATE_IF_NOEXIST`,
  so neither mechanism replaces a program it didn't attach. A netlink detach names its own
  program (`XDP_FLAGS_REPLACE` with `IFLA_XDP_EXPECTED_FD`, 5.7+), so it leaves another's
  alone. 5.4–5.6 reject the flag, and there nBPF compares program ids and then detaches,
  which leaves a small window between the check and the detach.
- **Lifetime.** A link attachment is finalized like any other handle, so one that
  becomes unreachable detaches. A netlink attachment detaches only on `Dispose`.

**Multi-buffer XDP** is a load flag: `BPF_F_XDP_HAS_FRAGS` for `xdp.frags` sections
(5.18), refused by name on older kernels, since the program would load as a different
thing without it.
