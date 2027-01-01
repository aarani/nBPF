# Testing the compiler

## Approach

- **Oracles:** each fixture also exists in C, compiled by clang. Compare
  disassembly shape, parsed ELF and BTF structure, verifier verdicts, and
  `PROG_TEST_RUN` behavior.
- **Matrix:** 6.8 container and a new 5.15 kernel in CI. The 5.4 job runs the
  loader suite, and of the compiled-program tests only the checksum and the
  tunnel key ones.
- **Negative tests:** one per diagnostic.
- **Golden files:** emitted instructions per fixture.
- **Fuzzing (M14):** random IR programs through an IR interpreter and through
  the compiled output.
- **Selftest import:** selected programs from the kernel's
  `tools/testing/selftests/bpf` as verifier-shape tests.

## Loading in a kernel

- **Where the tests live.** `tests/Nbpf.Compiler.Tests`, in `KernelXdpTests` and `KernelProgramTests`, with
  `[KernelFact]` and `[KernelTheory]` (skipped, not failed, off Linux, without BPF privileges or without the
  program type). It already compiles the fixtures and sees `Nbpf.Core`'s internals, so no second project was
  needed. `eng/test-linux.sh` takes `TEST_PROJECT` to run them in the container, and `eng/qemu-test.sh` the
  same, so one script serves both kernels.
- **What is compared.** Every fixture object is compiled, loaded by `BpfObject.Load` (so the verifier reads it) and run
  with `BPF_PROG_TEST_RUN`. The XDP counter is compared with clang's object of the same program on 11 frames and on
  every truncation from 14 bytes of three frames (the kernel's floor for test-run input), with the same action and the
  same drop count.

  The other fixtures have no clang twin, so a C# model is the oracle: odd-offset struct reads on 200 random frames, 64-
  and 32-bit fetch-add with wraparound, a struct filled field by field and passed by reference, three
  `.data`/`.bss`/`.rodata` globals patched and updated through 91 runs, and a new `Subprograms` fixture whose values (a
  map-value pointer among them) are held across three BPF-to-BPF calls.
- **Result on 6.8.12** (Apple `container` with the repository's kernel): all 26 kernel tests pass, and the
  whole compiler suite passes in the container (274 tests, none skipped). The two M4 assumptions hold there:
  the verifier accepts the variable-offset packet read, and R6 to R9 survive a BPF-to-BPF call.
- **Result on 5.15.227** (QEMU on a GitHub runner, Live kernels run of 2026-12-20): the kernel built
  first time from the pinned tarball and config; the same 26 kernel tests pass (34 tests with the host-side
  `KernelSurface` ones the filter also matches), none skipped, and so does the loader suite (339 of 339). The
  5.4.302 job in the same run passes its loader suite unchanged (327 passed, 12 skipped, as before). Nothing
  that 6.8 accepts was rejected by 5.15, so no verifier-difference regression test was needed.
- **The harness can fail.** Loosening the packet bounds check by one byte (`size - 1`) makes the real
  verifier reject the XDP object (`invalid access to packet, off=12 size=2`), so the tests are not passing
  vacuously.
- **CI.** The `linux-tests` job of `ci.yml` runs the kernel tests on the runner's own kernel.
  `live-kernels.yml` gains a 5.15.227 job (QEMU, x86_64) that also runs them; 5.4 still runs the loader
  suite only. `eng/build-kernel.sh` has the 5.15.227 pin (bullseye toolchain, like 5.4).
- **Not claimed.** The 5.15.227 tarball's sha256 was read from the cdn.kernel.org mirror without checking the PGP
  signature of `sha256sums.asc`; the build verified the download against it, which is the check that ran. The 5.15 run
  is of the QEMU x86_64 kernel and the 6.8 run of an arm64 one, so the two differ in architecture as well as version.
  CI's clang oracle step has still not run.

  Programs were loaded without BTF, so the kernel had not read our BTF or `.BTF.ext` (it does since
  [#42](https://github.com/aarani/nBPF/issues/42)). Only `PROG_TEST_RUN` is used: nothing is attached to an interface.
  At M6 only XDP programs existed in the surface, so no other program type was covered (TC, tracepoints and kprobes came
  later).

## The 5.15 floor

The compiler's floor is 5.15, and until now it had only run on 6.8 and 6.18 (arm64, in Apple's `container`). The first 5.15 run of M8 to
M13 (the Live kernels job, QEMU x86_64) failed 14 tests in three groups, and it took five runs to settle; the last, Live kernels run [50627166143](https://github.com/aarani/nBPF/actions/runs/50627166143), is green:
the loader suite 339 of 339, the compiled-program step 202 of 203 (one is the probe dump, skipped), and 5.4 too.

- **A verifier that cannot decide a branch against a range in a register.** `for (i = 0; i < (n & 31); i++)` compares
  the counter with a register holding the range 0 to 31. 6.8 and 6.18 decide that branch from the ranges; **5.15 decides
  a branch only when one side is a constant**, so it kept exploring "stay in the loop" as the counter climbed (12,203 in
  its log) until it gave up at 8,192 jumps.

  The other loop shapes passed because they compare with constants. The fix is `LoopGuards`: when the analysis proves a
  bound but the limit is not a constant, the loop gets a second exit that compares the counter with the largest the
  limit can be, which any verifier can decide. It cannot change what the program does (the original test is already
  false there), and it is emitted whatever the target.

  Guarded `Clamped` and `Checked` programs are run in the interpreter for all 256 first bytes against the kernel tests'
  models, and a constant one too small is caught by four tests.
- **What XDP may call on 5.15 is less than on 6.8.** The 5.15 probe is in `eng/helper-probes`: XDP there has 58 helpers against 6.8's
  87, with no `bpf_get_current_cgroup_id` or `bpf_get_current_ancestor_cgroup_id`. `HelperCalls` called the latter and failed. The default
  target now refuses what its kernel refuses (`NBPF5002`/`NBPF5003`), `HelperCalls` uses `bpf_redirect`, which XDP may call on all
  three, and the tests that show the *kernel's* refusal (`RefusedHelper`) use `--no-helper-check`.
- **How 5.15 words a refusal.** A walk that runs out of budget leaves precision-backtracking lines and register-state dumps after its
  last instruction, not a reason; and a log that fills up makes the kernel return **ENOSPC in place of whatever it refused with**, the log
  holding the start of the walk. The translation ignores those lines, takes an E2BIG as "the verifier gave up", and takes an ENOSPC refusal as
  the likeliest case of the same (worded as such). `BpfProgramTooLargeException` now shows the end of the log and an 8 MB buffer is asked for
  on E2BIG.
- **A race in a loader test.** `Native_xdp_on_a_veth_drops_and_counts_until_detached` (the link variant) sent one frame right after the XDP
  link was closed and failed once on 5.15: closing a link is not synchronous, so that frame could still meet the program. It now resends until a
  frame gets through, then checks the count stops growing. That is a hypothesis about the race, not a reproduction; it has passed since.
- **Not covered by the 5.15 job.** `VerifierDiagnosticsTests` ran there, but `BuildIntegrationTests` (including the verify step of the build) did
  not.

## Hardening: goldens, fuzzing, selftests, negative tests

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
