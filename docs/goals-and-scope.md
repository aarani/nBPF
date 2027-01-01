# Goals and scope

> A managed eBPF loader and toolchain for C#, with a type-provider-style
> design-time surface generated from kernel BTF.

**Status:** the plan. Phases 0 and 1 are built — the ELF reader of [the ELF reader](loader/elf-reader.md), the BTF
parser of [the BTF and BTF.ext parsers](loader/btf-parser.md), and the map / global-data / subprogram relocations of
[Relocations and CO-RE](loader/relocations-and-co-re.md) exist, so a real clang tracepoint object loads end to end.

Phase 2's CO-RE engine is built: `.BTF.ext` parsing, the resolver, the instruction patcher, and vmlinux BTF loading,
wired into `BpfObject.Load` and verified end to end in the container tests against a suite pinning libbpf's semantics.

Its offline cross-kernel check is in place: every relocation of the fixtures is resolved against the BTF of distribution
kernels from 5.4 to 7.4, and checked against libbpf's answers (see [Testing
strategy](testing/testing-strategy.md#83-co-re-portability-matrix-in-ci)).

The feature probe module is built ([Kernel feature probes](loader/kernel-feature-probes.md)), and the exit criterion
holds on booted kernels: the Linux suite, including CO-RE against the running kernel's own BTF, passes on 6.8.12 under
Apple `container` and on 5.4.302 in QEMU in CI ([Testing strategy](testing/testing-strategy.md)). That completes phase 2.

Carried over, by decision rather than oversight: the probes of [Kernel feature probes](loader/kernel-feature-probes.md)
that wait on attachment went to phase 3, which deferred them (they are built since), and the extern steps of
[Relocations and CO-RE](loader/relocations-and-co-re.md) are done (#46). Phase 3 is done, and these attach targets of
[How attaching works](attach/how-attaching-works.md) are built:
- **XDP.** Programs load from objects, and their packet logic is tested through
  `BPF_PROG_TEST_RUN` ([Testing strategy](testing/testing-strategy.md)). They attach through a bpf_link where the kernel has
  one, and through netlink `IFLA_XDP` where it doesn't. The drop counter works on
  loopback in generic mode on 6.18 and 5.4. It also works on a veth pair in native
  (driver) mode, which is phase 3's exit criterion.
- **Tracepoints, kprobes and uprobes.** They attach through a perf-event bpf_link
  (5.15+), or else `PERF_EVENT_IOC_SET_BPF`. kprobes and uprobes are created through
  their PMUs.
- **cgroup.** Every cgroup hook Linux 5.4 has: cgroup_skb (ingress, egress),
  cgroup_sock (sock_create, post_bind4/6), cgroup_sock_addr (bind, connect,
  sendmsg and recvmsg, v4 and v6), cgroup_device and cgroup_sysctl, and since then
  the newer hooks (sock_release, the name and unix ones), cgroup_sockopt and sock_ops. They attach
  through a cgroup bpf_link (5.7+), or else `BPF_PROG_ATTACH` with
  `BPF_F_ALLOW_MULTI`.
- **tc.** It attaches through a TCX link (6.6+), or else a netlink `clsact` qdisc
  plus a direct-action `cls_bpf` filter.
- **fentry/fexit.** Loaded against the running kernel's BTF and attached with
  `BPF_RAW_TRACEPOINT_OPEN` (5.5+); 5.4 gets a clear "needs 5.5".
- **Many probes, USDT, multi-buffer XDP and replacement** came after the phase:
  kprobe_multi and uprobe_multi with a probe per function as the fallback, USDT probes,
  `xdp.frags`, and another program in an attachment's place ([How attaching works](attach/how-attaching-works.md)).
- **The other tracing and interface types.** Raw and BTF tracepoints, fmod_ret,
  LSM and lsm_cgroup, BPF iterators, syscall programs, perf_event programs,
  struct_ops, and freplace, fentry and fexit on BPF programs ([How attaching works](attach/how-attaching-works.md)).

That completes phase 3. XDP on a physical NIC, which neither CI nor the dev container has, was deferred on purpose. So
were the attach-related probes of [Kernel feature probes](loader/kernel-feature-probes.md) (`bpf_link`, TCX), which are
built since.

Past phase 3, the first slice of the skeleton generator of [the design-time
surfaces](design-time/type-provider-surfaces.md#skeleton-from-a-bpfo-p1) is built (`Nbpf.SourceGen`) and the packages of
[Packages](packages.md) are published as previews; the rest of phases 4 to 8 is still design.

A compiler from a restricted subset of C# straight to BPF is a parallel track ([Roadmap and
phases](roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf), detail in [the compiler's documents](compiler/goal-scope-and-decisions.md)); its
milestones M0 to M6 are done, with M7 mostly done, M8, M9, M11 and M12 done on 5.15, 6.8 and 6.18, M10 done, and M13
done (M14, hardening, done): the `Nbpf.Kernel` authoring surface, the first fixture with its clang oracle,
`Nbpf.Compiler`'s IL reader with a `dump` command, its SSA front end with pointer-kind analysis and the null-check
diagnostic, the restriction checker with stack accounting, the backend that compiles to BPF instructions and writes them
as a BPF object file the loader reads, loops, CO-RE against generated kernel types, and the MSBuild targets that run it
on `dotnet build`; kernels from 5.15 to 7.4 load and run those objects in CI.

The [README](../README.md#what-does-not-work-yet) lists what does not work yet. **Target:** .NET 10+ (library), netstandard2.0 (generators), Linux 5.4+
(runtime loader), Linux 5.15+ (programs compiled from C#).

## Goals and non-goals

### Goals

- **Zero native dependencies at runtime.** A NativeAOT'd single static binary with
  BPF programs embedded, running in a distroless container.
- **CO-RE by default.** One build artifact runs unmodified across kernel versions
  and distro configs.
- **Nothing is copied from the kernel by hand.** Every struct, enum, flag, helper, program
  type and map type a program needs is generated from pinned kernel headers and BTF. Generated code
  carries the kernel's own documentation and license, and a compiled object or host binary holds
  only what its program touched ([Generating the kernel's types](design-time/kernel-type-generation.md)).
  A surface that is only partly there is a gap to close, not a limit of the design.
- **PascalCase everywhere.** Every generated name is PascalCase, kernel types and fields included
  (`task_struct` is `TaskStruct`, `skc_dport` is `SkcDport`), however the kernel spells it
  ([Generating the kernel's types](design-time/kernel-type-generation.md)).
- **No stringly-typed API.** Map names, program names, tracepoint names, and event
  struct layouts are all compile-time entities derived from BTF.
- **Errors move left.** Verifier rejections should surface as IDE squiggles, not as
  an `errno` at 3am.
- **Trim- and AOT-clean throughout.** No reflection, no dynamic codegen.
- **BPF programs in C# too, on a parallel track.** A restricted subset compiled
  straight from IL to a BPF object, with no clang
  ([Roadmap and phases](roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf)). The loader and the C path
  don't depend on it. This used to be a non-goal; the plan changed after phase 3.

### Non-goals

- Windows support in v1 (but see the note in [Risks](risks.md) — keep the door open).
- Being a general-purpose ELF or BTF library. These are internal components with a
  public surface only where the toolchain needs one.

## Managed code rather than libbpf

Two viable architectures exist. Everything else follows from this choice.

**Option A — P/Invoke over libbpf.** Fast to stand up, inherits CO-RE for free. But
it drags in libbpf + libelf + zlib, ties you to a native ABI that churns, breaks
NativeAOT single-file deployment, and surfaces C error codes instead of C# exceptions.

**Option B — Pure managed loader.** Issue `bpf(2)` directly; parse ELF and BTF
yourself; implement CO-RE yourself. This is what [`cilium/ebpf`](https://github.com/cilium/ebpf)
did for Go, and it is a large part of why Go won the eBPF tooling space. Cost: CO-RE
is genuinely hard.

### Decision

**Option B, with Option A retained permanently as a differential-testing oracle.**

The managed loader is the only one the packages have. libbpf stays in the test suite
*forever*, comparing relocated instruction streams instruction for instruction, through
a small C harness and not a second backend of the loader. See [Testing strategy](testing/testing-strategy.md).

## Target user experience

Everything below is in service of this being the entire program:

```csharp
// probe.bpf.c compiles and generates ExecSnoop as a partial class
using var probe = new ExecSnoop();

probe.Config.MinUid = 1000;          // -> .rodata, frozen at load
probe.Load();
using var _ = probe.Programs.HandleExec.Attach(Hooks.Tracepoint.Syscalls.SysEnterExecve);

await foreach (var e in probe.Events.ReadAllAsync(ct))
    Console.WriteLine($"{e.Pid} {e.Comm} {e.Filename}");
```

`ExecSnoop`, `Config`, `Programs.HandleExec`, `Events`, the `Event` struct, and the
`Hooks.*` tree are all generated from BTF. Nothing is stringly-typed. Nothing is
reflected over, so it AOTs.
