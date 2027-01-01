# Testing the compiler

The approach: each fixture also exists in C, compiled by clang, as an oracle (disassembly shape, parsed ELF and BTF,
verifier verdicts, `PROG_TEST_RUN` behaviour); one negative test per diagnostic; golden instruction output; random IR
programs through an interpreter and through the compiled output; selected kernel selftests as verifier-shape tests. The
kernels they run on are in [testing strategy](testing-strategy.md).

## Loading in a kernel

- **Where the tests live.** `tests/Nbpf.Compiler.Tests`, in `KernelXdpTests` and `KernelProgramTests`, with
  `[KernelFact]` and `[KernelTheory]` (skipped, not failed, off Linux, without BPF privileges or without the
  program type). It compiles the fixtures and sees `Nbpf.Core`'s internals. `eng/test-linux.sh` takes `TEST_PROJECT` to run them in the container, and `eng/qemu-test.sh` the
  same, so one script serves both kernels.
- **What is compared.** Every fixture object is compiled, loaded by `BpfObject.Load` (so the verifier reads it) and run
  with `BPF_PROG_TEST_RUN`. The XDP counter is compared with clang's object of the same program on 11 frames and on
  every truncation from 14 bytes of three frames (the kernel's floor for test-run input), with the same action and the
  same drop count.

  The other fixtures have no clang twin, so a C# model is the oracle: odd-offset struct reads on 200 random frames, 64-
  and 32-bit fetch-add with wraparound, a struct filled field by field and passed by reference, three
  `.data`/`.bss`/`.rodata` globals patched and updated through 91 runs, and a new `Subprograms` fixture whose values (a
  map-value pointer among them) are held across three BPF-to-BPF calls.
- **The harness can fail.** Loosening the packet bounds check by one byte (`size - 1`) makes the real
  verifier reject the XDP object (`invalid access to packet, off=12 size=2`), so the tests are not passing
  vacuously.

## In an editor

The [editor path](../compiler/editor-diagnostics-and-live-skeletons.md) is held to the build: over every negative fixture
and `examples/Mistakes`, a compilation of the sources reports the strings `obj` reports for the built assembly, and each
fixture has one description whether a build, the sources or the sources with bodies stubbed compiled it. Tests with step
tracking and counts say what an edit compiles again.

`eng/editor-smoke.cs`, in CI's `packages` job, runs the C# extension's language server over the tutorial, restored from
the packed packages and not built.

## Goldens, fuzzing, selftests, negative tests

- **Golden outputs.** `tests/Nbpf.Compiler.Tests/Goldens` holds what the `asm` command prints for the fixtures, one file
  per `[BpfObject]` class, and `GoldenTests` compares the compiler's output with it and prints a unified diff.

  A change that alters the instructions on purpose is recorded with `NBPF_UPDATE_GOLDENS=1 dotnet test
  tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests`, and the diff of the goldens is reviewed with the
  change. The listing is the same on every machine: it has no paths or C# line numbers, offsets come from the pinned
  BTF, and it is the same from a Debug and a Release build of the compiler.

  Its input is the IL Roslyn writes, and versions of Roslyn differ in it (the USDT runtime's inlined code did between
  the compilers of SDK 10.0.1xx and 10.0.4xx), so the projects whose IL is compiled (`Nbpf.Kernel`, the kernel types and
  the fixtures) build with a pinned compiler, `src/PinnedCompiler.props`, whatever the SDK.
- **Fuzzing.** `tests/Nbpf.Compiler.Tests/Fuzz` makes a random IR program from a seed, runs it in the IR interpreter,
  compiles it (selection, allocation, encoding) and runs the instructions in the machine interpreter, which is strict
  where the verifier is (registers written before read, R1 to R5 lost at a call, stack accesses aligned and
  initialized).

  The return value, the packet and the map must match, and every instruction must be encoded as the kernel requires (no
  field set that the operation does not use). The programs have both widths of arithmetic, every memory size at any
  alignment, atomics, branches, switches, loops that swap values, more live values than registers, calls, helpers, map
  lookups and packet checks.

  What the machine interpreter runs are frames of 4 KiB, since the 512-byte limit is checked elsewhere and is not what
  this is about. CI runs a fixed range of seeds; a failure prints the seed, the IR and the instructions, and
  `NBPF_FUZZ_SEEDS=<seed or first-last>` replays or widens the run. Pointers in registers are aligned to 8 in the
  generated programs; the misaligned case is [#194](https://github.com/aarani/nBPF/issues/194).
- **Selftest shapes.** `tests/Nbpf.Compiler.Fixtures/Selftests` rewrites programs of the kernel's
  `tools/testing/selftests/bpf/progs` (GPL-2.0, as this repository) at one tag, v6.12, a kernel of the matrix; each
  class names the file and program it follows. **The rule for choosing:** a program is taken for a shape the verifier
  has to prove about what the compiler emits, and one C# can say.

  A part the compiler refuses by design is left out, and the fixture says so: a variable offset into a map value, a loop
  that ends on data (`loop2.c`, `loop5.c`), a loop whose walk is over the compiler's estimate of the verifier's budget
  (`loop1.c` runs to 250, not 300).

  `KernelSelftestTests` loads them, so every kernel of the matrix from 5.15 verifies them, and runs those it can with
  `BPF_PROG_TEST_RUN` or by attaching.

  | Shape | Selftest | Fixture |
  |---|---|---|
  | bounded loops | `loop1.c`, `loop4.c` | `SelftestLoop1`, `SelftestLoop4` |
  | packet access after bounds checks, subprogram calls, stack depth across them | `test_pkt_access.c` | `SelftestPktAccess` |
  | map value bounds (helper writes into parts of a value) | `test_get_stack_rawtp.c` | `SelftestGetStack` |
  | stack spills and fills | `verifier_spill_fill.c` | `SelftestSpillFill` |
  | ring buffer reserve, submit and discard | `test_ringbuf.c` | `SelftestRingbuf` |
  | socket lookup and release (reference tracking) | `test_sk_lookup_kern.c` | `SelftestSkLookup` |
  | tail calls, and tail calls in a subprogram | `tailcall3.c`, `tailcall_bpf2bpf2.c` | `SelftestTailCall3`, `SelftestTailCallInSubprogram` |

- **Negative suite.** `DiagnosticCoverageTests` compiles every class of the negative fixtures and fails when a
  `DiagnosticCodes` constant is raised by none, so a new diagnostic comes with its fixture. The exceptions are listed
  there with the test that raises each: a Debug build (NBPF3005), the two backend refusals no C# reaches (NBPF4002,
  NBPF4003) and the verifier's own (NBPF7xxx, from logs).

  The edge cases are in `EdgeCases.cs`: each way a C# program can reach a rule that the other fixtures did not try.
  Report sites that no fixture reaches are backstops behind the restriction checker, or need a generated type or a
  function too large to write.
