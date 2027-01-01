# Loading an object

`BpfObject.Load` (`Nbpf.Core.ObjectFile.BpfObject`) loads a `.bpf.o`, clang's or the compiler's, end to end: it creates
the BTF-defined `.maps` maps and the global-data maps, applies the [relocations](relocations-and-co-re.md), and loads
every program. The relocation engine itself is pure and tested instruction by instruction on any host; that the verifier
accepts real clang output is tested in the kernel.

## What it refuses

As libbpf, before anything is made in the kernel: a big-endian object, and a static function in a program section (a
program is a global function, and a subprogram belongs in `.text`).

An object with no `license` section is loaded with an empty license, as libbpf does, so the kernel refuses it GPL-only
helpers. Compiled C# objects always carry one (`[BpfObject(License = …)]`, `"GPL"` unless set).

## A refused program

The exception of a program the kernel refuses begins with the line of its source, C# or C, and why, with the verifier's
log after: [verifier refusals](../compiler/verifier-messages.md).

## The object's BTF in the kernel

The loader loads it (`BPF_BTF_LOAD`) once per object, and the object keeps the fd (`BpfObject.BtfHandle`).

- First it fills in what clang leaves out: each `DATASEC`'s size, from the ELF section, and each global's offset, from
  its symbol. The same pass gives `Global<T>`, `BpfLoadOptions.Constants` and the skeleton generator the right offsets
  for a clang object with several globals in a section.
- For an older kernel it rewrites records in place, as libbpf does: global functions become static (before 5.6), `FLOAT`
  an empty struct (5.13), `DECL_TAG` an integer (5.16), `TYPE_TAG` a `const` (5.17), and `ENUM64` a union, with enums
  losing their signedness flag (6.0). Each feature is probed once (`KernelFeatures.HasBtfFeature`), and only if the BTF
  uses it.
- Programs are loaded with `func_info` and `line_info` from `.BTF.ext`, moved to the instructions of the linked program,
  so the verifier's log and `bpftool` show source lines. The kernel verifies a program's global functions on their own.
- Maps are created with the BTF types of their keys and values (a global-data map's value is its `DATASEC`). Map types
  that take none (queue, stack, ring buffer and others) are created without.

If the kernel refuses the BTF, the object loads without it, and `BpfObject.BtfError` says why.

## Maps

Every map type of the libbpf idiom loads: `values` (the inner maps of a map of maps and a program array's programs, put
in place at load), `map_extra`, an arena and its `__arena` variables, and `xdp/devmap` and `xdp/cpumap` programs (and
their `xdp.frags/…` forms). A map or map feature the kernel is too old for says which release it needs.

A perf event array with no `max_entries` gets one for each possible CPU, as libbpf does; other sizes are the object's.

`__arena` variables go where libbpf puts them: at the end of the arena, or, before Linux 7.0, at its start, since the
verifier there takes no offset of 512 MiB or more into a map's memory. The loader asks the kernel which.

What the application does with a loaded object's maps: [maps](maps.md) and [event buffers](ring-and-perf-buffers.md).
