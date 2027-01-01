# Tracepoints, kprobes and uprobes

## Tracepoints

- **Attaching:** `BpfProgram.AttachTracepoint()` takes the tracepoint from the
  program's `SEC()` name, as libbpf's auto-attach does:
  `SEC("tracepoint/syscalls/sys_enter_execve")` or `SEC("tp/sched/sched_switch")`.
  `AttachTracepoint(category, name)` names it explicitly, e.g. for hand-assembled
  programs. `BpfProgram.SectionName` holds the `SEC()` name for programs loaded
  from an object.

- **tracefs:** nBPF reads tracefs (`/sys/kernel/tracing`, or
  `/sys/kernel/debug/tracing`) but never mounts it. Containers usually start
  without it, and attaching then fails with the `mount` command to run.

## Kprobes

- **Attaching:** `BpfProgram.AttachKprobe()` takes the probe from the `SEC()`
  name, as libbpf does:
  - `SEC("kprobe/do_sys_openat2")` probes the function's entry
  - `SEC("kprobe/do_sys_openat2+0x10")` probes an offset into it
  - `SEC("kretprobe/do_sys_openat2")` probes its return

  `AttachKprobe(function, offset)` and `AttachKretprobe(function)` name one
  explicitly.

- **Errors:** an unknown, inlined or blacklisted function is refused by the
  kernel. The error names the function and points at
  `available_filter_functions`.

## Uprobes

- **Attaching:** `BpfProgram.AttachUprobe(binary, function)` probes a function
  in an executable or shared library, optionally at an offset into it.
  `AttachUretprobe(binary, function)` probes its return, and
  `AttachUprobeAtOffset` takes a raw file offset for binaries without symbols.
  `AttachUprobe()` takes the probe from libbpf's section names:
  `uprobe/<path>:<function>[+<offset>]` or `uretprobe/<path>:<function>`. Plain
  `SEC("uprobe")` and `SEC("uretprobe")` load too, for programs attached by
  hand.
- **Which file:** a binary without a slash (`uprobe/libc.so.6:malloc`) is searched for as libbpf does, in
  `LD_LIBRARY_PATH` and the library directories for a shared library and in `PATH` for a program; the same for USDT.
- **Which processes:** a probe fires in every process that maps the binary,
  unless `processId` limits it to one.
- **Under the hood:** it's the kprobe route with the uprobe perf PMU (4.17+): the binary's path and a file offset
  instead of a function name. The function is found by nBPF's own small ELF symbol resolver. It reads `.dynsym`, then
  `.symtab` for what isn't exported, and computes `st_value − sh_addr + sh_offset`, as libbpf does.

  A bare name picks the default symbol version over compat ones, then global over weak over local, and is refused if
  that leaves two addresses; `function@VERSION` selects a version. It reads only the headers, symbol and version tables,
  not the whole file. IFUNCs are refused with an explanation, since the symbol is the resolver, not the code that runs.

  What the binary says of sizes and indices (sections, symbols, USDT notes) is checked against the file before it is
  used, so a damaged or crafted one is an `InvalidDataException`, not a huge allocation.
- **Lifetime:** the probe disappears with the process, like a kprobe.

## How they work

- **The event.** The tracepoint id comes from tracefs
  (`events/<category>/<name>/id`, under `/sys/kernel/tracing` or
  `/sys/kernel/debug/tracing`). nBPF reads tracefs but never mounts it. A perf event
  is opened on it with pid -1 and cpu 0, as libbpf does: for a BPF tracepoint, that
  one event runs the program on every CPU.
- **Mechanism.** The program goes on the event through a `BPF_PERF_EVENT` link
  where it exists (5.15+); `Auto` falls back to `PERF_EVENT_IOC_SET_BPF` plus
  `ENABLE` on `EINVAL`. Unlike XDP, both are owned by file descriptors, so either
  way the program detaches when the process exits.
- **The section name picks the tracepoint.** `AttachTracepoint()` reads it from
  `SEC("tracepoint/<category>/<name>")` (or `tp/`), as libbpf's auto-attach does,
  so `BpfProgram` keeps its section name.
- **kprobes share all of this.** Only how the event is opened differs: through the
  kprobe perf PMU (4.17+), with `config1` pointing at the function name, `config2`
  holding the offset, and the PMU's `retprobe` format bit set for a kretprobe. That
  needs the 72-byte `perf_event_attr` (`PERF_ATTR_SIZE_VER1`). The legacy route of
  writing probes into tracefs's `kprobe_events` is not built: every kernel nBPF
  targets has the PMU, and PMU probes vanish with their fd instead of outliving a
  crashed process.
- **So do uprobes,** through the uprobe PMU, with `config1` pointing at the binary's
  path and `config2` holding a file offset. A function name becomes that offset
  through a small ELF symbol resolver in Nbpf.Core (`st_value − sh_addr + sh_offset`
  from `.symtab`, else `.dynsym`), as libbpf computes it. Nbpf.Elf stays a BPF-object
  reader. An optional process id limits the probe to one process (perf's pid, with
  cpu -1).
- **Which file.** For uprobes and USDT probes alike, from a section or from a call, a binary named without a slash is
  searched for as libbpf searches (`LD_LIBRARY_PATH` and the library directories for `*.so` and `*.so.*`, else `PATH`,
  `/usr/bin` and `/usr/sbin`), not looked up in the current directory.
- **Testing in containers.** Tests can't filter on the caller's thread id:
  `bpf_get_current_pid_tgid()` reports root-namespace ids, the test sees its
  container's, and the namespace-aware helper is 5.7+. They filter on a syscall
  argument instead. Each test class that counts system-wide calls uses its own
  magic value, because xunit runs the classes in parallel.
