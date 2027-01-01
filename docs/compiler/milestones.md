# Milestones of the compiler

## M0

**Milestone:** Assemblies, authoring surface, fixtures: target programs in C# plus clang-built C oracles

**Done when:** Oracles build in CI; surface compiles. **Done**

## M1

**Milestone:** IL reader: decode, resolve tokens across assemblies, signatures, PDB sequence points, `dump` command

**Done when:** Decoded bodies, signatures and tokens agree with the runtime's reflection over the fixtures and four larger assemblies. **Done**; see [how](pipeline-il-reader-and-ir.md)

## M2

**Milestone:** CFG, stack-to-SSA, locals split, type and pointer-kind tracking

**Done when:** IR dumps are readable; unchecked map-value dereference is a compile error at the C# line. **Done**; see [how](pipeline-il-reader-and-ir.md)

## M3

**Milestone:** Restriction checker: forbidden IL (allocation, virtual/indirect calls, floats, exceptions), allowlisted calls, parameter limits, recursion, stack accounting

**Done when:** One negative test per rule, with the right diagnostic and location. **Done**; see [how](restriction-checker.md)

## M4

**Milestone:** Backend core: instruction selection, SSA destruction, linear-scan allocation with spills, call-site argument sequencing, frame layout and zero-init

**Done when:** Output matches the oracle's behavior on straight-line fixtures. **Done**; see [how](backend-and-object-writer.md)

## M5

**Milestone:** Object output: ELF writer, BTF writer, BTF.ext (`func_info`, `line_info`), map and global-data relocations, section naming

**Done when:** Round-trips through the phase 1 reader; matches clang's structure. **Done**; see [how](backend-and-object-writer.md)

## M6

**Milestone:** Load and attach on 6.8 and the new 5.15 CI kernel; differential `PROG_TEST_RUN` against oracles

**Done when:** Counter and a few more programs pass on both. **Done**; see [how](../testing/compiler-tests.md)

## M7

**Milestone:** Helper and kfunc tables generated from kernel BTF and `bpf_helper_defs.h` (min version, allowed program types), return-range checks

**Done when:** Misusing a helper is a compile error naming the kernel version needed. **Mostly done**: helpers, versions, program types on 5.15, 6.8 and 6.18, the diagnostics and `--target-kernel`; not done: a program return-range check (kfuncs: [kernel functions](kfuncs-and-externs.md)). see [how](helpers.md)

## M8

**Milestone:** Subprograms and tail calls

**Done when:** A multi-function program verifies on both kernels. **Done on 5.15, 6.8 and 6.18**. see [how](tail-calls-and-subprograms.md)

## M9

**Milestone:** Bounded loops: natural-loop detection, canonical-shape emission, bound analysis (native loops are available at the 5.15 floor, so no unrolling needed)

**Done when:** A counted loop passes on both kernels; an unbounded loop is a compile error. **Done on 5.15, 6.8 and 6.18**; canonical emission (a constant exit on a loop bounded by a range) turned out to be needed for 5.15. see [how](loop-bounds.md)

## M10

**Milestone:** CO-RE: relocation records and access strings on the generated kernel types (P3, phase 5), bitfields

**Done when:** The same binary passes against 5.15 and 6.8 BTF using the existing resolver. **Done**: one compiled object, built once, reads the same `task_struct` fields correctly on 5.15, 6.1, 6.6, 6.12, 6.18 and 7.0 (each kernel's own BTF, through the loader's resolver), and its relocations resolve to what clang's twin gets; the field kinds the generator emits are listed in [Open items of the compiler](open-items.md). Not done: BTF-pointer direct loads (fentry) and context field reads

## M11

**Milestone:** Global data and event output: `.data`, `.rodata`, `.bss`, `static readonly` to `.rodata`, ringbuf

**Done when:** A program with config constants and ringbuf events works end to end. **Done on 5.15, 6.8 and 6.18**. see [how](ring-buffer-events-and-constants.md)

## M12

**Milestone:** Verifier diagnostics: process logs through `line_info`, translate common rejections into advice

**Done when:** A deliberately broken program yields an actionable C#-line error. **Done on 5.15, 6.8 and 6.18**. see [how](verifier-messages.md)

## M13

**Milestone:** MSBuild integration: target runs after `csc`, incremental, emits the object next to the assembly, optional kernel verify (locally through the container/QEMU harness, and in CI)

**Done when:** `dotnet build` produces a loadable object; unchanged builds skip work. **Done**; the verify step runs on 5.15 (Live kernels, through `dotnet nbpf`), 6.8 and 6.18, and the build tests are not in the 5.15 job. see [how](msbuild-integration.md)

## M14

**Milestone:** Hardening: negative suite, golden outputs, an IR interpreter for fuzzing allocator and encoder, kernel-selftest programs as shape tests

**Done when:** Suite runs in existing CI without new infrastructure. **Done:** golden outputs, fuzzing, selftest shapes and the review of the negative suite. see [how](../testing/compiler-tests.md)

M0 to M6 is the first usable slice. Pause and review the plan at M6: by then
the real shape of the verifier problems is known.
