# USDT probes

## Attaching

`BpfProgram.AttachUsdt(binary, provider, name)` attaches a kprobe-type program to every place the probe is compiled
into an executable or shared library, in every process or in one, with a cookie of the program's own. `AttachUsdt()`
takes the probe from the section name, `usdt/<path>:<provider>:<name>`. Both take the process id, then the cookie, then
the mechanism. A `uprobe_multi` link is used where the program was loaded for one, and uprobes otherwise. How a binary
named without a slash is found: [which file](tracepoints-kprobes-uprobes.md#which-file).

## What the loader does

It does what libbpf's `usdt.c` does: reads the `.note.stapsdt` notes (prelinked and position-independent binaries,
probe semaphores), corrects the addresses for prelinking, parses each place's argument specs for x86_64 or arm64
(register, constant, memory at a register and offset, and base plus scaled index), takes the registers' offsets from
the kernel's BTF, and writes `struct __bpf_usdt_spec` values into the object's `__bpf_usdt_specs` map. The map layout
is libbpf's, so C objects built with `usdt.bpf.h` and C# `[Usdt]` programs are served by the same code.

Programs find their spec by attach cookie (5.15), or before it by probe address in `__bpf_usdt_ip_to_spec_id`; the
program's own USDT cookie is in the spec. Which of the two is probed (the helper, and a perf-event link that takes a
cookie), as libbpf probes `FEAT_BPF_COOKIE`, and not read off the version. The object's `LINUX_HAS_BPF_COOKIE` is given
the same answer, so a kernel below 5.15 with cookies backported uses them.

`usdt.bpf.h`'s functions are global and `__hidden`, and the verifier would check a global function without knowing its
caller. The loader marks hidden and internal global functions static in the BTF, as libbpf does.

## libbpf versions

The two layouts of the spec are told apart by size. Up to libbpf 1.6 an argument spec is 16 bytes and the map's value
208. libbpf 1.7 made the argument type a bit-field to add an indexed argument's index register and scale, which moved
what follows: 24 bytes and 304.

The loader reads the value size of the object's map and writes the layout it finds, so objects built against the
`usdt.bpf.h` of libbpf 0.8 to 1.6 and of 1.7 and newer both load; any other size is refused. C# `[Usdt]` programs use
1.7's. The older layout has nowhere for an index register: such an argument is written with its type alone, for which
that header's `bpf_usdt_arg` answers `-EINVAL`, and the probe's other arguments are read.

## Limits

They are the kernel's and libbpf's:

- Without BPF cookies, a probe in a shared library can be attached in one process only (its addresses differ from
  process to process), and two attachments of one object cannot be at the same address. The loader says so.
- A program opened from a pin takes no new USDT attachment: the specs belong to the object that was loaded.
