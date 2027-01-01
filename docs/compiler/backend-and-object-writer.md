# Backend and object writer

## Backend

- **Where it is.** `src/Nbpf.Compiler/Backend`: `Selector` (IR to machine instructions on virtual
  registers), `SlotInitialization` and `DeadCode`, `RegisterAllocator` (which also expands calls, entry
  and return), `Emitter` (jump tidying, offsets, encoding), `BackendCompiler`, and `Disassembler`.
  `nbpf-compiler asm <assembly> [--lines]` compiles an object to instructions and prints them in
  `llvm-objdump` style, with the relocations and, with `--lines`, the C# line of each.
- **Value conventions.** A 32-bit value lives in the low half of a register and is operated on by the
  32-bit ALU (which zeroes the upper half) and compared by `JMP32`, so its upper half is never trusted:
  the tests pass 32-bit arguments with garbage above them. Sign extension is `lsh`/`arsh` (v3 has no
  `movsx`). A `Packet` is two registers. Byte swaps are `be16`/`be32`.
- **ISA v3.** Signed division and remainder have no v3 encoding, as in clang, and are NBPF4001 with the fix (divide
  unsigned values, or use v4, which the compiler does not offer yet). A division by a constant power of two is shifts
  instead, which covers a pointer difference, that C# divides by the element size (by 1 for `ctx.DataEnd - ctx.Data`).

  Atomics use the `BPF_ATOMIC` encoding; `Atomic.Add` is a plain `lock ... +=` and `FetchAdd` the fetching form. A
  helper call's id comes from the generated helper table by name; the map operations use 1 to 3. A name that is not in
  the table is NBPF4002, which no C# program can reach now that every stub is a table entry.
