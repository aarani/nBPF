# The ELF reader

A minimal managed ELF64 reader. Roughly 400 lines, not a general-purpose library.

Sections that matter:

- program sections (named by `SEC()`)
- `.maps` (BTF-defined maps)
- `.rodata`, `.data`, `.bss`, and their `.rodata.*` (e.g. `.rodata.str1.1`), `.data.*`, `.bss.*` forms
- `license` (an object without one is loaded with an empty license, as libbpf does: not GPL-compatible)
- `.BTF`, `.BTF.ext`
- `.rel*` relocation sections

**Where it lives.** `Nbpf.Elf`, netstandard2.0 — *not* `Nbpf.Core` as
[Packages](../packages.md) first sketched. The P1 generator reads a `.bpf.o` from
`AdditionalFiles` and parses the BTF inside it ([Build pipeline and command-line tool](../design-time/build-pipeline-and-cli.md#71-the-pipeline)), which means it
needs the ELF reader as well as the BTF parser, and a generator cannot reference a net10.0
assembly. Same constraint as [the verifier analyzer, pinned BTF and generator rules](../design-time/verifier-analyzer-and-pinned-btf.md#generator-constraints), same answer.

**Built.** Relocations are resolved back onto the section they apply to (via `sh_info`), so
callers never touch the `.rel*` sections directly. Two things the tests pin because they are
silent-corruption bugs otherwise: `.bss` is `SHT_NOBITS`, so its contents are empty while its
size is not — size the array map from the section header — and **section symbols are emitted
with `st_name == 0`**, so a subprogram-call relocation against `.text` resolves to an empty
name unless the reader substitutes the section's own name.

The reader reads either byte order; the loader takes little-endian objects only and refuses a big-endian one as soon as
it is read, before anything is made in the kernel. It refuses there too, as libbpf does, a static function in a program
section: a program is a global function, and a subprogram belongs in `.text`.

- **ELF reader** (`Nbpf.Elf`) — ELF64 relocatable objects: sections with their
  contents, symbols, and relocations already resolved back to the section they
  apply to. Verified against a checked-in clang-produced object, with the
  expectations taken from `llvm-readelf`. Malformed input yields
  `ElfFormatException` and never a raw index error, which is covered by
  truncating and corrupting the fixture across several hundred cases.
