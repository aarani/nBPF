# The BTF and BTF.ext parsers

## The type graph

`Nbpf.Btf` parses all 19 `BTF_KIND_*` kinds, bitfield members and signed and unsigned enums included:

```
INT, PTR, ARRAY, STRUCT, UNION, ENUM, ENUM64, FWD, TYPEDEF,
VOLATILE, CONST, RESTRICT, FUNC, FUNC_PROTO, VAR, DATASEC,
FLOAT, DECL_TAG, TYPE_TAG
```

It is used three times over (map definitions, CO-RE and C# codegen), so it is a reusable library with a clean type-graph
API, not a parse-and-forget. It targets netstandard2.0, from the outset: a
[generator needs it](../design-time/verifier-analyzer-and-pinned-btf.md#generator-constraints), and one that runs in
every Roslyn host can reference nothing newer.

Parsing is two-pass (decode records, then resolve ids), because BTF ids may point forward. Void is modelled as a null
reference rather than a type entry, which is why `IBtfPtr.Pointee` and the qualifier targets are nullable:
`const void *` really does encode as PTR → CONST → void. Both byte orders are read, and malformed input is rejected with
`BtfFormatException` rather than misparsed. It is checked against a `.BTF` section a real clang produced.

## Modules: split BTF

A module's BTF is *split BTF*: its type ids and string offsets continue the kernel's, so `BtfReader.ReadSplit` parses it
on top of the kernel's graph, without copying the kernel's types for every module (libbpf's `btf__new_split`). It is
tested on Ubuntu's `nf_conntrack`.

## Loading the kernel's BTF

Loading and [sanitization](object-loading.md#the-objects-btf-in-the-kernel) are in `Nbpf.Core`. The kernel's BTF is
`/sys/kernel/btf/vmlinux`, and modules' are under `/sys/kernel/btf/*`.

What a load looks for is searched in the kernel's own BTF first, and only what that has not in the loaded modules'
(libbpf's `load_module_btfs`). Their BTF objects are listed with `BPF_BTF_GET_NEXT_ID`, which needs `CAP_SYS_ADMIN`
(without it, as in libbpf, no module is searched), and each one's name and data come from `BPF_OBJ_GET_INFO_BY_FD` (the
name from 5.11).

## BTF.ext

`Nbpf.Btf.BtfExtReader` reads func info, line info and CO-RE relocation records, grouped per ELF section, with strings
resolved through the companion `.BTF` section's string table. It handles both the legacy 24-byte and the modern 32-byte
header and skips the unknown tail of oversized records from newer producers. It rejects malformed input with
`BtfFormatException`: zero-record sections, undersized or misaligned record sizes, unknown relocation kinds.
