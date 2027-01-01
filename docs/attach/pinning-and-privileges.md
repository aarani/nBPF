# Pinning and privileges

Pinning to bpffs ([Pinning and privileges](#deployment-and-privileges)): maps,
programs and links can be pinned and opened again, by this process or another.
Without a pin, `BpfProgram.List()`, `BpfObjectMap.List()`, `BpfLink.List()` and
`BpfBtfInfo.List()` say what the kernel holds, and `OpenById` opens one
(CAP_SYS_ADMIN; [How attaching works](how-attaching-works.md)). `InterfaceAttachments.Query`
says what is attached to a network interface, and `BpfQuery` what is attached to a
cgroup, network namespace, sockmap or lirc device (CAP_NET_ADMIN).

- **The file system** is usually mounted at `/sys/fs/bpf` (`BpfFs.DefaultPath`); where it isn't, `mount -t bpf bpf
  /sys/fs/bpf` mounts it. Pinning to or opening from a directory that isn't bpffs says so (nBPF checks the file system's
  magic, as libbpf does, since `BPF_OBJ_PIN` only says `EPERM`). bpffs refuses names with a `.`, and nBPF names the one
  that has it.

  `BpfFs.Unpin` removes a pin, and refuses a path that isn't on bpffs, a symbolic link from another file system to a pin
  included (it goes by the directory the name is in). Opening a pin needs `/proc`: `BPF_OBJ_GET` doesn't say whether it
  opened a map, a program or a link, and no other command does, so nBPF reads the fd's name from `/proc/self/fd`, and
  says so where `/proc` isn't mounted.
- **Maps:** `BpfObjectMap.Pin(path)`, `BpfMap<,>.Pin` and so on. They open with
  `BpfObjectMap.Open`, or as their typed views: `BpfMap<K,V>.Open`,
  `BpfPerCpuMap<K,V>.Open`, `BpfSequenceMap<V>.Open` and `BpfRingBuf<E>.Open`.
  Opening reads the map's type and sizes from the kernel
  (`BPF_OBJ_GET_INFO_BY_FD`) and refuses a view that doesn't fit them.
  `BpfMapAccess.ReadOnly` and `WriteOnly` open for less. An opened view or map
  owns its fd and is disposed by the caller. A typed view taken from a loaded
  object's map doesn't, and disposing it leaves the object's map open.
- **Maps from a descriptor:** the same classes also open from a `SafeHandle` of a
  map, one this process holds or was passed over a Unix socket (`SCM_RIGHTS`):
  `BpfObjectMap.Open(handle)`, `BpfMap<K,V>.Open(handle)` and so on. They check
  the same things as `Open(path)`, work on a duplicate (the caller keeps the
  handle) and keep the read-only or write-only of what was passed.
- **Programs:** `BpfProgram.Pin(path)` and `BpfProgram.Open(path, sectionName)`.
  The kernel keeps a program's type but not what it was loaded for, so a cgroup
  tracing or LSM program needs its section name to be attached again.
- **Links:** `XdpAttachment`, `TcAttachment`, `CgroupAttachment`, `TracingAttachment`, `RawTracepointAttachment`,
  `IteratorAttachment`, `StructOpsAttachment` and the perf-event attachments derive from `BpfAttachment`. One that is a
  bpf_link has `Pin(path)`: the program then stays attached however the process ends, and `Dispose` only gives up this
  process's hold.

  `BpfLink.Open(path)` opens it, `Detach()` detaches it (5.9+), and removing the pin once nothing else holds the link
  detaches it too. Pinning links needs 5.7. The other mechanisms have no object to pin, and `Pin` says so: netlink XDP
  and tc filters and `BPF_PROG_ATTACH` cgroup programs already outlive the process, and the perf-event ioctls go with
  it.
- **On load:** a map whose definition says `pinning` (libbpf's `__uint(pinning, LIBBPF_PIN_BY_NAME)`, `[PinByName]` in
  C#) is pinned at `<BpfLoadOptions.PinRootPath>/<name>`, `/sys/fs/bpf` by default. `MapPinPaths` pins maps at other
  paths, `.data` and `.bss` included, and `ProgramPinPaths` pins programs.

  A map already pinned is used instead of a new one, with what it holds, when its type, key size, value size, max
  entries, flags and `map_extra` match (libbpf's check, with what the kernel and the loader add to a map allowed for),
  and refused otherwise. `BpfObjectMap.Reused` says which happened.

  Two loaders that start together both find no pin and both make the map; the one whose `BPF_OBJ_PIN` then finds the
  other's pin (`EEXIST`) closes its own map and reuses the other's, as libbpf does. A map pinned by name whose name is
  no file name (it has a `/`, or is `.` or `..`) is refused with `InvalidDataException`, since it would be pinned
  outside the root.

  A program pin is not reused, as in libbpf: something already pinned at a `ProgramPinPaths` path fails the load, so a
  loader that starts again unpins its programs first. A load that fails removes what it had pinned. As in libbpf, a map
  of maps taken from a pin keeps the inner maps it holds (the object's `values` are for a map the load makes), and a
  program array, made or taken, gets the load's programs.
- **The other map types** are pinned and taken again in the same way, and
  `BpfObjectMap.Open(path)` gives the typed view of each (`AsDevMap()` and the
  rest). An arena is mapped at the same address by every process, so one taken
  from a pin is mapped only when it was made with an address (`map_extra`;
  `[ArenaAddress]` in C#).
- **Without privileges:** a pin is made with mode 0600, so give another user access with `File.SetUnixFileMode` or
  `chown`, and search permission on each directory above it (systemd mounts `/sys/fs/bpf` 0700, and nBPF makes
  directories 0700). Then it depends on the kernel.

  **Before 5.19**, a nonzero `kernel.unprivileged_bpf_disabled` (the default where the kernel is built with
  `CONFIG_BPF_UNPRIV_DEFAULT_OFF`) refuses every `bpf(2)` command to a process without `CAP_BPF` (`CAP_SYS_ADMIN` before
  5.8), opening a pin and reading a map included, passed descriptors too.

  **From 5.19** it only refuses creating maps and loading programs: the pin's file mode decides who opens a pin, and
  whoever is passed a descriptor uses it.

## Deployment and privileges

- **Preflight capability check** with actionable messages. `CAP_BPF` + `CAP_PERFMON`
  (5.8+), `CAP_NET_ADMIN` for network attach; `CAP_SYS_ADMIN` on older kernels.
- **Both memory-accounting regimes:** `RLIMIT_MEMLOCK` bumping pre-5.11, memcg after. *Built* (`MemlockLimit`), the way
  libbpf does it. The first map or program creation checks for `bpf_ktime_get_coarse_ns`, which arrived with memcg
  accounting in 5.11. Only where it's missing is the limit raised to unlimited, once per process, with `AutoRaise` as
  the opt-out. Where the probe is refused, the kernel's release decides.

  A failed raise turns the resulting `EPERM` into a memlock message, which keeps the capability advice unless the probe
  showed an old kernel. The live 5.4 run ([Testing strategy](../testing/testing-strategy.md)) checks the raise with an 8
  MiB map against the guest's 64 KiB default.
- **Split privilege model.** *Built.* A small privileged loader pins maps, programs and links under `/sys/fs/bpf`
  (`BpfLoadOptions`, `[PinByName]`, `Pin`), then the C# service opens them by path (`BpfMap<,>.Open`, `BpfLink.Open` and
  so on). It makes rolling app restarts non-disruptive, since a pinned link keeps its program attached and a pinned map
  keeps its entries.

  Who may open a pin is its file mode and its directories'. Instead of pins, a privileged helper may pass the service
  map descriptors over a Unix socket (`SCM_RIGHTS`; the socket is the application's), which `BpfMap<,>.Open(SafeHandle)`
  and the other map classes take.

  They duplicate the descriptor, so ownership stays with the caller, check it as a pin is checked, and use it as it was
  opened (a read-only one stays read-only). How little privilege the service needs depends on the kernel:
  - From 5.19, `kernel.unprivileged_bpf_disabled` only refuses creating maps and
    loading programs, so the service needs no capability at all.
  - Before 5.19, a nonzero value refuses every `bpf(2)` command without
    `CAP_BPF`/`CAP_SYS_ADMIN`, `BPF_OBJ_GET` and map access included. There the
    split only narrows the service to `CAP_BPF` on 5.8 and newer, and gives it
    nothing before that unless the sysctl is 0.

  Reuse of a pinned map follows libbpf (type, key size, value size, max entries, flags, `map_extra`), and so does a
  loader that finds another's pin where it was about to make its own: it takes the other's map. A mismatch is an error
  and leaves the pin: replacing a map other processes hold is the operator's decision. A reused map of maps keeps what
  it holds; a reused program array is filled with the new load's programs.

  Program pins are not reused, as in libbpf, so a loader that starts again removes them first. Only links are pinned as
  attachments. The netlink and `BPF_PROG_ATTACH` mechanisms already outlive their process, and have no kernel object to
  pin.
- **NativeAOT-clean throughout:** no reflection, no dynamic codegen, trim-safe.
