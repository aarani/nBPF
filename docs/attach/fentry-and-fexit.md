# fentry and fexit

## Loading

An fentry or fexit program is loaded *for* one kernel function, and the kernel checks every argument access against
that function's BTF prototype. `BpfObject.Load` reads the function from `SEC("fentry/<function>")` or
`SEC("fexit/<function>")` and resolves it against the running kernel's BTF (`/sys/kernel/btf/vmlinux`).
`expected_attach_type` (`BPF_TRACE_FENTRY` or `FEXIT`) and `attach_btf_id`, the function's `FUNC` id, go into
`BPF_PROG_LOAD`.

The id always comes from the running kernel, even when CO-RE resolves against another kernel's BTF. The kernel BTF is
parsed at most once per load and shared with CO-RE. `BpfProgram.LoadTracing(type, function, insns)` does the same for
hand-assembled programs, and `BpfProgram.TracingTarget` says what each program was loaded for.

### Functions in modules

A function the kernel's BTF has not is looked for in the loaded modules' (`/sys/kernel/btf/<module>`), and the program
is loaded with that module's BTF (`attach_btf_obj_fd`, 5.11). `SEC("fentry/<module>:<function>")` names the module, as
libbpf does, and `vmlinux:` keeps to the kernel. The same holds for `fexit`, `fmod_ret`, `tp_btf` and LSM targets,
`LoadTracing` and CO-RE: a type the kernel has not is relocated against the modules' own. Listing the modules' BTF needs
`CAP_SYS_ADMIN`.

## Attaching

`BpfProgram.AttachTracing()` uses `BPF_RAW_TRACEPOINT_OPEN` with a null name, as libbpf does. It exists wherever fentry
does (5.5+) and returns a link fd (since 5.7), so the program detaches when the process exits. The plan had
`BPF_LINK_CREATE` first; it would only add cookies for tracing, so it is not built.

## Errors

There is no fallback: before 5.5 there is no fentry at all.

- Loading on 5.4 fails with `BpfFeatureUnsupportedException`, naming `BPF_PROG_TYPE_TRACING` and 5.5. The
  [TRACING probe](../loader/kernel-feature-probes.md) is checked *before* the function is looked up in the kernel BTF,
  since there the target may be missing from BTF too and "no such function" would hide the real cause.
- A function missing from the kernel's BTF is refused before loading, with its name.
- A kernel without BTF gets an error naming `CONFIG_DEBUG_INFO_BTF`.
