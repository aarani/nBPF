# The bpf(2) syscall layer

Namespace: `Nbpf.Core.Native`.

`[LibraryImport]`-generated `syscall(long nr, int cmd, void* attr, uint size)`.
`__NR_bpf` is **321** on x86-64, **280** on aarch64/riscv64, **386** on arm — a small
arch table, not a compile-time constant.

**Do not** model `bpf_attr` as one giant explicit-layout union. Define one blittable
struct per command and pass `sizeof`. The kernel uses the size argument for version
negotiation and requires trailing bytes to be zero, so per-command structs are both
cleaner and forward-compatible.

Wrap every fd in a `SafeHandle` subclass: `BpfMapHandle`, `BpfProgHandle`,
`BpfLinkHandle`.

Map `errno` to typed exceptions with actionable messages:

| errno | Exception | Message should say |
|---|---|---|
| `EPERM` | `BpfPermissionException` | `setcap cap_bpf,cap_perfmon,cap_net_admin+ep` |
| `EACCES` | `BpfVerifierException` | the source line (via `line_info`) and why, then the full verifier log |
| `E2BIG` | `BpfProgramTooLargeException` | instruction count vs. limit |
| `ENOTSUPP` / `EINVAL` on load | `BpfFeatureUnsupportedException` | which feature, minimum kernel |
| `EAGAIN` on load, after the retries | `BpfException` | signals interrupted every attempt |

A load from an object that the verifier refused (`EACCES`, `E2BIG`, or a missing helper) begins its message with the
source line and the reason explained, the same as [`nbpf-compiler verify` reports](../compiler/verifier-messages.md).

The verifier gives up with `EAGAIN` while a signal is pending on the loading thread, and a .NET process gets
signals from its own runtime. So `BPF_PROG_LOAD` is made up to 5 times, libbpf's `PROG_LOAD_ATTEMPTS`; like
libbpf, no other command is retried.

Consider `[SuppressGCTransition]` for `MAP_LOOKUP_ELEM` / `MAP_UPDATE_ELEM` **only** —
they are sub-microsecond and non-blocking. Everything else keeps the normal transition.
Measure before committing.
