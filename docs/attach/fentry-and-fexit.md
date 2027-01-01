# fentry and fexit

- **Loading:** an fentry/fexit program is loaded *for* one kernel function: the
  kernel checks every argument access against that function's BTF prototype.
  So `BpfObject.Load` resolves `SEC("fentry/<function>")` or
  `SEC("fexit/<function>")` against the running kernel's BTF
  (`/sys/kernel/btf/vmlinux`), and loads the program with that function's type
  id. The kernel BTF is parsed at most once per load, and shared with CO-RE.
  `BpfProgram.LoadTracing(type, function, insns)` does the same for
  hand-assembled programs, and `BpfProgram.TracingTarget` says what each
  program was loaded for.
- **In a module:** a function the kernel's BTF has not is looked for in the
  loaded modules' (`/sys/kernel/btf/<module>`), and the program is loaded with
  that module's BTF (`attach_btf_obj_fd`, 5.11); `SEC("fentry/<module>:<function>")`
  names the module, as libbpf does, and `vmlinux:` keeps to the kernel. The same
  holds for `fexit`, `fmod_ret`, `tp_btf` and LSM targets, `LoadTracing` and
  CO-RE: a type the kernel has not is relocated against the modules' own.
  Listing the modules' BTF needs `CAP_SYS_ADMIN`.
- **Attaching:** `BpfProgram.AttachTracing()` attaches it with
  `BPF_RAW_TRACEPOINT_OPEN`, as libbpf does. That works wherever fentry does
  (5.5+), and returns a file descriptor, so the program detaches when the
  process exits. There's no fallback to choose: before 5.5 there's no fentry
  at all.
- **Errors:**
  - Loading on 5.4 fails with `BpfFeatureUnsupportedException`, naming
    `BPF_PROG_TYPE_TRACING` and 5.5.
  - A function missing from the kernel's BTF is refused before loading, with
    its name.
  - A kernel without BTF gets an error naming `CONFIG_DEBUG_INFO_BTF`.

## How it works

- **The target is fixed at load time.** `expected_attach_type` (`BPF_TRACE_FENTRY`
  or `FEXIT`) and `attach_btf_id`, the function's `FUNC` id in the running kernel's
  BTF, go into `BPF_PROG_LOAD`. So `BpfObject.Load` reads them from
  `SEC("fentry/<fn>")` or `SEC("fexit/<fn>")`. The id always comes from the running
  kernel, even when CO-RE resolves against another kernel's BTF; kernel BTF is
  parsed at most once per load and shared with CO-RE.
- **Attaching.** The plan was `BPF_LINK_CREATE` with `BPF_RAW_TRACEPOINT_OPEN` as the
  fallback. As built there is only `BPF_RAW_TRACEPOINT_OPEN` with a null name, as
  libbpf uses: it exists wherever fentry does (5.5+) and returns a link fd (since
  5.7). `BPF_LINK_CREATE` for tracing would only add cookies.
- **No fallback before 5.5.** On a kernel without fentry the load fails with
  "BPF_PROG_TYPE_TRACING, 5.5". The `TRACING` probe ([Kernel feature probes](../loader/kernel-feature-probes.md)) is checked *before* the
  function is looked up in kernel BTF. The first 5.4 CI run showed why: there the
  target may be missing from BTF too (`bpf_fentry_test1` arrived with fentry), and
  "no such function" hid the real cause.
- **Testing.** The kernel's `bpf_fentry_test1` exists for exactly this:
  `BPF_PROG_TEST_RUN` of a tracing program calls it, so tests trigger the traced
  function on demand and count exactly, and the name is the same on every
  architecture.
