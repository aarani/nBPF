# Attaching cgroup programs

- **Attaching:** `BpfProgram.AttachCgroup(path)` attaches a cgroup program to
  a cgroup v2 directory, at the hook its `SEC()` name gives.
  `AttachCgroup(path, attachType)` names the hook explicitly. The program runs
  for every process in that cgroup or below it (for socket hooks, every socket
  such a process created). It returns 1 to allow and 0 to deny, which the
  caller sees as `EPERM` (cgroup_skb: a dropped packet).
- **Hooks** (`CgroupAttachType`): every one, with libbpf's section names. A hook
  newer than 5.4 says the release it needs where the kernel lacks it.

  | Program type | Sections |
  |---|---|
  | cgroup_skb | `cgroup_skb/ingress`, `cgroup_skb/egress`; `cgroup/skb`, whose direction is given to `AttachCgroup` |
  | cgroup_sock | `cgroup/sock_create` (or `cgroup/sock`), `cgroup/post_bind4`, `cgroup/post_bind6`, `cgroup/sock_release` (5.9) |
  | cgroup_sock_addr | `cgroup/bind4`, `bind6`, `connect4`, `connect6`, `sendmsg4`, `sendmsg6`, `recvmsg4`, `recvmsg6`; `getpeername4`, `getpeername6`, `getsockname4`, `getsockname6` (5.8); `connect_unix`, `sendmsg_unix`, `recvmsg_unix`, `getpeername_unix`, `getsockname_unix` (6.7) |
  | cgroup_device | `cgroup/dev` |
  | cgroup_sysctl | `cgroup/sysctl` |
  | cgroup_sockopt | `cgroup/getsockopt`, `cgroup/setsockopt` |
  | sock_ops | `sockops` (4.13) |

  A program is loaded with its hook as `expected_attach_type`, which
  cgroup_sock_addr programs can't load without. `BpfProgram.LoadCgroup(hook,
  insns)` does the same for hand-assembled programs, and `Load` refuses
  cgroup_sock_addr. cgroup_sock and cgroup_sock_addr programs attach only at
  the hook they were loaded for. `AttachCgroup` refuses any other hook, and any
  program whose type the hook doesn't take. `BpfProgram.CgroupAttachType`
  says which hook a program was loaded for.
- **Two mechanisms**, as with XDP:
  - a **bpf_link** (`BPF_LINK_CREATE` on the cgroup's fd, 5.7+), the default
    where it exists. It goes away with the process.
  - **`BPF_PROG_ATTACH`** with `BPF_F_ALLOW_MULTI`, used automatically before
    5.7. It belongs to the cgroup, so it stays after the process exits until
    it's detached or the cgroup is removed.

  `CgroupAttachment.DetachesOnProcessExit` says which one you got.
  `BPF_F_ALLOW_MULTI` keeps programs other tools attached, such as systemd's.
  To detach, `BPF_PROG_DETACH` needs the program's fd, so the attachment keeps
  the program's handle open until it's disposed.
- **Duplicates differ by mechanism:** two links may carry the same program, but
  `BPF_PROG_ATTACH` refuses it a second time (`EINVAL`), and the error says so.

## How it works

- **Mechanism.** `Auto` tries `BPF_LINK_CREATE` on the cgroup directory's fd and
  falls back to `BPF_PROG_ATTACH` on `EINVAL`, which is how 5.4–5.6 answer. The
  fallback uses `BPF_F_ALLOW_MULTI`, so it neither replaces nor is blocked by
  other tools' programs, systemd's among them.
- **Lifetime.** As with netlink XDP, a `BPF_PROG_ATTACH` attachment belongs to the
  cgroup and outlives the process. Detaching it needs `BPF_PROG_DETACH` with the
  program's fd, because more than one program may be attached, so the attachment
  holds a reference on the program's handle until it's disposed.
- **Duplicates.** The same program may ride two links on one cgroup;
  `BPF_PROG_ATTACH` refuses it the second time with `EINVAL`, not `EEXIST`.
- **Testing.** A socket belongs to the cgroup of the process that created it, for life. So tests create a throwaway
  child cgroup, move the test process in just long enough to create one socket, and move it back. Sockets created
  elsewhere are the control. Moving the process moves all its threads, so every test that does it runs in one xunit
  collection, one test at a time.

  Programs attached in tests act only on things nothing else in the suite does (their own ports, `/dev/full`,
  `kernel.domainname`), because tests in other collections can still create sockets while the process is inside a test
  cgroup.
- **Hooks and program types.** `CgroupAttachType` lists the hooks. Of those 5.4 has,
  each takes one program type: cgroup_skb (ingress, egress), cgroup_sock
  (sock_create, post_bind4/6), cgroup_sock_addr (bind, connect, sendmsg, recvmsg,
  v4 and v6), cgroup_device and cgroup_sysctl. All of them share the attach
  code above. One kernel difference the tests ran into: when post_bind denies a
  bind, 5.4 leaves the port held by the denied socket until that socket closes,
  while newer kernels release it immediately.
- **Expected attach type.** A cgroup program is loaded with its hook as
  `expected_attach_type`, taken from its section name (libbpf's spellings,
  e.g. `cgroup/connect4`) or given to `BpfProgram.LoadCgroup`.
  cgroup_sock_addr programs don't load without it. cgroup_sock and
  cgroup_sock_addr programs attach only at the hook they were loaded for, so
  `AttachCgroup` refuses any other hook before the kernel would answer
  `EINVAL`. The sock_addr feature probe loads with `connect4` for the same
  reason.
- **Newer hooks and sockopt.** sock_release (5.9), getpeername and getsockname (5.8),
  the unix sock_addr hooks (6.7) and cgroup_sockopt's two attach through the same code.
  A kernel without one refuses the load, and the loader then loads a trivial program at
  the hook to say which release it needs. sock_ops attaches the same way.
