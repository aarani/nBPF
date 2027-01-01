# Relocations and CO-RE

They are applied in dependency order.

## 0. BTF

Before any of it, the object's `.BTF` is completed, and after CO-RE it is
[loaded into the kernel](object-loading.md#the-objects-btf-in-the-kernel). `.BTF.ext`'s byte offsets in ELF sections are
moved to instruction indexes of the linked program.

## 1. Maps

An `ld_imm64` with `src_reg == BPF_PSEUDO_MAP_FD (1)` gets the real fd patched in. `BPF_PSEUDO_MAP_VALUE (2)` is the
global-variable case, where the second half of the `imm64` carries the offset into the `.data` or `.rodata` array map.

## 2. Global data

`.rodata`, `.data`, `.bss` and each `.rodata.*`, `.data.*` and `.bss.*` section (libbpf's rule; string literals and
`SEC(".data.foo")` among them) become a single-entry `BPF_MAP_TYPE_ARRAY` named after the section. `.data.rel.ro` is
read-only.

Clang emits `BTF_KIND_DATASEC` records with a **size of zero** in an unlinked `.o`: size these maps from the ELF section
header, never from BTF. `.rodata` is populated from the ELF contents *after* the user's config assignments are applied,
and then frozen (`BPF_MAP_FREEZE`), so the verifier treats the values as constants and prunes dead branches. **This is
the mechanism behind `probe.Config.MinUid = 1000`**: not a runtime lookup but a compile-time constant from the
verifier's point of view.

`.percpu` and `.percpu.*` sections become a single-entry `BPF_MAP_TYPE_PERCPU_ARRAY` that starts with the section's
bytes on every CPU (libbpf 1.8, Linux 7.3). On a kernel without it the map is not made, and a load from it is poisoned
in both slots, so that only a program that can reach one is refused.

### Relocations in data

As libbpf 1.8, the only ones applied are pointers to functions in read-only data (`R_BPF_64_ABS64` against a function
of `.text`): a program that calls through a register (`callx`, Linux 7.4) gets the static functions its data points to,
and a frozen copy of the section holding their places in that program (0 for a global function it does not otherwise
call).

Every other pointer in data is left as the compiler wrote it, by libbpf too: an offset, not an address. One difference
is deliberate: pointers in `__arena` variables (`.addr_space.1`) are refused, where libbpf 1.8 loads the object and
leaves them 0.

## 3. Subprograms

A `BPF_PSEUDO_CALL` means appending each referenced subprogram to the calling program's instruction stream and
rewriting relative offsets: static linking, essentially. A call between static functions of one section has no
relocation, only the distance, and is followed all the same. A function is appended where the first call of it is
reached, and its own calls are followed before its caller goes on, which is libbpf's order: the two lay a program out
the same way.

## 4. CO-RE

`.BTF.ext`'s `core_relo` records drive it. Each is a "spec", an access string like `0:1:2` against a local type,
resolved again against the target kernel's BTF by structural name matching and patched into the instruction.

`Nbpf.Btf.CoreReloResolver` resolves all thirteen relocation kinds with libbpf's `relo_core.c` semantics: access-spec
parsing, flavor-stripped candidate matching (with the ambiguity check across agreeing candidates), anonymous-member
traversal, bitfield load computation, and the exists-probe-zero versus poison split for missing targets.

Names are matched without their `___flavour` suffix, cut at the last `___`, here and wherever else a program declares a
kernel name of its own (struct_ops, externs).

`Nbpf.Core.ObjectFile.CoreRelocator.Patch` applies a resolved value to the right instruction field (memory offset, ALU
immediate, or two-slot `ld_imm64`), validates baked-in values and gives a load or store the target field's width. What
cannot be made right is poisoned as libbpf poisons it, with the invalid call the verifier refuses only where it is
reachable: a missing field or enum value, an access whose size cannot change, a value an ALU immediate cannot carry.

The target is the running kernel's BTF (`Nbpf.Core.KernelBtf`) unless a `BpfLoadOptions` gives another
(`BpfLoadOptions.TargetBtf`, for tests and cross-kernel tooling). Where the kernel's BTF has no type of the name, each
module's own types are the candidates, as libbpf; not when the caller gives a target.

The order the kinds were built in: field byte offset (most real programs), field-exists, enum-value, type-size and
type-id, then bitfield extraction.

## 5. Externs

`BPF_PSEUDO_BTF_ID` for kernel variables, `BPF_PSEUDO_KFUNC_CALL` for kfuncs, the address for untyped symbols and a
read-only map for `.kconfig` (#46). A kfunc is found by its name without the last `___flavour` suffix, as libbpf finds
it. The `.kconfig` values are laid out in the map in libbpf's order.

A function or a variable only a module has is named with the module's BTF: a variable's `ld_imm64` carries the module's
BTF fd, and a kfunc call carries, in its offset, the place of that fd in the array the program is loaded with
(`fd_array`, a module kfunc from 5.16; a weak one on an older kernel is left unresolved).

A `module:function` section of fentry, fexit, fmod_ret, tp_btf or LSM names the module to look in, and its BTF fd is
given as `attach_btf_obj_fd` (5.11). The BTF is rewritten for the kernel as libbpf does it.

## How it is tested

Against type graphs built by hand case by case, a CO-RE clang fixture (`core-sample.bpf.c`), and end-to-end loads in
the container tests, the poison path included: a wrong-target load is rejected by the verifier exactly because the
unguarded access was poisoned. The two tests that need the *running* kernel's BTF skip under Docker Desktop's linuxkit
kernel and Apple `container`'s default kernel (neither has `CONFIG_DEBUG_INFO_BTF`); CI's Ubuntu kernel covers them, and
so does a kernel from `eng/build-kernel.sh`. See also the [test kernels](../testing/test-kernels.md).