- **Registers.** R1 to R4 for values that do not live across a call, R6 to R9 for those that do, R0 and R5 never
  allocated: they are the scratch that spilled values are reloaded into and where a parallel move parks a value. Linear
  scan over one live range per value (from block liveness, so loops extend it); a value that does not get a register is
  spilled for its whole life, to an 8-byte slot below the rest of the frame.

  Call arguments, entry parameters and phi copies are *parallel moves*, sequenced with a temporary only for a cycle
  (`ParallelCopy`, tested on 5,000 random permutations). *Assumed, not yet checked on a kernel:* the kernel preserves R6
  to R9 across a BPF-to-BPF call (clang's code relies on it). Confirmed on 6.8.12 and 5.15.227 by M6 (`Subprograms`).
- **Frame.** From R10 downward: struct slots, each rounded up to 8 bytes (the verifier needs aligned stack
  accesses); then the scratch a map call stores its key in; then spills. A slot that something reads
  before anything wrote all of it is zeroed at entry (`SlotInitialization`; an address that is not a constant
  offset into the slot counts as a read); one filled whole by a
  packet read costs nothing. A struct field at an odd offset is read as smaller aligned pieces, and zeroing or a packet read into
  the stack is split the same way.
- **Packet reads** compile to the shape the verifier proves: `ptr = data + off`, `if ptr + size > data_end
  goto fail`, then the copy in aligned 8/4/2/1-byte chunks. A variable offset is first checked
  `<= 0xFFFF` (unsigned, so a negative one fails), because the verifier rejects packet arithmetic with an
  unbounded register. A read whose result only feeds the next branch jumps straight to the branch's
  targets. A failed `TryRead` zeroes its destination on the way to `fail`, as `value = default` does on
  the host. The 6.8.12 and 5.15.227 verifiers accept the variable-offset sequence as written (M6).
- **Moving a stack pointer back** (`p - n`) is compiled to an addition of the negated value, an immediate or
  `0 - n` in a register: the verifier refuses a subtraction from a stack pointer ("subtraction from stack
  pointer prohibited"). The same goes for a pointer of mixed kinds, which a callee's parameter is.
- **Patterns the selector applies** (selection, not optimization): compare feeding a branch becomes one
  jump; packet check feeding a branch becomes direct jumps; constant conversions and returns become
  immediates; constants and stack addresses fold into immediates and `r10 + offset`; self-moves and jumps
  to the next block go; instructions whose result nothing needs go (`DeadCode`).
- **Stack, exactly.** After lowering, NBPF2009 is checked again with spills included, and with the
  verifier's own rule: each frame counts rounded up to 32 bytes, and at least 32.
- **Output.** `CompiledFunction`: the instructions (`BpfInsn`), relocations (`MapFd`, `GlobalData`, `Call`,
  by target), a C# line for every slot, and the frame size. M5 turns these into an ELF object (see [how](backend-and-object-writer.md)).
- **How it is checked.**

  There is no kernel here, so the tests carry an eBPF interpreter written from the specification, as strict as the
  verifier on what a register allocator can get wrong: a register must be written before it is read, R1 to R5 are gone
  after a call, stack accesses must be aligned and read bytes that were written, packets may be read only inside their
  bounds, and the context only through its 32-bit fields.

  On it: the C# `Filter` and clang's `Filter` agree on 12 hand-built frames, on every truncation of three frames, and on
  4,000 random ones (and the oracle itself is checked first, so the interpreter is trusted); 23 integer functions run
  against the CLR (loops, switches, calls, phi swaps, five arguments, values live across calls that spill); a program
  with odd-offset fields, 32- and 64-bit fetch-add, and a struct assembled field by field runs against a C# model.

  The disassembler is checked against `llvm-objdump`'s text for 231 real encodings. Mutations that make a test fail: a
  loose bounds check, call-crossing values in volatile registers, no parallel-copy sequencing, no alignment handling, a
  64-bit 32-bit atomic, no zeroing.
- **Not claimed.** The interpreter is not the verifier: the 6.8.12 and 5.15.227 kernels accept this code (M6). The code is
  not as tight as clang's (it copies a header into the stack and reads fields from there, where clang
  reads the packet in place; `w1 = w1`-style moves are rare but not gone).

## Object writer

- **Where it is.** `src/Nbpf.Compiler/Object`: `ElfBuilder` (sections, a symbol table with the locals first,
  `SHT_REL` sections), `BtfBuilder` and `BtfExtBuilder` (the BTF and BTF.ext encodings), `BtfTypes` (C# types
  to BTF), and `ObjectWriter`, which lays an object out from a `CompiledModule` and its `BpfObjectModel`.
  `nbpf-compiler obj <assembly> [--out <dir>]` writes `<Type>.bpf.o` for every `[BpfObject]` that compiles.
- **Layout, as clang's.**

  One `AX` section per program section name (`xdp`), holding every program that names it, each with its own `GLOBAL
  FUNC` symbol; `.text` for the functions they call (`LOCAL FUNC`, named `Type_Method`); `.rodata`, `.data` and `.bss`
  (`NOBITS`) for the object's globals, in declaration order, each aligned to its size, with a `GLOBAL OBJECT` symbol at
  its offset (a `LOCAL` one for a string literal, as clang's is); `.maps` with one 32-byte slot per map and a symbol on each; `license`; `.nbpf.ident`, which names the
  compiler ([why](verifier-messages.md)); `.BTF`, `.BTF.ext`; and a `.rel<section>` for each section with relocations.

  A map or a global is an `R_BPF_64_64` on its `LD_IMM64` against the symbol, and a call is an `R_BPF_64_32` against the
  callee's symbol with the instruction's imm left at -1: what the loader's linker and libbpf both expect. A readonly
  field is `.rodata`, a mutable one with a nonzero initial value `.data`, anything else `.bss`. Section and function
  names that clang writes differently from us are ours to choose; none matters to a loader.
- **BTF.** Maps use libbpf's idiom: a struct of `type`, `key`, `value`, `max_entries` pointers whose types carry the
  attributes (`type` and `max_entries` as pointer to array, the length being the value), a `VAR`, and a `.maps`
  `DATASEC`. Globals are `VAR`s in a `DATASEC` per section, readonly ones `const`, and a string literal's is static. The
  license is a `VAR` of a `license` `DATASEC`.

  C# integers map to the matching C integers, enums to their underlying integer (an enum's constants are not in the
  model), structs to `STRUCT`s by layout. Every function gets a `FUNC_PROTO` and a `FUNC`; an XDP program's `ctx` is a
  pointer to a real `struct xdp_md`. Offsets and sizes are written final, not left for a linker, so there is no
  `.rel.BTF`.
- **BTF.ext.** `func_info` has one record per function at its offset in its section. `line_info` has a
  record wherever the C# line changes, with the file, the line's text read from the source file (or
  "&lt;source not available&gt;"), and `line << 10 | column`; the first record is at the function's first
  instruction, as the kernel insists. No CO-RE records (M10).
  Since [#42](https://github.com/aarani/nBPF/issues/42), type, member, function and parameter names are made C identifiers
  (C# writes `<Entry>g__Twice|0_0` for a local function), which the kernel requires.
- **A bug the tests found.** `.BTF.ext` names its strings in `.BTF`'s string table, and they were added after
  `.BTF` had been written out, so every offset ran off the end. `.BTF.ext` is now built first.
- **How it is checked.** The object is read back by `Nbpf.Elf`, `Nbpf.Btf` and `BtfExtReader`, and then goes
  through the loader's own pure stages (`BpfMapPlanner`, `BpfLinker`, made visible to the compiler's tests):
  - for the XDP fixture, the planner gives the same map specs as for the clang oracle (name, type, sizes,
    flags, initial bytes, freeze), `BtfMapDefReader` decodes the same map, and the linker patches the same
    `(src, fd)` pairs; the linked programs, ours and clang's, then agree on 12 frames and 400 random ones;
  - for a fixture with all three data sections, the sections, symbols, sizes, alignments, initial bytes,
    datasecs, planner specs and the linker's `(fd, offset)` for each of the seven globals are as expected;
  - several programs in one section link as separate programs; a program with a callee gets `.text`, a
    relocation the linker resolves, and, for five functions of `ControlFlow`, the one linked instruction
    stream gives the CLR's answers on 200 inputs each;
  - the builders have their own tests (alignment, symbol order, `NOBITS`, every BTF kind, empty inputs);
    LLVM's `llvm-readelf` and `llvm-objdump` read the files (checked by hand: the repository's
    tests do not need LLVM). Mutations that make a test fail: the wrong relocation type for calls, globals before
    locals in the symbol table, a different map-definition member order.
