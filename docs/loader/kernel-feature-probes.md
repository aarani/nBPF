# Kernel feature probes

Kernels vary enormously. `Nbpf.Core.KernelFeatures` (behind `IKernelFeatures`; `KernelFeatures.Running`) answers what
the running one has by creating or loading something tiny and checking `errno`, cached per process.

**Every probe has either a fallback path or a clear `"your kernel is too old for X, minimum is Y"` error. A probe with
neither is a bug.** Each probe lands with its consumer.

## The three generic questions

- **Map type.** Create the smallest valid map of that type.
- **Program type.** Load `r0 = 0; exit` as that type.
- **Helper, per program type.** Load `call N; exit` and read the verifier log. The arguments are garbage, so the load
  usually fails. The helper is missing only if the verifier refuses it by name, which kernels have worded three ways
  ("invalid func", "unknown func", "program of this type cannot use helper"), and all three are recognized. It is there
  only when the load succeeds or the verifier refuses the program for another reason, with that reason in the log.

libbpf's `libbpf_probe_bpf_helper` reads any failure whose log does not name the helper as "supported"; nBPF differs,
because it keeps the answer for the life of the process.

## No answer is not "no"

`EPERM` is never read as "unsupported": a probe that cannot run says so. Nor is a request the kernel gave no answer to
(`EAGAIN` after the retries, `EINTR`, `ENOMEM`): the probe throws and caches nothing. Program loads that return `EAGAIN`
are retried as libbpf does, up to 5 attempts.

## Program types that need a target

- `BPF_PROG_TYPE_TRACING` needs an attach target even to load, so it is probed as libbpf does: an fentry load aimed at
  BTF id 1, which is never a function. Only a kernel with tracing programs gets far enough to answer "attach_btf_id 1 is
  not a function"; 5.4 rejects the program type itself.
- **LSM and struct_ops** are probed alike: an LSM load aimed at BTF id 1, and a struct_ops load and map creation that
  name no structure, which a kernel that has them answers with `ENOTSUPP`. The attach types newer than their program
  type (fmod_ret, iter, lsm_cgroup) are asked the way fentry is.

Helpers of tracing, LSM and struct_ops programs cannot be probed without a real target.

## Other probes

- **BTF features.** Global functions, `FLOAT`, `DECL_TAG`, `TYPE_TAG` and `ENUM64` are each probed by loading the
  smallest BTF that uses it; the fallback is the [rewrite for older kernels](object-loading.md#the-objects-btf-in-the-kernel).
- **Batch map operations** (5.6). `LOOKUP_BATCH` is asked of no map, so the probe needs no privileges: a kernel with the
  command answers `EBADF`, one without it `EINVAL` (`HasMapBatchOperations`). Which map types have which command is the
  kernel's to say, with `ENOTSUPP`, at the first call (hash maps and arrays 5.6, per-CPU arrays and LPM tries 5.13, maps
  of maps 5.19; arrays have no delete or lookup-and-delete, LPM tries no lookup-and-delete). The fallback is the
  [per-key commands](maps.md#batch-operations).
- **Attach features.** `HasAttachFeature` answers for what attaching needs: `bpf_link` itself (`BPF_LINK_CREATE` on no
  program: `EBADF` where the command exists), TCX (a link on an interface there is none of: `ENODEV`), `kprobe_multi`,
  `uprobe_multi` and their session forms, netkit (as TCX), a perf-event link's cookie and `xdp.frags`. The attach code
  asks after an `EINVAL`, falls back where the feature is missing and there is another way, and otherwise throws. An
  `EINVAL` from a kernel that has TCX is reported as it is.

`EXT` programs need the same treatment once built.

## What the answers are used for

- **Clear errors.** A map creation or program load consults the probes only after an `EINVAL` or a verifier rejection,
  and turns it into `BpfFeatureUnsupportedException` with the feature's name and the release that introduced it (e.g.
  `BPF_MAP_TYPE_RINGBUF`, 5.8), from a small catalog. CO-RE's poison call is excluded, so it stays a verifier error.
- **Helper fallbacks.** Before 5.5 `bpf_probe_read_{kernel,user}[_str]` do not exist, so `BpfObject.Load` rewrites calls
  to them into `bpf_probe_read` and `bpf_probe_read_str`, as libbpf does; where neither exists it throws before loading. This is what lets
  clang output written against current headers load on 5.4.

## Telling the application

Every fallback the loader takes is reported to `BpfLoadOptions.OnFallback` as a `BpfFallback` (a kind, the program or map,
and a sentence): at load (a helper rewritten, BTF rewritten or refused, globals not mapped, a multi-probe program loaded
as a kprobe), at attach (netlink, `BPF_PROG_ATTACH`, a perf ioctl, a probe per function), at replace and detach, and when
a map's batch operations go one key at a time. It is a delegate, so that the loader depends on no logging library; the
[hosting package](../hosting.md) logs what it is told.

## Testing the fallbacks

`BpfLoadOptions.Features` swaps in another set of answers: the CO-RE sample loads through the real verifier while the
loader believes it is on a pre-5.5 kernel. The Linux tests also skip by probed feature (`KernelFeatureFact`) rather than
failing on kernels that lack it.
