# Attaching XDP programs

`BpfProgram.AttachXdp("eth0")` (or an interface index) attaches the program and returns an `XdpAttachment`; disposing it
detaches. The mode is `Default` (the kernel picks), `Generic`, `Native` or `Offload`.

## Sections

`BpfObject.Load` takes `SEC("xdp")`, `SEC("xdp/...")` and their multi-buffer forms `SEC("xdp.frags")` and
`SEC("xdp.frags/...")`; other look-alikes are rejected.

A multi-buffer program takes packets that are not in one piece, so it can be attached natively to a device with jumbo
frames (veth from 5.19). It is loaded with `BPF_F_XDP_HAS_FRAGS` (5.18). An older kernel refuses it by name ("needs
kernel 5.18"), since the program would load as a different thing without the flag.

## Two mechanisms

`Auto` tries `BPF_LINK_CREATE` and falls back to netlink only on `EINVAL`, which is how 5.4 to 5.8 answer an XDP link.
The interface index is checked first, so that `EINVAL` cannot mean a bad index. Callers can force either mechanism, and
`XdpAttachment.DetachesOnProcessExit` says which one you got.

- A **bpf_link** (5.9+) belongs to the process: if it exits, even by crashing, the program is detached. A link
  attachment is finalized like any other handle, so one that becomes unreachable detaches.
- **netlink** (`RTM_SETLINK` with `IFLA_XDP`) belongs to the interface and stays until it is detached, which only
  `Dispose` does, even after the process exits. Ask for it when the program should outlive the process.

Netlink is spoken directly, with no libmnl or iproute2.

## Other programs are left alone

nBPF never replaces or detaches a program it did not attach. Netlink attaches with `XDP_FLAGS_UPDATE_IF_NOEXIST`, and a
netlink detach names its own program (`XDP_FLAGS_REPLACE` with `IFLA_XDP_EXPECTED_FD`, 5.7+). 5.4 to 5.6 reject that
flag, and there nBPF compares program ids and then detaches, which leaves a small window between the check and the
detach.

## Errors

Errors say what happened: an unknown interface, a program already attached, a driver without native XDP, or links
missing (5.9). On kernels from 4.12 they also include the kernel's own reason.
