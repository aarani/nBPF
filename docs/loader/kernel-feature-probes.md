# Kernel feature probes

Kernels vary enormously. Build a probe module that answers ~25 questions by attempting
a tiny load and checking `errno`, cached per-process:

- ringbuf available?
- `bpf_link` available?
- TCX?
- `kprobe_multi`?
- `BTF_KIND_ENUM64` accepted?
- batch map ops?
- …

Every probe must have either a fallback path **or** a clear
`"your kernel is too old for X, minimum is Y"` error. A probe with neither is a bug.

**Built so far (phase 2):** `KernelFeatures.Running` (behind `IKernelFeatures`)
answers three generic questions, which cover most of the list above as
special cases:
- **Map type.** Create the smallest valid map of that type.
- **Program type.** Load `r0 = 0; exit` as that type.
- **Helper, per program type.** Load `call N; exit` and read the verifier log.
  The arguments are garbage, so the load usually fails; the helper is missing
  only if the verifier refuses it by id ("invalid func", "unknown func", or
  "program of this type cannot use helper", depending on kernel).

EPERM is never read as "unsupported": a probe that can't run says so. Nor is a
request the kernel gave no answer to (`EAGAIN` after the retries, `EINTR`,
`ENOMEM`): the probe throws and caches nothing. And a helper counts as present
only when the load succeeded or the verifier itself refused it, with its reason
in the log. libbpf's `libbpf_probe_bpf_helper` reads any failure whose log does
not name the helper as "supported"; nBPF differs here, because it keeps the
answer for the life of the process.

- **Errors.** Map creation and program load consult the probes only after an
  `EINVAL` or a verifier rejection. They turn it into
  `BpfFeatureUnsupportedException` with the feature's name and the release that
  introduced it, from a small catalog. CO-RE's poison call is excluded, so it
  stays a verifier error.
- **First fallback.** `bpf_probe_read_{kernel,user}[_str]` (5.5) are rewritten
  to `bpf_probe_read[_str]` on kernels that lack them, as libbpf does. This is
  what lets clang output written against current headers load on 5.4.
- **Tracing programs.** `TRACING` needs an attach target even to load, so it's probed
  as libbpf does: an fentry load aimed at BTF id 1, which is never a function. Only a
  kernel that has tracing programs gets far enough to say "attach_btf_id 1 is not a
  function". Their helpers still can't be probed without a real target.
- **BTF features.** Global functions, `FLOAT`, `DECL_TAG`, `TYPE_TAG` and `ENUM64` are
  each probed by loading the smallest BTF that uses it; the fallback is the rewrite of
  [the BTF and BTF.ext parsers](btf-parser.md).
- **LSM and struct_ops.** Probed alike: an LSM load aimed at BTF id 1, and a
  struct_ops load and map creation that name no structure, which a kernel that has
  them answers with `ENOTSUPP`. The attach types newer than their program type
  (fmod_ret, iter, lsm_cgroup) are asked the way fentry is.
- **Batch map operations** (5.6). `LOOKUP_BATCH` is asked of no map, so the probe
  needs no privileges: a kernel with the command answers `EBADF`, one without it
  `EINVAL` (`HasMapBatchOperations`). Which map types have which command is the
  kernel's to say, with `ENOTSUPP`, at the first call (hash maps and arrays 5.6,
  per-CPU arrays and LPM tries 5.13, maps of maps 5.19; arrays have no delete or
  lookup-and-delete, LPM tries no lookup-and-delete). The fallback for both is the
  per-key commands, with the same results ([Maps from the application](maps.md)).
- **Attach features.** `HasAttachFeature` answers for what attaching needs: `bpf_link`
  itself (`BPF_LINK_CREATE` on no program: `EBADF` where the command exists), TCX (a
  link on an interface there is none of: `ENODEV`), `kprobe_multi`, `uprobe_multi` and
  their session forms, netkit (as TCX), a perf-event link's cookie and `xdp.frags`. The attach code asks
  after an `EINVAL`, falls back where the feature is missing and there is another way,
  and otherwise throws `BpfFeatureUnsupportedException` with the release from the
  catalog. An `EINVAL` from a kernel that has TCX is reported as it is.
- **Gaps.** `EXT` needs the same treatment once built. Each probe lands with its consumer, so every probe ships with
  its fallback or error.

- **Feature probes** (`Nbpf.Core.KernelFeatures`) — answers whether the running kernel has a map type, a program type,
  or a helper for a given program type. Each probe creates or loads something tiny, and answers are cached per process.
  A helper counts as missing only when the verifier refuses it by name; kernels have worded that three ways, and all
  three are recognized.

  It counts as there only when the load succeeds or the verifier refuses the program for another reason. A probe the
  kernel gave no answer to (a load that signals interrupted, `ENOMEM`) throws and is not cached. Program loads that
  return `EAGAIN` are retried as libbpf does, up to 5 attempts. The probes feed two things:
  - Clear errors. A map create or program load that fails because something
    is missing throws `BpfFeatureUnsupportedException`, naming the feature and
    the release that introduced it (e.g. `BPF_MAP_TYPE_RINGBUF`, 5.8), instead
    of a bare `EINVAL`.
  - The first fallback. Before 5.5, `bpf_probe_read_kernel`/`_user` and their
    `_str` variants don't exist, so `BpfObject.Load` rewrites calls to them
    into the older `bpf_probe_read`/`bpf_probe_read_str`, as libbpf does. When
    neither exists it throws before loading.

  `BpfLoadOptions.Features` swaps in another set of answers, which is how the fallback is tested: the CO-RE sample loads
  through the real verifier while the loader believes it is on a pre-5.5 kernel. The Linux tests also skip by probed
  feature (`KernelFeatureFact`) rather than failing on kernels that lack it.

  `BPF_PROG_TYPE_TRACING` needs an attach target even to load, so it's probed the way libbpf does: an fentry load aimed
  at BTF id 1, which is never a function. A kernel with tracing programs answers "attach_btf_id 1 is not a function";
  5.4 rejects the program type itself. LSM programs are probed the same way, and struct_ops by the error an unnamed
  structure gets. Helpers of tracing, LSM and struct_ops programs still can't be probed.
