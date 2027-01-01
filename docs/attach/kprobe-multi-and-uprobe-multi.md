# Many functions at once: kprobe_multi and uprobe_multi

## Attaching

- `BpfProgram.AttachKprobeMulti(pattern)` puts a kprobe program on every traceable kernel function that matches
  (`*` and `?`). `AttachKprobeMulti(functions, cookies)` takes the ones listed, each with its own
  `bpf_get_attach_cookie` value (5.15). `AttachKretprobeMulti` is the returns.
- `AttachUprobeMulti(binary, pattern)` and `AttachUprobeMulti(binary, functions, cookies)` do the same for the functions
  of an executable or library, optionally in one process; `AttachUretprobeMulti` is the returns.
- `AttachKprobeMulti()` and `AttachUprobeMulti()` take the functions from libbpf's section names:
  `kprobe.multi/<pattern>`, `kretprobe.multi/<pattern>`, `uprobe.multi/<path>:<pattern>` and
  `uretprobe.multi/<path>:<pattern>`.

## One attachment, two mechanisms

`MultiProbeMechanism` is one `kprobe_multi` (5.18, with `CONFIG_FPROBE`) or `uprobe_multi` (6.6) link where the kernel
has it, and a kprobe or uprobe for each function otherwise. The caller sees the same attachment either way.

Loading decides which is possible. A multi link takes only a program loaded with `BPF_TRACE_KPROBE_MULTI` or
`BPF_TRACE_UPROBE_MULTI`, and such a program can be put on a perf event no more: forcing `PerProbe` for one is refused.
So the loader sets the attach type for an object's `.multi` sections only where the feature probe says the link exists.
`BpfProgram.LoadKprobeMulti` and `LoadUprobeMulti` load hand-assembled ones.

## Patterns

Patterns are resolved in user space, as libbpf resolves them: a binary's against its ELF symbol tables, and kernel
functions against tracefs's `available_filter_functions_addrs` (6.5), or before it the symbols of `/proc/kallsyms`
whose names `available_filter_functions` lists.

A kprobe_multi link for a pattern is given addresses, not names: the kernel does not find every listed name again by
name (two functions of one name, module symbols), and one miss would fail the whole link. A list of names the caller
gives stays names, and so does a pattern where the addresses cannot be read (`kptr_restrict`, no tracefs). The
per-function fallback uses names too, and a uprobe_multi link file offsets.

## Sessions

A `kprobe.session` (6.12) or `uprobe.session` (6.13) program runs on entry to a function and again on its return, from
one link: attach it with `AttachKprobeMulti` or `AttachUprobeMulti` (`LoadKprobeSession` and `LoadUprobeSession` load
hand-assembled ones). Returning 1 on entry skips the second run.

A session is one link, never a probe each: there is no fallback, also for a program opened from a pin without its
section name. Such a program does not say that it is a session program (neither `bpf_prog_info` nor fdinfo has the
expected attach type), so the loader asks the kernel for a session link on a function or file that does not exist,
which only a session program gets past the attach type check.
