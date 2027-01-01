# Helpers

## The helper table

- **The data, and where each part comes from.** `eng/gen-helpers.cs` (a .NET 10 file-based app, `dotnet run
  eng/gen-helpers.cs`) generates the table of all 211 helpers through Linux 6.18: each one's id, name and the **first
  release whose `bpf.h` lists it** in `src/Nbpf.Core/Verifier/KernelHelpers.g.cs` (the loader needs them to
  [explain a refusal](verifier-messages.md)), and its C prototype in `src/Nbpf.Compiler/Helpers/HelperTable.g.cs`,
  which builds on the former.

  `eng/fetch-uapi.sh` downloads that header at every release from 3.19 to 6.18 (61 files, 9 MB, from git.kernel.org into
  the git-ignored `artifacts/kernel-uapi`; the tags are not verified against any hash).

  The ids and names are read from `enum bpf_func_id`, which has three shapes over those years (a plain enum, a
  `FN(name)` macro, `FN(name, id)`); the generator fails if a name changes id, if a release loses a helper, or if an id
  is missing. Prototypes are the doc comments of the 6.18 header.

  This replaces "from kernel BTF and `bpf_helper_defs.h`": the header is the source of the helper list, and neither the
  pinned BTF fixtures (minimized, no `bpf_func_id` enum) nor libbpf's `bpf_helper_defs.h` (the copy in the Go module
  cache stops at helper 180, and carries no versions) could give the versions.
- **Which program types may call a helper is not in any header.** It is kernel code (`*_func_proto`), so it is measured:
  `eng/gen-helper-probes.sh` loads a program that only calls each helper as each program type, through the loader's own
  `KernelFeatures.HasHelper`, and records the ids that load into `eng/helper-probes/<release>.txt`.

  A load the verifier gave no verdict on (interrupted by signals, out of memory) stops the measurement with an error
  instead of being recorded as either answer. The generator folds those into `MeasuredKernels.g.cs`, in `Nbpf.Core` too.

  Where the hooks of a type may call different helpers (`cgroup_sockopt`: only setsockopt may set options;
  `cgroup_sock_addr`: only connect may bind), the type's line is one hook (getsockopt, connect4) and every other hook
  has a line of its own (`CgroupSockopt/setsockopt`).

  A hook a recording has no line for (the one of 6.8.12 is from before the hooks were measured apart) is not measured
  there, and the compiler refuses nothing on it: what another hook may call says nothing of it. Recorded: **5.15.227,
  6.8.12, 6.18.64, 7.3.11 and 7.4**, as a process with every capability (an unprivileged one is refused more).

  XDP may call 58 helpers on 5.15 and 87 on 6.8 (5.15 has no `bpf_get_current_cgroup_id` or
  `bpf_get_current_ancestor_cgroup_id` for it). They differ in ways that matter: XDP may call `bpf_get_current_pid_tgid` on 6.18 but not on 6.8,
  `bpf_ktime_get_coarse_ns` is refused to tracepoint and kprobe programs on both, `bpf_redirect_peer` to XDP on both.
  Tracing programs (fentry, fexit) cannot be probed, since loading one needs a real attach target, so only their release
  is checked.
