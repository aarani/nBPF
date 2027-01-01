# Verifier refusals at the C# line

- **One set of rules, the loader's and the compiler's** (#246). The log parser, the line map and the advice are in
  `Nbpf.Core` (`src/Nbpf.Core/Verifier`), internal, and the compiler reads them as a friend assembly: `verify` only turns
  the result into a diagnostic.

  `BpfObject.Load` explains a refusal with them, so a program that builds on one kernel and is refused on another says so
  at its line: the `Message` of `BpfVerifierException`, `BpfFeatureUnsupportedException` and
  `BpfProgramTooLargeException` begins with `file(line,col): advice`, and `Explanation`, `SourceFile`, `SourceLine` and
  `SourceColumn` have the parts. An object clang built is explained the same way, from its own line info, in other words
  (below).

  It is worked out on the failure path only, and a part that cannot be (no line info, a log cut off, a rule that fails)
  is left out: the exception is still the kernel's refusal, with its log.

  What the helper advice reads (names, first releases, the measured kernels) is [generated](helpers.md) into
  `Nbpf.Core`. All of it makes `Nbpf.Core.dll` about 90 KB larger: some 30 KB of it the probe measurements, 12 KB the
  helpers' names and releases, and the rest the parser, the line map and the rules.
- **The log, and what the compiler already wrote.** When a program is refused, the verifier's log names an instruction
  of the *linked* program (`6: (79) r0 = *(u64 *)(r0 +0)` then the reason). The object already carries `.BTF.ext` line
  info (M5), so the compiler maps the instruction itself, whatever the kernel was sent.

  The loader says how the program was put together (`BpfInsnSegment`: the program's own run, then each callee, with
  where each came from in the object), the line info says which source line each instruction of a section is, and the
  two together give the line. A test checks every instruction of six linked fixtures, subprogram callees included,
  against the line the compiler itself recorded.
- **Loader changes** (`Nbpf.Core`). `BpfVerifierException`, `BpfFeatureUnsupportedException` (a helper the kernel does
  not offer a program type) and `BpfProgramTooLargeException` now carry the verifier's log, the program's name and its
  segments when the program came from an object. An E2BIG load used to give no log and say "Program too large: N
  instructions" when it usually means the verifier gave up on a loop; it now retries with a log and says so. EFAULT is
  retried with a log too.
- **`verify` command** (`nbpf-compiler verify <assembly>`, Linux only): compiles each object, loads it into the running
  kernel, and prints a refusal as `file(line,col): error NBPF7nnn: advice (the kernel said: ...)`, exit 1; an accepted
  object prints `verified X: N program(s) accepted by kernel R`. It accepts `--target-kernel` and `--no-loop-check`.
  M13 builds on it for the optional verify step, and `verify` also takes `.bpf.o` files (what the build emits).
- **Words for the source.** Some advice names what only a C# program has: `[BpfObject]`, `IsNull`, the packet methods,
  `--target-kernel`, the compiler's diagnostics, and, where the compiler should have prevented the refusal, a request to
  report it. The loader loads anyone's objects, so that advice is for the compiler's alone.

  The compiler names itself in each object it writes, in a section `.nbpf.ident` holding `nbpf-compiler`
  (`VerifierRefusals`), and every other object gets the same diagnosis in words that fit any language, with the kernel's
  reason kept: nothing is guessed from file names. The section is a string table, which libbpf passes over without a
  word; an object `bpftool gen object` links no longer has it, and one written by a compiler older than the mark never
  had it, so both are advised in the general words. `verify` uses the same rules, so it says of another compiler's
  `.bpf.o` what the loader says.
- **The advice** (`VerifierAdvice`, from wording read on real logs) has ten codes: NBPF7001 a refusal with no advice of
  its own, 7002 a helper this kernel or program type does not have (named, with its release, and the program types the
  measured kernels let call it), 7003 a loop the verifier could not finish (infinite, over the budget, or a long run of
  jumps), 7004 a GPL-only helper in a non-GPL object (naming the license), 7005 stack, 7006 a possibly-null dereference,
  7007 something not given back, a ring buffer record or a looked-up socket (reported at the call that took it, from
  `alloc_insn`, which also says which of the two it is), 7008 a context access, 7009 a value used before it was set,
  7010 a packet access that is not proved. The kernel's own words are kept at the end of each message. The loader's two
  calls to helpers that do not exist, put where a CO-RE relocation failed or per-CPU global data could not be made, are
  7001 with advice of their own, not a missing helper.
- **What the real logs taught.** The kernels word things differently (`unknown func` on 6.8, `program of this type
  cannot use helper` on 6.18; 6.18 adds a "would lead to reference leak" line before "Unreleased reference"; the
  register state is `R1_w=` or `R1=`), so each rule matches both. A loop on packet data is refused on both with "The
  sequence of 8193 jumps is too complex", a limit I did not know of, and an uninitialized stack read is accepted for a
  privileged loader, so it is not a refusal to explain.

  From 7.3 a report of several lines follows the reason (`Verification failed: ...`, with the source, the instructions and
  a suggestion). The reason ends where it begins, since it says the same at length and prints kernel addresses, and it
  stays in `VerifierLog`.
- **How 5.15 words a refusal.** A walk that runs out of budget leaves precision-backtracking lines and register-state dumps
  after its last instruction, not a reason, and a log that fills up makes the kernel return **ENOSPC in place of whatever
  it refused with**. The translation ignores those lines, takes an E2BIG as "the verifier gave up", and takes an ENOSPC
  refusal as the likeliest case of the same. `BpfProgramTooLargeException` shows the end of the log, and an 8 MB buffer is
  asked for on E2BIG.
- **How it is checked.** On the host: the parser and each rule on logs captured from 6.8.12 and 6.18.64, both wordings
  of the helper refusal, and the exhaustive instruction-to-line check.

  On **6.8.12 and 6.18.64**: ten hand-assembled refusals (context, uninitialized, stack, null, unknown helper, a helper
  for another program type, an unreleased record, an endless loop, a GPL helper without GPL) are refused by the kernel
  the test runs on and translated to the right code and instruction; compiled C# the kernel refuses is reported at the
  marked line (a helper XDP may not call, a GPL-only helper in a `License = "Proprietary"` object) and the loops are
  reported inside the loop when the compiler's own check is off.

  Mutations that make a test fail: the line map ignoring the offset inside a segment, a callee segment starting one
  instruction late, the log read from its first instruction line, and a rule that never fires.

  The loader's side is checked on the host on compiled and clang-built objects (`LoaderExplanationTests`), and in the CI
  kernels with programs they refuse (`RefusedProgramTests` of `Nbpf.Core.Tests`): loaded by type and by generated
  skeleton, the exception names the line and gives the advice `verify` gives for the same object, and a clang object's
  names its C line.
- **Not done.** The verifier's line is where it stopped, which is not always where the mistake is (it can notice a
  bad pointer where it is used, not where it was made); the message says what it saw. Only these ten kinds have advice;
  a refusal that is a compiler bug (packet bounds, uninitialized registers) says so rather than being fixed here.
  `verify` is Linux-only and loads for real, so it needs BPF privileges.
