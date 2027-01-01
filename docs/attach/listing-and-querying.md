# Listing what the kernel holds and what is attached

## By id

`BpfProgram.List()`, `BpfObjectMap.List()`, `BpfLink.List()` and `BpfBtfInfo.List()` (and `ListIds`) say what the kernel
holds, and `OpenById` opens one, without a pin. They use `BPF_{PROG,MAP,BTF,LINK}_GET_NEXT_ID` and the matching `GET_FD_BY_ID`
(CAP_SYS_ADMIN; links from 5.8, BTF from 5.4). `List` leaves out an object freed between the two calls.

What each is comes from `BPF_OBJ_GET_INFO_BY_FD`. A link's is a record of its kind (`BpfCgroupLinkInfo`,
`BpfPerfEventLinkInfo` and the rest) with where it is attached: the interface and attach type of XDP, TCX and netkit
links, the cgroup, namespace, map or function of the others. Names and lists come with a second request, no longer than
the first says the kernel's structure is, since a pointer past that is refused. The layouts are generated from the
pinned kernel BTF (`eng/gen-bpf-uapi.cs`), as the attach types and commands of bpf(2) are.

## What is attached

`BpfQuery` is `BPF_PROG_QUERY` (CAP_NET_ADMIN), on every target the kernel serves:

- cgroup hooks, attached or effective (4.15)
- lirc devices (4.18)
- a network namespace's flow dissector (5.0) and sk_lookup programs (5.9)
- the parts of a sockmap (5.18)
- TCX (6.6) and netkit (6.7)

The answer has the programs in the order they run, the hook's flags and its revision (which a TCX hook loses with its
last program), and link ids for TCX and netkit, the only hooks the kernel gives them for.

`InterfaceAttachments.Query` is everything on one network interface: for ingress and egress the TCX programs and the
`cls_bpf` filters of a netlink dump (`RTM_GETTFILTER`; a plain `ingress` qdisc has no egress hook, which the qdisc dump
tells), XDP's program ids per mode from the link's netlink attributes, and both ends of a netkit pair. A netkit pair is
asked through its primary device, so a peer whose primary is in another namespace has no answer.

## Whether an attachment is still there

`BpfAttachment.QueryState` asks the kernel whether the program is still where the attachment put it, and
`BpfAttachment.ProgramId` says which program it is. A link is asked what it holds (`BPF_OBJ_GET_INFO_BY_FD`: the program,
and the interface, cgroup or namespace, which is zeroed once the link is detached or its target gone). What is no link is
looked for where it is: XDP and tc filters over netlink, a cgroup's hook, a route, a struct_ops map's state. A socket's
program cannot be asked about (`Unknown`).
