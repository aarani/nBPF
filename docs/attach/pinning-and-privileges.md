# Pinning and privileges

Maps, programs and links can be pinned to bpffs and opened again, by this process or another. Without a pin they can be
[listed and opened by id](listing-and-querying.md).

## The file system

bpffs is usually mounted at `/sys/fs/bpf` (`BpfFs.DefaultPath`); where it is not, `mount -t bpf bpf /sys/fs/bpf` mounts
it. Pinning to or opening from a directory that is not bpffs says so (nBPF checks the file system's magic, as libbpf
does, since `BPF_OBJ_PIN` only says `EPERM`). bpffs refuses names with a `.`, and nBPF names the one that has it.

`BpfFs.Unpin` removes a pin, and refuses a path that is not on bpffs, a symbolic link from another file system to a pin
included (it goes by the directory the name is in). Opening a pin needs `/proc`: no command, `BPF_OBJ_GET` included,
says whether it opened a map, a program or a link, so nBPF reads the fd's name from `/proc/self/fd`, and says so where
`/proc` is not mounted.

## Maps

`BpfObjectMap.Pin(path)`, `BpfMap<,>.Pin` and so on. They open with `BpfObjectMap.Open`, or as their typed views:
`BpfMap<K,V>.Open`, `BpfPerCpuMap<K,V>.Open`, `BpfSequenceMap<V>.Open` and `BpfRingBuf<E>.Open`. The other map types are
pinned and taken again in the same way, and `BpfObjectMap.Open(path)` gives the typed view of each (`AsDevMap()` and
the rest).

Opening reads the map's type and sizes from the kernel (`BPF_OBJ_GET_INFO_BY_FD`) and refuses a view that does not fit
them. `BpfMapAccess.ReadOnly` and `WriteOnly` open for less. An opened view or map owns its fd and is disposed by the
caller. A typed view taken from a loaded object's map does not, and disposing it leaves the object's map open.

An arena is mapped at the same address by every process, so one taken from a pin is mapped only when it was made with an
address (`map_extra`; `[ArenaAddress]` in C#).

## Maps from a descriptor

Instead of pins, a privileged helper may pass a service map descriptors over a Unix socket (`SCM_RIGHTS`; the socket is
the application's). The map classes also open from a `SafeHandle`: `BpfObjectMap.Open(handle)`,
`BpfMap<K,V>.Open(handle)` and so on. They check the same things as `Open(path)`, work on a duplicate (the caller keeps
the handle) and keep the read-only or write-only of what was passed.

## Programs

`BpfProgram.Pin(path)` and `BpfProgram.Open(path, sectionName)`. The kernel keeps a program's type but not what it was
loaded for, so a cgroup, tracing or LSM program needs its section name to be attached again.

## Links

`XdpAttachment`, `TcAttachment`, `CgroupAttachment`, `TracingAttachment`, `RawTracepointAttachment`,
`IteratorAttachment`, `StructOpsAttachment` and the perf-event attachments derive from `BpfAttachment`. One that is a
bpf_link has `Pin(path)` (5.7): the program then stays attached however the process ends, and `Dispose` only gives up
this process's hold. `BpfLink.Open(path)` opens it, `Detach()` detaches it (5.9+), and removing the pin once nothing
else holds the link detaches it too.

The other mechanisms have no object to pin, and `Pin` says so: netlink XDP and tc filters and `BPF_PROG_ATTACH` cgroup
programs already outlive the process, and the perf-event ioctls go with it.

## Pins made on load

A map whose definition says `pinning` (libbpf's `__uint(pinning, LIBBPF_PIN_BY_NAME)`, `[PinByName]` in C#) is pinned at
`<BpfLoadOptions.PinRootPath>/<name>`, `/sys/fs/bpf` by default. `MapPinPaths` pins maps at other paths, `.data` and
`.bss` included, and `ProgramPinPaths` pins programs. A load that fails removes what it had pinned.

- A map already pinned is used instead of a new one, with what it holds, when its type, key size, value size, max
  entries, flags and `map_extra` match (libbpf's check, with what the kernel and the loader add to a map allowed for).
  `BpfObjectMap.Reused` says which happened. A mismatch is an error and leaves the pin: replacing a map other processes
  hold is the operator's decision.
- Two loaders that start together both find no pin and both make the map; the one whose `BPF_OBJ_PIN` then finds the
  other's pin (`EEXIST`) closes its own map and reuses the other's, as libbpf does.
- A map pinned by name whose name is no file name (it has a `/`, or is `.` or `..`) is refused with
  `InvalidDataException`, since it would be pinned outside the root.
- A program pin is not reused, as in libbpf: something already pinned at a `ProgramPinPaths` path fails the load, so a
  loader that starts again unpins its programs first.
- A map of maps taken from a pin keeps the inner maps it holds (the object's `values` are for a map the load makes). A
  program array, made or taken, gets the load's programs.

## Without privileges

A small privileged loader pins maps, programs and links, and the C# service opens them by path. A pinned link keeps its
program attached and a pinned map keeps its entries, so the service can be restarted without disruption.

A pin is made with mode 0600, and who may open it is its file mode and its directories': give another user access with
`File.SetUnixFileMode` or `chown`, and search permission on each directory above it (systemd mounts `/sys/fs/bpf` 0700,
and nBPF makes directories 0700). How little privilege the service then needs depends on the kernel:

- **From 5.19**, `kernel.unprivileged_bpf_disabled` only refuses creating maps and loading programs, so the service
  needs no capability at all: the pin's file mode decides who opens a pin, and whoever is passed a descriptor uses it.
- **Before 5.19**, a nonzero value (the default where the kernel is built with `CONFIG_BPF_UNPRIV_DEFAULT_OFF`) refuses
  every `bpf(2)` command to a process without `CAP_BPF` (`CAP_SYS_ADMIN` before 5.8), opening a pin and reading a map
  included, passed descriptors too. There the split only narrows the service to `CAP_BPF` on 5.8 and newer, and gives it
  nothing before that unless the sysctl is 0.

## A load that fails over a pin

Whatever the exception's type, `BpfPinFailure.Of(exception)` says which pin it is about: the path, and the map's or
program's name.

## Capabilities

A load or attach that lacks a capability says which: `CAP_BPF` with `CAP_PERFMON` (5.8+), `CAP_NET_ADMIN` for network
attach, `CAP_SYS_ADMIN` on older kernels.

## Memory accounting

Before 5.11 the kernel charges BPF maps and programs against `RLIMIT_MEMLOCK` (64 KiB by default); from 5.11, against
the memory cgroup. `MemlockLimit` handles it the way libbpf does: the first map or program creation checks for
`bpf_ktime_get_coarse_ns`, which arrived with memcg accounting, and only where it is missing raises the limit to
unlimited, once per process. Where the probe is refused, the kernel's release decides. Set `MemlockLimit.AutoRaise`
to false to manage the limit yourself.

A failed raise turns the resulting `EPERM` into a memlock message, which keeps the capability advice unless the probe
showed an old kernel. The live 5.4 run checks the raise with an 8 MiB map against the guest's 64 KiB default.

## NativeAOT

The libraries are NativeAOT-clean: no reflection, no dynamic codegen, trim-safe. They are built with the analyzers
(`IsAotCompatible`, warnings as errors), and CI publishes applications on them with NativeAOT, every trim and AOT warning
an error, and runs them: the tutorial's [hosted service](../hosting.md) (`eng/tutorial-smoke.sh`), and one that loads a
program by type (`BpfObject.Load(typeof(T))`) and through its generated class (`eng/pack-smoke.sh --run`).
