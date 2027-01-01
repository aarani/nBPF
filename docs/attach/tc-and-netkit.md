# Attaching tc and netkit programs

- **Attaching:** `BpfProgram.AttachTc("eth0")` attaches a tc (`SchedCls`)
  program to the interface's ingress or egress, whichever its `SEC()` name gives
  (`tc/ingress`, `tc/egress`, or the `tcx/` spellings). Plain `SEC("tc")` and
  `SEC("classifier")` also load as tc programs, but name no direction, so they
  need `AttachTc(name, TcAttachType)`. There's also an interface-index overload.
  The program returns `TC_ACT_OK` (0) to pass a packet or `TC_ACT_SHOT` (2) to
  drop it, which means the same under both mechanisms.
- **Two mechanisms**, as with XDP:
  - a **TCX link** (`BPF_LINK_CREATE` with `BPF_TCX_INGRESS`/`EGRESS`, 6.6+),
    the default where it exists. It goes away with the process.
  - **netlink**, used automatically before 6.6: make sure the interface has a
    `clsact` qdisc, then add a direct-action `cls_bpf` filter, as `tc qdisc add
    … clsact` and `tc filter add … bpf da` do. The filter belongs to the
    interface and stays after the process exits, until it's deleted.

  `TcAttachment.DetachesOnProcessExit` says which one you got.
- **Order:** a TCX attach takes a `BpfAttachOrder` (first, before or after another
  program or link, an expected revision), as netkit does.
- **Detaching a netlink filter:** the kernel chooses the filter's handle and
  priority, and echoes them back (`NLM_F_ECHO`), so disposing deletes exactly
  that filter. The `clsact` qdisc stays, since other filters may hang off it. A
  kernel without `clsact` or `cls_bpf` gets an error naming the missing config
  option.

- **Attaching:** `BpfProgram.AttachNetkit("nk0")` puts a tc (`SchedCls`) program on the
  end of the pair its section names (`netkit/primary`, `netkit/peer`), through the pair's
  primary device; an overload takes the end. The link updates, pins and takes a
  `BpfAttachOrder` as a TCX link does. A C# program is written with `[Netkit]` (`Peer =
  true` for the peer's end) and returns a `NetkitAction`.

## How tc attaching works

- **Mechanism.** `Auto` tries a TCX link (`BPF_TCX_INGRESS`/`EGRESS`) and falls back on
  `EINVAL` to netlink. Netlink first adds a `clsact` qdisc (`RTM_NEWQDISC`, handle
  `ffff:`, parent `TC_H_CLSACT`); an existing one (`EEXIST`) is fine. Then it adds a
  `cls_bpf` filter in direct-action mode (`RTM_NEWTFILTER`, parent `ffff:fff2` or
  `ffff:fff3`, protocol `ETH_P_ALL`).
- **Finding the filter again.** Handle and priority are left 0, so the kernel picks
  free ones and never collides with filters others added. `NLM_F_ECHO` makes it send
  the created filter back, and `RTM_DELTFILTER` later deletes exactly that one.
- **Lifetime.** Like netlink XDP, a cls_bpf filter outlives the process. The `clsact`
  qdisc is never removed, since other filters may hang off it.
- **Testing.** Grafting a `clsact` qdisc deactivates the device for an RCU grace
  period: `qdisc_graft()` swaps its transmit queue for `noop_qdisc`, which drops
  everything. On `lo` that loses any datagram another test sends right then (CI
  caught it once, as a cgroup sendmsg4 redirect that never arrived). So the tc
  attach tests run in their own xunit collection with parallelization disabled.
- **Verdicts.** `TC_ACT_OK` (0) and `TC_ACT_SHOT` (2) mean `TCX_PASS` and `TCX_DROP`
  under TCX, so one program serves both mechanisms.
- **Order.** A TCX link takes a place among the hook's programs (`BpfAttachOrder`: first,
  last, before or after a program or link, by object or id) and may require the hook's
  revision (`BPF_F_BEFORE`, `BPF_F_AFTER`, `BPF_F_ID`, `BPF_F_LINK`,
  `expected_revision`). A netlink filter has a priority the kernel picks and no such
  order, so asking for one there is refused.

## How netkit attaching works

- A netkit program is a tc (`SchedCls`) program on one end of a netkit pair (6.7, `CONFIG_NETKIT`), loaded from a
  `netkit/primary` or `netkit/peer` section with that expected attach type, or written in C# with `[Netkit]`.
  `AttachNetkit` creates a `BPF_LINK_TYPE_NETKIT` link through the pair's primary device (the kernel takes both ends
  there), ordered as TCX links are; it updates, pins and detaches like any link.

  The link's information gives the device of the end the program is on, not the primary's. There is no older mechanism
  to fall back to: an older kernel gets `BpfFeatureUnsupportedException` naming 6.7.
