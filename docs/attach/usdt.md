# USDT probes

- **Attaching:** `BpfProgram.AttachUsdt(binary, provider, name)` attaches a
  kprobe-type program to every place the probe is compiled into an executable or
  shared library, in every process or in one, with a cookie of the program's
  own. `AttachUsdt()` takes the probe from the section name,
  `usdt/<path>:<provider>:<name>`; both take the process id, then the cookie,
  then the mechanism.
- **What the loader does,** as libbpf's `usdt.c`: it reads the `.note.stapsdt` notes (prelinked and position-independent
  binaries, probe semaphores), parses each place's argument specs for x86_64 or arm64 (register, constant, memory at a
  register and offset, and base plus scaled index), and writes them into the object's `__bpf_usdt_specs` map, which
  libbpf's `usdt.bpf.h` (and a C# `[Usdt]` program) reads.

  Programs find their spec by attach cookie (5.15) or, before it, by address in `__bpf_usdt_ip_to_spec_id`. It uses a
  `uprobe_multi` link where the program was loaded for one, and uprobes otherwise. Whether the kernel has cookies, which
  is also what the object's `LINUX_HAS_BPF_COOKIE` is given, is probed as libbpf probes it and not read off the version,
  so a backport counts.
- **libbpf versions:** objects built against the `usdt.bpf.h` of libbpf 0.8 to
  1.6 (a 208-byte `struct __bpf_usdt_spec`) and of libbpf 1.7 and newer (304
  bytes, with the index register and scale of an indexed argument) are both
  read; the size of the map's values says which, and another size is refused
  at load. The older header cannot read an indexed argument, whoever loads it:
  its `bpf_usdt_arg` returns `-EINVAL` for that one.
- **Limits** are the kernel's and libbpf's: without BPF cookies, a probe in a
  shared library can only be attached in one process (its addresses differ from
  process to process), and two attachments of one object cannot be at the same
  address. The loader says so.
- A program opened from a pin takes no new USDT attachment: the specs belong to
  the object that was loaded.

## How it works

- **The loader does what libbpf's `usdt.c` does:** read `.note.stapsdt`, correct the
  addresses for prelinking, parse the argument specs of the architecture, take the
  registers' offsets from the kernel's BTF, and write `struct __bpf_usdt_spec` values
  into `__bpf_usdt_specs`. The map layout is libbpf's, so C objects built with
  `usdt.bpf.h` and C# `[Usdt]` programs are served by the same code.
- **Two layouts of the spec, told apart by size.** Up to libbpf 1.6 an argument spec is
  16 bytes and the map's value 208. libbpf 1.7 made the argument type a bit-field to add
  an indexed argument's index register and scale, which moved what follows: 24 bytes and
  304. The loader reads the value size of the object's map and writes the one it finds,
  so objects built against the `usdt.bpf.h` of libbpf 0.8 to 1.6 and of 1.7 and newer
  both load; any other size is refused. C# `[Usdt]` programs use 1.7's. The older
  layout has nowhere for an index register: such an argument is written with its type
  alone, for which that header's `bpf_usdt_arg` answers `-EINVAL`, and the probe's other
  arguments are read.
- **Spec ids** travel as the attach cookie (5.15), or before it by probe address
  (`__bpf_usdt_ip_to_spec_id`). The program's own USDT cookie is in the spec.
  Which of the two is a probe (the helper, and a perf-event link that takes a cookie),
  as libbpf's `FEAT_BPF_COOKIE` is, and `LINUX_HAS_BPF_COOKIE` is given the same answer:
  a kernel below 5.15 with cookies backported uses them.
- **libbpf's linkage rule.** `usdt.bpf.h`'s functions are global and `__hidden`, and
  the verifier would check a global function without knowing its caller. The loader
  marks hidden and internal global functions static in the BTF, as libbpf does.
