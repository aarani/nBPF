# Tracepoints, kprobes and uprobes

All three go on a perf event, so they share the mechanism: a `BPF_PERF_EVENT` link where it exists (5.15+), else
`PERF_EVENT_IOC_SET_BPF` plus `PERF_EVENT_IOC_ENABLE` (`Auto` falls back on `EINVAL`).
`PerfEventAttachMechanism` (`Auto`, `Link`, `Ioctl`) forces one. Both are owned by file descriptors, so, unlike netlink
XDP, the program detaches when the process exits, even by crashing. Disposing the attachment detaches it sooner.

## Tracepoints

`BpfProgram.AttachTracepoint()` takes the tracepoint from the program's `SEC()` name, as libbpf's auto-attach does:
`SEC("tracepoint/<category>/<name>")` or `SEC("tp/<category>/<name>")`, such as
`tracepoint/syscalls/sys_enter_execve` or `tp/sched/sched_switch`. `AttachTracepoint(category, name)` names it
explicitly, for hand-assembled programs. `BpfProgram.SectionName` holds the `SEC()` name of a program loaded from an
object. The result is a `TracepointAttachment`.

The tracepoint's id comes from tracefs (`events/<category>/<name>/id`, under `/sys/kernel/tracing` or
`/sys/kernel/debug/tracing`). nBPF reads tracefs but never mounts it: containers usually start without it, and attaching
then fails with the `mount` command to run. A perf event is opened on the id with `perf_event_open`, with pid -1 and
cpu 0, as libbpf does: for a BPF tracepoint, that one event runs the program on every CPU.

## Kprobes

`BpfProgram.AttachKprobe()` takes the probe from the `SEC()` name, as libbpf does:

- `SEC("kprobe/do_sys_openat2")` probes the function's entry
- `SEC("kprobe/do_sys_openat2+0x10")` probes an offset into it
- `SEC("kretprobe/do_sys_openat2")` probes its return

`AttachKprobe(function, offset)` and `AttachKretprobe(function)` name one explicitly. An unknown, inlined or
blacklisted function is refused by the kernel; the error names the function and points at `available_filter_functions`.

The probe is created through the kernel's kprobe perf PMU (4.17+, its type read from
`/sys/bus/event_source/devices/kprobe`), with `config1` pointing at the function name, `config2` holding the offset,
and the PMU's `retprobe` format bit set for a kretprobe. That needs the 72-byte `perf_event_attr`
(`PERF_ATTR_SIZE_VER1`), and no tracefs. The legacy route of writing probes into tracefs's `kprobe_events` is not
built: every kernel nBPF targets has the PMU, and a PMU probe exists only as long as its perf event instead of
outliving a crashed process.

## Uprobes

`BpfProgram.AttachUprobe(binary, function)` probes a function in an executable or shared library, optionally at an
offset into it. `AttachUretprobe(binary, function)` probes its return, and `AttachUprobeAtOffset` takes a raw file
offset for binaries without symbols. `AttachUprobe()` takes the probe from libbpf's section names:
`uprobe/<path>:<function>[+<offset>]` or `uretprobe/<path>:<function>`. Plain `SEC("uprobe")` and `SEC("uretprobe")`
load too, for programs attached by hand.

A probe fires in every process that maps the binary, unless `processId` limits it to one (perf's pid, with cpu -1).
It disappears with the process that attached it.

### Which file

For uprobes and USDT probes alike, from a section or from a call, a binary named without a slash
(`uprobe/libc.so.6:malloc`) is searched for as libbpf searches, not looked up in the current directory: a shared
library (`*.so`, `*.so.*`) in `LD_LIBRARY_PATH` and the library directories, a program in `PATH`, `/usr/bin` and
`/usr/sbin`.

### How a function is found

It is the kprobe route with the uprobe perf PMU (4.17+): `config1` points at the binary's path and `config2` holds a
file offset instead of a function name. nBPF's own small ELF symbol resolver, in Nbpf.Core, finds the offset as libbpf
does: `.dynsym`, then `.symtab` for what is not exported, and `st_value − sh_addr + sh_offset`. Nbpf.Elf stays a reader
of BPF objects only.

A bare name picks the default symbol version over compat ones, then global over weak over local, and is refused if that
leaves two addresses; `function@VERSION` selects a version. IFUNCs are refused with an explanation, since the symbol is
the resolver, not the code that runs.

The resolver reads only the headers, symbol and version tables, not the whole file. What the binary says of sizes and
indices (sections, symbols, USDT notes) is checked against the file before it is used, so a damaged or crafted one is
an `InvalidDataException`, not a huge allocation.
