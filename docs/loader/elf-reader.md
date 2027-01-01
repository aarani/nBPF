# The ELF reader

`Nbpf.Elf` is a minimal managed reader of ELF64 relocatable objects, roughly 400 lines, not a general-purpose library.
It gives sections with their contents, symbols, and relocations already resolved back onto the section they apply to
(via `sh_info`), so callers never touch the `.rel*` sections.

## Sections that matter

- program sections (named by `SEC()`)
- `.maps` (BTF-defined maps)
- `.rodata`, `.data`, `.bss`, and their `.rodata.*` (e.g. `.rodata.str1.1`), `.data.*`, `.bss.*` forms
- `license`
- `.BTF`, `.BTF.ext`
- `.rel*` relocation sections

## Two traps

Each is a silent-corruption bug if missed, and the tests pin both:

- `.bss` is `SHT_NOBITS`, so its contents are empty while its size is not: size the array map from the section header.
- **Section symbols are emitted with `st_name == 0`**, so a subprogram-call relocation against `.text` resolves to an
  empty name unless the reader substitutes the section's own name.

## What it refuses

Malformed input yields `ElfFormatException` and never a raw index error, which is covered by truncating and corrupting a
fixture across several hundred cases. The expectations for a well-formed object are taken from `llvm-readelf`.

The reader reads either byte order; the [loader](object-loading.md) takes little-endian objects only.

## Why it is its own assembly

It targets netstandard2.0 and is not part of `Nbpf.Core`, as [Packages](../packages.md) first sketched it. The
[skeleton generator](../compiler/skeleton-classes.md) reads a `.bpf.o` from `AdditionalFiles` and parses the BTF inside
it, so it needs this reader as well as the [BTF parser](btf-parser.md), and a
[generator cannot reference a net10.0 assembly](../design-time/verifier-analyzer-and-pinned-btf.md#generator-constraints).