- **The kernel the object targets** is an input: `CompilerOptions.TargetKernel`, `--target-kernel <x.y>` on `ir`,
  `asm` and `obj`, default **5.15**. `HelperChecker` runs after the IR is built, for every program and
  everything it calls, at the C# line of the call:
  - **NBPF5001**: the helper was added after the target. The message names the release.
  - **NBPF5002**: every measured kernel at or below the target refuses this program type the helper. Also what the verifier of the target refuses and an
    older one took (below).
  - **NBPF5003**: refused on the measured kernel at or below the target and allowed on a newer one: it names that
    release.
  - **NBPF5004** (a warning): the helper is given a structure's size, as a constant, that is larger than the structure
    was on the target kernel. That kernel loads the program and the helper returns an error when it runs:
    `bpf_tunnel_key` is 44 bytes from Linux 5.19 and at most 28 before, and the plain overload passes the whole type.
    The message names the constant for the older size.

    It is a warning since a program may try the larger size and fall back to the older one; a size the compiler does not
    see is left alone. The sizes are generated (`HelperStructureSizes.g.cs`), so a structure that grows in a later
    header is warned about after the generator has run. MSBuild treats it as it does any warning: `NoWarn` silences it,
    `MSBuildTreatWarningsAsErrors` makes it an error.
  - **NBPF5005** (a warning): the program does what the verifier of a release newer than the target refuses, so it loads on the target and not there.

  Where no measured kernel is at or below the target, **the compiler makes no claim about program types** and allows the
  call: a wrong error blocks a valid program, while the verifier is the last line of defense for a missed one. 5.15 is
  measured now, so that is only a target below 5.15.

  A measured kernel speaks only for a helper it already had: one older than the helper says nothing about which program
  types may call it, and the rule looks for the first kernel above the target that allows the helper, not just the next
  one up (both faults were found when the 5.15 data arrived). `--no-helper-check` (`NbpfCheckHelpers` in MSBuild) hands
  the decision to the verifier.

  **A target kernel is a floor**: the object is to load on that release and on every one after it. The rules above say what a release does not have yet; a
  verifier also stops taking things. Each of those is a line of a table in `HelperChecker` (`Removals`): the release, the kinds of program that lose it, the
  instructions that do it and what to do instead. For a target of that release or newer it is an error; for an older one it is the warning NBPF5005, at the
  same C# line. The table has two lines, both of the verifier's `may_update_sockmap`, and both an error as NBPF5002:
  - From Linux 7.3, XDP, tc, socket filter and flow dissector programs cannot `Delete` from a `SockMap` or `SockHash`.
  - From Linux 7.4, neither can an iterator on anything but `sockmap`.
  `sockops`, `sk_lookup` and `sk_reuseport` programs still can, as can an iterator on `sockmap` and the host.

  `--no-helper-check` turns these off too. The compiler cannot see that a delete is never reached: one behind a constant the host sets only for
  older kernels is warned about too.

- **`Bpf.*` stubs** are generated too (`src/Nbpf.Kernel/Bpf.g.cs`) for the helpers whose arguments and result
  are integers: 20 of 211, among them `KtimeGetNs`, `GetPrandomU32`, `GetSmpProcessorId`, `GetCurrentPidTgid`,
  `Redirect`, `Jiffies64`, `GetCurrentAncestorCgroupId`, `KtimeGetBootNs` and `KtimeGetCoarseNs`. A call lowers
  generically (arguments in R1 up, result from R0); a 32-bit result is never trusted above its low half.
- **How it is checked.** The table: ids dense, release order monotone, 18 helpers the loader's hand-written catalog
  already dated agree with it, every stub matches its prototype, every integer-only helper has a stub, and the
  checked-in probe files equal the generated table.

  **Against kernels:** no helper loads on a kernel older than the release the headers give it (`HelperProbeTests`, run
  on 6.8.12 and 6.18.64: no counterexample in about 3,400 probes each), and the recorded probe file still describes the
  running kernel.

  The decisions have unit tests on the real data and on synthetic data, and the diagnostics have negative fixtures
  (`HelperUse` at target 6.8, `HelperTooNew` at the default). The backend is tested on the interpreter with modelled
  helpers, and a `HelperCalls` fixture runs in the kernel.

  Mutations that make a test fail: the wrong id in the call, the release comparison flipped, a helper dated after the
  kernel that has it, a probe table that differs from its file.
- **Not done, and why.**
  - **Helpers with pointers.** 161 of 211 helpers take a map, a buffer or a kernel object. They have their C# forms now ("Helpers that take more than integers", below;
    kfuncs have their own section after it).
  - **License gating.** Some helpers need a GPL-licensed program; the headers do not say which. The verifier
    reports it.
  - **5.4 program-type data.** Nothing older than 5.15 is measured; the loader's 5.4 floor is below the compiler's.

## Helpers that take more than integers

