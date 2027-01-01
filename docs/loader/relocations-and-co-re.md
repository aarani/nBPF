# Relocations and CO-RE

Must be applied in dependency order.

**0. BTF.** Before any of it, the object's `.BTF` is completed (`DATASEC` sizes from
the ELF sections, global offsets from the symbols) and, after CO-RE, loaded into the
kernel with `BPF_BTF_LOAD`, rewritten for what the kernel lacks ([the BTF and BTF.ext parsers](btf-parser.md)). A kernel that
refuses it gets the object without it, and `BpfObject.BtfError` says so. With it, maps
are created with their key and value type ids, and programs loaded with `.BTF.ext`'s
`func_info` and `line_info`, whose byte offsets in ELF sections are moved to instruction
indexes of the linked program.

**1. Maps.** `ld_imm64` with `src_reg == BPF_PSEUDO_MAP_FD (1)` — patch in the real fd.
`BPF_PSEUDO_MAP_VALUE (2)` is the global-variable case, where the second half of the
`imm64` carries the offset into the `.data`/`.rodata` array map.

**2. Global data.** `.rodata`, `.data`, `.bss` and each `.rodata.*`, `.data.*` and `.bss.*` section (libbpf's rule;
`.data.rel.ro` is read-only) become a single-entry `BPF_MAP_TYPE_ARRAY`. Note that clang emits `BTF_KIND_DATASEC`
records with a **size of zero** in an unlinked `.o` — the real section size lives in the ELF section header, and the
loader is expected to patch it in.

Size these maps from the ELF, never from BTF. Populate `.rodata` from the ELF contents *after* applying the user's
config assignments, then `BPF_MAP_FREEZE` it so the verifier treats the values as constants and prunes dead branches.
**This is the mechanism behind `probe.Config.MinUid = 1000`** — it is not a runtime lookup, it is a compile-time
constant from the verifier's point of view.

`.percpu` and `.percpu.*` sections become a single-entry `BPF_MAP_TYPE_PERCPU_ARRAY` that starts with the section's
bytes on every CPU (libbpf 1.8, Linux 7.3). On a kernel without it the map is not made, and a load from it is poisoned
in both slots, so that only a program that can reach one is refused.

**Relocations in data.** As libbpf 1.8, the only ones applied are pointers to functions in read-only data
(`R_BPF_64_ABS64` against a function of `.text`): a program that calls through a register (`callx`, Linux 7.4) gets the
static functions its data points to, and a frozen copy of the section holding their places in that program (0 for a
global function it does not otherwise call).

Every other pointer in data is left as the compiler wrote it, by libbpf too: an offset, not an address. One difference
is deliberate: pointers in `__arena` variables (`.addr_space.1`) are refused, where libbpf 1.8 loads the object and
leaves them 0.

**3. Subprograms.** `BPF_PSEUDO_CALL` requires appending each referenced subprogram to
the calling program's instruction stream and rewriting relative offsets. Static
linking, essentially. A call between static functions of one section has no relocation,
only the distance, and is followed all the same. A function is appended where the first
call of it is reached, and its own calls are followed before its caller goes on, which is
libbpf's order: the two lay a program out the same way.

**4. CO-RE.** Driven by `.BTF.ext`'s `core_relo` records. Each relocation is a "spec" — an access string like `0:1:2`
against a local type — re-resolved against target vmlinux BTF by structural name matching, then patched into the
instruction immediate.

What cannot be made right is poisoned as libbpf poisons it (the invalid call the verifier refuses only where it is
reachable): a missing field or enum value, an access whose size cannot change, a value an ALU instruction's immediate
cannot carry. Names are matched without their `___flavour` suffix, cut at the last one, here and wherever else a program
declares a kernel name of its own (struct_ops, externs).

Where the kernel's BTF has no type of the name, each module's own types are the candidates, as libbpf; not when the
caller gives a target BTF (`BpfLoadOptions.TargetBtf`).

Implement in this order:

1. field byte offset — covers the overwhelming majority of real programs
2. field-exists
3. enum-value
4. type-size / type-id
5. bitfield extraction — last, it is the fiddliest

**5. Externs** (done, #46). `BPF_PSEUDO_BTF_ID` for kernel variables, `BPF_PSEUDO_KFUNC_CALL` for kfuncs, the address
for untyped symbols and a read-only map for `.kconfig`. A kfunc is found by its name without the last `___flavour`
suffix, as libbpf finds it. The `.kconfig` values are laid out in the map in libbpf's order.

A function or a variable only a module has is named with the module's BTF: a variable's `ld_imm64` carries the module's
BTF fd, and a kfunc call carries, in its offset, the place of that fd in the array the program is loaded with
(`fd_array`, a module kfunc from 5.16; a weak one on an older kernel is left unresolved).

A `module:function` section of fentry, fexit, fmod_ret, tp_btf or LSM names the module to look in, and its BTF fd is
given as `attach_btf_obj_fd` (5.11). The BTF is rewritten for the kernel as libbpf does it.

- **CO-RE engine** — `Nbpf.Btf.CoreReloResolver` resolves all thirteen relocation kinds against target BTF with libbpf's
  `relo_core.c` semantics: access-spec parsing, flavor-stripped candidate matching (cut at the last `___`, with the
  ambiguity check across agreeing candidates), anonymous-member traversal, bitfield load computation, and the
  exists-probe-zero vs. poison split for missing targets.

  `Nbpf.Core.ObjectFile.CoreRelocator.Patch` applies a resolved value to the right instruction field (memory offset, ALU
  immediate, or two-slot `ld_imm64`), validating baked-in values, giving a load or store the target field's width, and
  poisoning unresolvable or unsafely resized instructions, and ALU immediates a value does not fit, with the
  invalid-call marker.

  `Nbpf.Core.KernelBtf` loads `/sys/kernel/btf/vmlinux`, and `BpfObject.Load` applies it all automatically — kernel BTF
  is the default relocation target, or pass a `BpfLoadOptions` with an explicit graph for tests and cross-kernel
  tooling.

  Verified against blob-built type graphs case by case, a dedicated CO-RE clang fixture (`core-sample.bpf.c`), and
  end-to-end loads in the container tests, including the poison path (a wrong-target load is rejected by the verifier
  exactly because the unguarded access was poisoned).

  Note: the two tests needing the *running* kernel's BTF skip under Docker Desktop's linuxkit kernel and Apple
  `container`'s default kernel (neither has `CONFIG_DEBUG_INFO_BTF`); CI's Ubuntu kernel covers them, and so does the
  kernel from `eng/build-kernel.sh` locally (see Testing).