- **Read by others too.** Kernels load every fixture with its BTF (since
  [#42](https://github.com/aarani/nBPF/issues/42)), and CI has libbpf load and link every one ([below](#static-linking)).

## Static linking

libbpf's static linker (`bpftool gen object`) links an object the compiler wrote, on its own or with clang's
([#262](https://github.com/aarani/nBPF/issues/262)). What it asks, and how the object meets it:

- **Every global or weak symbol has a variable or function of its name in the BTF**, not a static one. This is why the
  license is described, which nothing else needs.
- **A name is defined once**, unless all but one definition is weak. What the compiler makes up is therefore not
  global: a string literal (`__str0`) is each object's own, and the USDT spec map, which every object on a USDT probe
  has, is weak, as libbpf's `usdt.bpf.h` declares it. Names you choose clash as they do in C: two programs, maps or
  globals of one name do not link. To share a map with a C object, declare it `__weak` there, with the same definition.
- **Two declarations of one kernel function or variable agree.** A variable's type is compared member by member with
  what it holds by value, so a `[Ksym]` structure is written from the pinned BTF as clang writes it from `vmlinux.h`
  (`KernelVariableTypes`): in full what is held, by name what is pointed at. As between two C objects, it links with a
  declaration whose `vmlinux.h` has the structure as the pinned kernel does.
- **`license` sections are byte for byte the same**, as between any two objects: link objects of one license.

What is linked has no `.nbpf.ident`: the linker leaves string tables out, so a refusal of a linked object is advised
in [the general words](verifier-messages.md).

## Backend notes

- Registers: R0 return, R1–R5 arguments (caller-saved), R6–R9 callee-saved,
  R10 read-only frame pointer. Values live across a call go in R6–R9 or spill.
- Stack: 512 bytes for the whole call chain. Zero-init anything handed to a
  helper. Report a breakdown when exceeded.
- Limits to enforce with their own diagnostics: stack size, instruction count
  (1M for privileged loads on 5.2+), verifier complexity budget. Prefer
  subprograms over inlining everything.
- Immediates are 32-bit; 64-bit constants and map references use `LD_IMM64`
  (two slots) with relocations.
- ISA level gating (v1–v4): JMP32, sign-extending ops, atomics with fetch.
  The default is **v3**, which the 5.15 floor fully supports (JMP32, atomic
  fetch ops); v4 is opt-in and version-gated.
- Verifier gets stricter or looser by version; expect "accepted on 6.8,
  rejected on 5.15" and treat each as a regression test.
