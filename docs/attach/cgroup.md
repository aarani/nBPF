# Attaching cgroup programs

`BpfProgram.AttachCgroup(path)` attaches a cgroup program to a cgroup v2 directory, at the hook its `SEC()` name gives.
`AttachCgroup(path, attachType)` names the hook explicitly. The program runs for every process in that cgroup or below
it (for socket hooks, every socket such a process created). It returns 1 to allow and 0 to deny, which the caller sees
as `EPERM` (cgroup_skb: a dropped packet).

## Hooks

`CgroupAttachType` lists every one, with libbpf's section names. A hook newer than 5.4 says the release it needs where
the kernel lacks it.

| Program type | Sections |
|---|---|
| cgroup_skb | `cgroup_skb/ingress`, `cgroup_skb/egress`; `cgroup/skb`, whose direction is given to `AttachCgroup` |
| cgroup_sock | `cgroup/sock_create` (or `cgroup/sock`), `cgroup/post_bind4`, `cgroup/post_bind6`, `cgroup/sock_release` (5.9) |
| cgroup_sock_addr | `cgroup/bind4`, `bind6`, `connect4`, `connect6`, `sendmsg4`, `sendmsg6`, `recvmsg4`, `recvmsg6`; `getpeername4`, `getpeername6`, `getsockname4`, `getsockname6` (5.8); `connect_unix`, `sendmsg_unix`, `recvmsg_unix`, `getpeername_unix`, `getsockname_unix` (6.7) |
| cgroup_device | `cgroup/dev` |
| cgroup_sysctl | `cgroup/sysctl` |
| cgroup_sockopt | `cgroup/getsockopt`, `cgroup/setsockopt` |
| sock_ops | `sockops` (4.13) |

Each hook takes one program type. A kernel without a newer hook refuses the load, and the loader then loads a trivial
program at the hook to say which release it needs. sock_ops attaches the same way as the others.

## Expected attach type

A cgroup program is loaded with its hook as `expected_attach_type`, taken from its section name or given to
`BpfProgram.LoadCgroup(hook, insns)` for hand-assembled programs. cgroup_sock_addr programs cannot be loaded without
it, and `Load` refuses them. cgroup_sock and cgroup_sock_addr programs attach only at the hook they were loaded for:
`AttachCgroup` refuses any other hook, and any program whose type the hook does not take, before the kernel would answer
`EINVAL`. `BpfProgram.CgroupAttachType` says which hook a program was loaded for. The sock_addr feature probe loads
with `connect4` for the same reason.

## Two mechanisms

- A **bpf_link** (`BPF_LINK_CREATE` on the cgroup directory's fd, 5.7+), the default where it exists. It goes away with
  the process.
- **`BPF_PROG_ATTACH`** with `BPF_F_ALLOW_MULTI`, which `Auto` falls back to on `EINVAL`, the answer of 5.4 to 5.6. It
  belongs to the cgroup, so it stays after the process exits until it is detached or the cgroup is removed. The flag
  neither replaces nor is blocked by other tools' programs, systemd's among them. `BPF_PROG_DETACH` needs the program's
  fd, because more than one program may be attached, so the attachment keeps the program's handle open until it is
  disposed.

`CgroupAttachment.DetachesOnProcessExit` says which one you got. Two links may carry the same program, but
`BPF_PROG_ATTACH` refuses it a second time with `EINVAL` (not `EEXIST`), and the error says so.

One kernel difference: when post_bind denies a bind, 5.4 leaves the port held by the denied socket until that socket
closes, while newer kernels release it at once.
