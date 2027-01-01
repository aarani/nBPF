# The BTF and BTF.ext parsers

Full parser for the type graph:

```
INT, PTR, ARRAY, STRUCT, UNION, ENUM, ENUM64, FWD, TYPEDEF,
VOLATILE, CONST, RESTRICT, FUNC, FUNC_PROTO, VAR, DATASEC,
FLOAT, DECL_TAG, TYPE_TAG
```

This component is used **three times over** — for map definitions, for CO-RE, and for
C# codegen — so build it as a proper reusable library with a clean type-graph API, not
a parse-and-forget.

Also needed:

- **BTF sanitization** — rewrite kinds an older kernel rejects before `BPF_BTF_LOAD`.
- **vmlinux BTF loading** from `/sys/kernel/btf/vmlinux`, plus module BTF under
  `/sys/kernel/btf/*`.
- **A netstandard2.0-compatible slice** — the generator needs this parser and cannot
  reference a net10.0+ assembly. See [the verifier analyzer, pinned BTF and generator rules](../design-time/verifier-analyzer-and-pinned-btf.md#generator-constraints).
  Plan for this from the start; retrofitting it is painful.

**Built.** `Nbpf.Btf` implements the type graph above, targeting netstandard2.0 from the outset so the slice never has
to be retrofitted. Parsing is two-pass — decode records, then resolve ids — because BTF ids may point forward. Void is
modelled as a null reference rather than a type entry, which is why `IBtfPtr.Pointee` and the qualifier targets are
nullable: `const void *` really does encode as PTR → CONST → void.

A module's BTF is *split BTF*: its type ids and string offsets continue the kernel's, so `BtfReader.ReadSplit` parses it
on top of the kernel's graph, without copying the kernel's types for every module (libbpf's `btf__new_split`).
Sanitization and BTF loading are in `Nbpf.Core`.

What a load looks for is searched in the kernel's own BTF first, and only what that has not in the loaded modules'
(libbpf's `load_module_btfs`): their BTF objects are listed with `BPF_BTF_GET_NEXT_ID` (which needs `CAP_SYS_ADMIN`;
without it, as in libbpf, no module is searched), and each one's name and data come from `BPF_OBJ_GET_INFO_BY_FD` (the
name from 5.11).

- **BTF parser** (`Nbpf.Btf`) — full type graph for all 19 `BTF_KIND_*` kinds,
  including bitfield members, signed/unsigned enums, `ENUM64`, datasecs, and
  decl/type tags. Handles both endiannesses and rejects malformed input with
  `BtfFormatException` rather than misparsing it. Verified against a checked-in
  `.BTF` section produced by a real clang. A kernel module's BTF is split BTF,
  whose type ids and string offsets continue the kernel's: `BtfReader.ReadSplit`
  parses it on top of the kernel's, and is tested on Ubuntu's `nf_conntrack`.

- **`.BTF.ext` parser** (`Nbpf.Btf.BtfExtReader`) — func info, line info, and
  CO-RE relocation records, grouped per ELF section, with strings resolved
  through the companion `.BTF` section's string table. Handles both the legacy
  24-byte and the modern 32-byte header, skips the unknown tail of oversized
  records from newer producers, and rejects malformed input (zero-record
  sections, undersized/misaligned record sizes, unknown relocation kinds) with
  `BtfFormatException`. Verified against the `.BTF.ext`/`.BTF` pair dumped from
  the checked-in clang object.
