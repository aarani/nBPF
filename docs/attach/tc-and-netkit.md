# Attaching tc and netkit programs

## tc

`BpfProgram.AttachTc("eth0")` attaches a tc (`SchedCls`) program to the interface's ingress or egress, whichever its
`SEC()` name gives (`tc/ingress`, `tc/egress`, or the `tcx/` spellings). Plain `SEC("tc")` and `SEC("classifier")` also
load as tc programs but name no direction, so they need `AttachTc(name, TcAttachType)`. There is also an
interface-index overload. The program returns `TC_ACT_OK` (0) to pass a packet or `TC_ACT_SHOT` (2) to drop it; under
TCX these mean `TCX_PASS` and `TCX_DROP`, so one program serves both mechanisms.

### Two mechanisms

`TcAttachment.DetachesOnProcessExit` says which one you got.

- A **TCX link** (`BPF_LINK_CREATE` with `BPF_TCX_INGRESS`/`EGRESS`, 6.6+), the default where it exists. It goes away
  with the process.
- **netlink**, which `Auto` falls back to on `EINVAL`. It first makes sure the interface has a `clsact` qdisc
  (`RTM_NEWQDISC`, handle `ffff:`, parent `TC_H_CLSACT`; an existing one, `EEXIST`, is fine), then adds a `cls_bpf`
  filter in direct-action mode (`RTM_NEWTFILTER`, parent `ffff:fff2` or `ffff:fff3`, protocol `ETH_P_ALL`), as
  `tc qdisc add … clsact` and `tc filter add … bpf da` do. The filter belongs to the interface and stays after the
  process exits, until it is deleted. A kernel without `clsact` or `cls_bpf` gets an error naming the missing config
  option.

The filter's handle and priority are left 0, so the kernel picks free ones and never collides with filters others
added. `NLM_F_ECHO` makes it send the created filter back, and disposing deletes exactly that one (`RTM_DELTFILTER`).
The `clsact` qdisc is never removed, since other filters may hang off it.

### Order

A TCX link takes a place among the hook's programs (`BpfAttachOrder`: first, last, before or after a program or link,
by object or id) and may require the hook's revision (`BPF_F_BEFORE`, `BPF_F_AFTER`, `BPF_F_ID`, `BPF_F_LINK`,
`expected_revision`). A netlink filter has a priority the kernel picks and no such order, so asking for one there is
refused.

## netkit

A netkit program is a tc (`SchedCls`) program on one end of a netkit pair (6.7, `CONFIG_NETKIT`). Its section says which
end, `netkit/primary` or `netkit/peer`, and gives the expected attach type; in C# it is written with `[Netkit]`
(`Peer = true` for the peer's end) and returns a `NetkitAction`.

`BpfProgram.AttachNetkit("nk0")` takes the pair's primary device, through which the kernel takes both ends; an overload
takes the end. It creates a `BPF_LINK_TYPE_NETKIT` link, which takes a `BpfAttachOrder` as a TCX link does, and updates,
pins and detaches like any link. The link's information gives the device of the end the program is on, not the
primary's. There is no older mechanism to fall back to: an older kernel gets `BpfFeatureUnsupportedException` naming
6.7.
