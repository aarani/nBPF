# LSM, iterators, struct_ops, freplace and the other program types

`BpfObject.Load` reads each from its section, as libbpf spells it; `BpfProgram` has the way to attach or run it, and
`TypedPrograms.Tracing.cs` a typed wrapper. A kernel too old for one is told the release it needs
(`BpfFeatureUnsupportedException`).

| Program | Sections | Since | Host side |
|---|---|---|---|
| Raw tracepoint | `raw_tp/`, `raw_tracepoint/` (`.w` writable) | 4.17 (5.2) | `AttachRawTracepoint()` |
| BTF tracepoint | `tp_btf/` | 5.5 | `AttachTracing()` |
| fmod_ret | `fmod_ret/`, `fmod_ret.s/` | 5.7 | `AttachTracing()` |
| LSM | `lsm/`, `lsm.s/` | 5.7 | `AttachTracing()` |
| lsm_cgroup | `lsm_cgroup/` | 6.0 | `AttachCgroup(path)` |
| Iterator | `iter/`, `iter.s/` | 5.8 | `AttachIterator(options)` |
| Syscall | `syscall` | 5.14 | `RunSyscall(ref context)`, which returns the program's `int` |
| perf_event | `perf_event` | 4.9 | `AttachPerfEvent(options)` |
| struct_ops | `struct_ops/`, `struct_ops.s/`; `.struct_ops`, `.struct_ops.link` | 5.6 | `BpfObject.StructOps[name].Attach()` |
| freplace | `freplace/`, `freplace` | 5.6 | `AttachFreplace()` |
| fentry, fexit on a BPF program | `fentry/`, `fexit/` | 5.5 | `AttachTracing()` |

## The target in the kernel's BTF

As for [fentry](fentry-and-fexit.md), the section names what the program is for, and the loader finds it in the running
kernel's BTF as libbpf does: a tracepoint by the typedef `btf_trace_<name>`, a hook by `bpf_lsm_<hook>`, an iterator by
`bpf_iter_<target>`.

## Programs on programs

`BpfLoadOptions.AttachTargets` says, by the object's program name, which loaded program (and which function of it, by
default the one the section names) an freplace program replaces or an fentry or fexit program traces, as libbpf's
`set_attach_target` (`bpf_program__set_attach_target`) does. The load names the target program's fd and the function's
id in that program's BTF, which the loader reads back from the kernel (`BPF_BTF_GET_FD_BY_ID`).

The function is a global one (an XDP or tc program's own is). An freplace program is a bpf_link, made by
`BPF_LINK_CREATE` with the target (5.10+), else `BPF_RAW_TRACEPOINT_OPEN`; from 5.10 it can be attached again, and also
to the same function of another program (`AttachFreplace(target, function)`). fentry and fexit on a program always use
`BPF_RAW_TRACEPOINT_OPEN` and attach once per load: the kernel retargets only freplace.

The kernel compares signatures for freplace alone, so for a C# fentry or fexit the compiler records the declared
parameters in a decl tag, and the loader compares them. The kernel refuses fmod_ret on a BPF program, and takes no
replacement of a function it traces.

## LSM

LSM programs run only where `bpf` is among the active security modules. A kernel without it loads and attaches them all
the same and never calls them, so attaching reads `/sys/kernel/security/lsm` and fails there instead.

## Iterators

An iterator is a link (`IteratorAttachment`); `Open()` is one walk as a `Stream`, with `ReadAllText()` and
`ReadAll<T>()`. `IteratorOptions` names the map of an element iterator (5.9), one thread or process for the task
iterators, or the cgroup a cgroup iterator starts at (6.1) and how it walks from there (`CgroupIteratorOrder`; its
immediate children from 7.0).

An older kernel ignores the members of `bpf_iter_link_info` it does not know and walks everything, so the loader checks
the kernel's BTF for the member before asking for one task or a cgroup.

## perf_event

The programs go on perf events the loader opens (every online CPU, one CPU or one thread; period or frequency) or one
the caller opened, by a link (5.15) or the ioctl.

## struct_ops

The object is clang's and libbpf's: a variable of the structure in `.struct_ops` or `.struct_ops.link`, whose function
members are relocations to the programs that implement them and whose data members are set in place.

The loader matches members by name with the running kernel's `bpf_struct_ops_<structure>` value type, so
`tcp_congestion_ops`, `sched_ext_ops` and any other structure the kernel registers from BPF work alike: nothing is
special to one. It loads each program for its member (the structure's BTF id and the member's index), and at attach
writes the program fds and data members into a map created with the object's BTF.

A structure of a kernel module is found as libbpf finds it: the module whose BTF has the value type has the structure,
the programs are loaded with that BTF (`attach_btf_obj_fd`), and the map is made with it too (`value_type_btf_obj_fd`
and `BPF_F_VTYPE_BTF_OBJ_FD`, 6.9), so the object keeps the module's BTF open.

Each `Attach` makes a map and, from 6.4, a link, which goes with the process, so that a crashed process leaves nothing
registered. Before 6.4, on 6.4 and 6.5 for a structure they cannot link (one without `validate` and `update`), or with
`StructOpsAttachMechanism.Map`, the registration stays until disposed.

Linux 5.10.276 panics when TCP first calls into a registered congestion control where the SRSO mitigation (AMD) or the
indirect target selection one (Intel) is on: a kernel bug.