`eng/gen-helpers.cs` accounts for all 211 helpers: a `Bpf.*` stub, a `Vmlinux.*` one in `Nbpf.Kernel.Types` for those
that take or give kernel structures, or a member of the maps (`ForEach`, `LookupOnCpu`, `InitTimer`, `SetTimerCallback`,
`RingBuffer.Query`, the socket maps' `Redirect` and `Update`, `ReusePortSockArray.Select`, ...). It also writes the UAPI
structures the maps' members take and give (`MapStructs.g.cs`). It fails on a helper it cannot account for.
Structures some helpers take (`bpf_fib_lookup`, a tunnel key, a socket tuple) are generated into `Nbpf.Kernel.Structs`,
with an overload that takes the size for a kernel that had a shorter one.

- **What fills each register** is on the stub: `[HelperStub("probe_read", "0,s0,1")]` is the first C# argument, the size
  of what it refers to, then the second. A buffer and its size are so one `ref T` or `in T`, sized by its type. The
  compiler lowers every such stub the same way. Argument roles come from the prototypes, with a small table in the
  generator where the header only says `void *`.

  A buffer that is one of the kernel's structures has a second stub with a `size` of the program's choosing
  (`"0,1,c2,3"`: `c` is the argument as it is, refused when it is a constant beyond what the buffer's type holds).
- **A helper overloaded by program type** (`bpf_sk_assign`, `bpf_get_socket_cookie`) has a prototype in the header for
  each form, and each has its stub, told apart by the context or the socket it takes.

  What one form says of an argument is that form's alone: the `SkAssignFlags` of `linux/bpf.h` are the `sk_lookup`
  form's (the tc form's `flags` must be zero, and is a `ulong`), and only the `sk_lookup` form takes a null socket (`o`
  in `"0,o1,2"`): `default`, which gives up the selection made before.

  A socket that only may be null is checked first, as for every helper: up to Linux 7.0 the verifier takes what a
  sockmap lookup gave as a socket only after the check (7.3 takes it unchecked), and 5.15 takes no maybe-null socket at
  all. That program gets its socket from a `SockMap` or `SockHash`: `var sk = listeners.Lookup(0); if (!sk.IsNull) {
  Bpf.SkAssign(ctx, sk, default); Bpf.SkRelease(sk); }`.
- **Kernel pointers** are `KPtr<T>`; stubs that name kernel structures are in `Nbpf.Kernel.Types` (`Vmlinux.*`). The socket helpers give `BpfSocket` and
  `BpfTcpSocket`, the UAPI's structures, checked for null like a map value and then read with plain loads. A `ref struct` of the program's may keep them in fields.
- **Strings** are literals only, kept in `.rodata` (`__str<n>`, which the generated host classes leave out): `TracePrintk`,
  `Snprintf`, `SnprintfBtf`, `Strncmp`.
- **Callbacks** are static methods named where a delegate with `[BpfCallback]` is wanted (`Bpf.Loop`, a map's `ForEach` and `SetTimerCallback`, `Vmlinux.FindVma`).
  The C# compiler's delegate cache is taken out of the IL; the method is compiled as a function, and its address is a `BPF_PSEUDO_FUNC` `ld_imm64` that the
  loader points at the appended function. The kernel wants the object's function info for that, so it needs the BTF (#42).
- **Spin locks and timers** are `BpfSpinLock` and `BpfTimer` fields of a map value, written to the BTF under the kernel's names.
- **Sleepable programs** (`[Fentry(..., Sleepable = true)]`, `fentry.s`) may call `CopyFromUser`. The kernel lets an fentry program sleep on a function that
  error injection allows (system calls, on a kernel built with it); from Linux 7.1, system calls need no error injection.
- **One kind of program's helpers** take its context or kernel types: socket options (sockops and socket address programs
  give their context, a `cgroup/setsockopt` program the context's socket, `ctx.Sk`), `bind` and `sysctl` for cgroup
  programs, header options and callback flags for sockops, the sk_msg, lightweight tunnel, SRv6 and infrared ones, branch
  records for perf events, the sequence file of iterators, `SysBpf`, BTF and symbol lookups for syscall programs, `bprm`
  flags and IMA digests for LSM programs and `TcpSendAck` for a congestion control. Dynptrs are among the rest.

Each kind is loaded and run on real kernels (`KernelHelperTests`, `KernelProgramHelperTests`,
`KernelProgramMapHelperTests`, `KernelSegmentRoutingTests`, `KernelTracingProgramTests`; `SkAssign` steering TCP and UDP
flows to a proxy's sockets from tc, and an `sk_lookup` program selecting a listener, in `KernelSkAssignTests`; reading
branch records that are there needs a CPU that keeps them, which the CI guests have not).The tunnel key helpers are run through VXLAN devices in external mode between two network namespaces, over IPv4 and IPv6
(`KernelTunnelKeyTests`).

One kernel bug to know of: `Bpf.SysctlSetNewValue` returns success and the value written is applied instead on Linux
5.18 to 7.1 unless the kernel has commit `2566c3b24219` ("bpf: Restore sysctl new-value from 1 to 0"); it is in 7.2 and
in the 6.1.178, 6.6.145, 6.12.96, 6.18.39 and 7.1.4 stable releases, and distribution kernels may or may not carry it.

## Flags, modes and constants

- The flags, modes and levels of the helpers are typed enums, generated by `eng/gen-helpers.cs` from the enums of `bpf.h`:
  the header puts each under a comment that names its helpers (`linux/seg6_local.h` and `linux/lirc.h` for the SRv6
  actions and infrared protocols, `linux/if_link.h` for netkit's) (`BPF_FUNC_skb_store_bytes flags.`), which ties it to the
  `flags`, `mode` or `level` parameter of those helpers (`Bpf.Redirect(ifindex, RedirectFlags.Ingress)`,
  `Bpf.SkbAdjustRoom(ctx, 0, AdjRoomMode.Net, SkbAdjustRoomFlags.FixedGso)`), whichever release named them. Members are
  PascalCase without their shared prefix and say the release that added them; each carries
  `[KernelConstant("BPF_F_INGRESS")]`, and a test checks every value against the pinned kernel's BTF. The release of a
  constant is the first header that defines its name, as a macro or as an enum member.
- The C# map methods take them: `Update(key, in value, MapUpdateFlags.NoExist)` (`BPF_ANY`, `BPF_NOEXIST`, `BPF_EXIST`,
  `BPF_F_LOCK`, from the comment on `BPF_MAP_UPDATE_ELEM`) and `RingBuffer.Output`, `Submit` and `Discard` with `RingbufFlags` (`NoWakeup`, `ForceWakeup`); tested in
  the kernel. The loader's own `Nbpf.Core.Native.MapUpdateFlags` is separate and written by hand.
- `XdpAction` is generated from `enum xdp_action` (`KernelConstants.g.cs`), and so are the map creation flags,
  `MapCreateFlags` (the enum under `flags for BPF_MAP_CREATE command`): `[MapFlags(MapCreateFlags.NoPrealloc)]` is written as the `map_flags` of the map's definition (a trie
  always has `NoPrealloc`), `BpfObjectMap.Flags` says what the host's map has, and a combination the kernel does not allow
  for the map's type refuses the object when it is loaded.
- `TcAction` is generated from the `TC_ACT_*` macros of `linux/pkt_cls.h`; its values are macros, so the BTF test cannot
  check them.
- Parameters whose values no comment ties to the helper are listed in the generator (`SockOpsCbFlags`, `LwtEncapMode`,
  `LoadHdrOptFlags`, `Seg6LocalAction`, `RcProtocol`, `FibLookupFlags`); what `Bpf.FibLookup` answers is
  `FibLookupResult`.
- The levels and options of the socket option helpers are constants rather than enums (`SockOptLevel`, `SocketOption`,
  `TcpSocketOption`, `IpSocketOption`, `Ipv6SocketOption`), like `IpProto`: the helpers take any number, and
  `SockoptContext.Level` and `Optname` compare with them without a cast.

An enum a helper has no stub for is generated only once there is one.
