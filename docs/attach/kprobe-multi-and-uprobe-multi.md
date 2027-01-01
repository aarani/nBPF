# Many functions at once: kprobe_multi and uprobe_multi

- **Attaching:** `BpfProgram.AttachKprobeMulti(pattern)` puts a kprobe program on every traceable kernel function that
  matches (`*` and `?`), and `AttachKprobeMulti(functions, cookies)` on the ones listed, each with its own
  `bpf_get_attach_cookie` value (5.15). `AttachKretprobeMulti` is the returns.

  `AttachUprobeMulti(binary, pattern)` and `AttachUprobeMulti(binary, functions, cookies)` do the same for the functions
  of an executable or library, optionally in one process; `AttachUretprobeMulti` is the returns.

  `AttachKprobeMulti()` and `AttachUprobeMulti()` take the functions from libbpf's section names:
  `kprobe.multi/<pattern>`, `kretprobe.multi/<pattern>`, `uprobe.multi/<path>:<pattern>` and
  `uretprobe.multi/<path>:<pattern>`.
- **Mechanism** (`MultiProbeMechanism`): one `kprobe_multi` (5.18, with
  `CONFIG_FPROBE`) or `uprobe_multi` (6.6) link where the kernel has it, and a
  kprobe or uprobe for each function otherwise. The attachment does the same
  either way. A program loaded for a multi link can be attached no other way, so
  forcing `PerProbe` for one is refused.
- **Patterns of kernel functions** are resolved as libbpf resolves them, and
  the link is given addresses, not names: from tracefs's
  `available_filter_functions_addrs` (6.5), or before it the symbols of
  `/proc/kallsyms` whose names `available_filter_functions` lists. The kernel
  does not find every listed name again by name, and one miss would fail a
  broad pattern's whole link. A list of names stays names; so does a pattern
  where the addresses cannot be read (`kptr_restrict`, no tracefs).
- **Loading:** an object's `.multi` programs are loaded for the link where the
  kernel has it; `BpfProgram.LoadKprobeMulti` and `LoadUprobeMulti` do it for
  hand-assembled ones.
- **Sessions:** a `kprobe.session` (6.12) or `uprobe.session` (6.13) program runs on entry to a function and again on its return, from one link:
  attach it with `AttachKprobeMulti` or `AttachUprobeMulti` (`LoadKprobeSession` and `LoadUprobeSession` load hand-assembled ones). Returning 1 on
  entry skips the second run. There is no fallback to a probe per function, also for a program opened from a pin without its section name: the kernel
  says nothing of what it was loaded for, so the loader asks it for a session link on a function and a file that do not exist.

## How it works

- **One attachment, two mechanisms** (`MultiProbeMechanism`). A link where the kernel
  has it (`kprobe_multi` 5.18 with `CONFIG_FPROBE`, `uprobe_multi` 6.6), otherwise a
  kprobe or uprobe for each function; the caller sees the same attachment.
- **Loading decides.** A multi link takes only a program loaded with
  `BPF_TRACE_KPROBE_MULTI` or `BPF_TRACE_UPROBE_MULTI`, and such a program can be put
  on a perf event no more. So the loader sets the attach type for `.multi` sections only
  where the feature probe says the link exists.
- **Patterns** are resolved in user space, a binary's against its ELF symbol tables and kernel functions as libbpf
  resolves them: against tracefs's `available_filter_functions_addrs` (6.5), or before it the symbols of
  `/proc/kallsyms` whose names `available_filter_functions` lists.

  A kprobe_multi link for a pattern is given the addresses, since the kernel does not find every listed name again by
  name (two functions of one name, module symbols) and one miss fails the whole link. A list of names the caller gives
  stays names, and so does a pattern where the addresses are hidden (`kptr_restrict`) or there is no tracefs. The
  per-function fallback uses names too, and a uprobe_multi link file offsets.
- **Sessions** (`kprobe.session`, `uprobe.session`) are one link, never a probe each. A
  program opened from a pin does not say that it is one (neither `bpf_prog_info` nor
  fdinfo has the expected attach type), so the loader asks the kernel for a session
  link on a function or file that does not exist, which only a session program gets
  past the attach type check.
