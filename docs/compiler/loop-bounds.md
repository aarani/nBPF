# Loop bounds

- **The verifier first.** Before writing any analysis, 14 loop shapes were compiled as they already were and loaded on
  6.8.12 and 6.18.64: constant, masked, checked-before, counting down, stepping by seven, 64-bit, nested, with a call in
  the body, a data-dependent `while` with a step cap, reading a packet byte per iteration, and one with more live values
  than registers (so the counter is spilled to the stack).

  **Every bounded one was accepted as emitted** on those two kernels, so "canonical-shape emission" looked unnecessary
  and was dropped. **That was wrong for 5.15** (below).

  The three unbounded ones were refused: a counter bounded only by a 32-bit packet value and a constant two million both
  with E2BIG (the verifier's budget of a million processed instructions), and a `while (true)` that ends on packet data
  with E2BIG on 6.18 but EFAULT on 6.8.

  The loader reports an E2BIG on load as "Program too large: N instructions", which is wrong for this case (it is the
  verifier's complexity budget, not the program's size); a note for M12.
- **What the compiler decides** (`LoopChecker`, after the IR is built, for every function). It finds the natural loops
  (a back edge into a block that dominates its source; a jump into the middle of a loop is refused), then proves a trip
  count for each or reports **NBPF6001** at the loop.

  A loop is bounded when an exit branch that runs on every iteration (it dominates every back edge) compares an
  induction variable, a header phi that moves by the same constant on every back edge from a start the analysis can
  range, with a value whose range is known.

  Counting up or down, strictly or not, signed or unsigned, 32 or 64 bits, bytes and shorts that wrap included, `!=`
  with a constant start and limit, and a `do`/`while` that tests the incremented counter (whose body runs once more,
  unless the first step wraps).

  A limit is known when it is a constant, masked (`n & 31`), a narrow load (a byte or a short), a value an earlier
  branch checked, or an outer loop's counter; a limit that is only as large as its type is no bound. In a signed
  comparison the far end may be negative: after `if (n > 64) return`, `i < n` and `for (i = n; i > 0; i--)` run at most
  64 times, and a negative `n` not at all.

  The limit and the start must still both lie inside `int`, and the counter must not wrap. A counter that starts from
  such a value gets a constant exit on the start's range too. Compared as unsigned, a negative value is a huge one and
  bounds nothing.
- **Then the budget** (**NBPF6002**): the verifier walks the iterations one after another, with a budget of one
  million instructions. The cost of a program is its IR instructions weighted by how often each block runs (the
  product of the bounds of the loops around it), with each called function's cost added at its call sites. It counts
  fewer instructions than the verifier does, so a program it refuses is one the verifier would refuse; one it passes
  can still be too big.
- **The constant exit (`LoopGuards`).** 6.8 and 6.18 decide `for (i = 0; i < (n & 31); i++)` from the register's range, but
  **5.15 decides a branch only when one side is a constant**, so it kept exploring "stay in the loop" until it gave up at
  8,192 jumps. When the analysis proves a bound but the limit is not a constant, the loop gets a second exit that compares
  the counter with the largest the limit can be, which any verifier can decide. It cannot change what the program does (the
  original test is already false there), and it is emitted whatever the target. Guarded loops are run in the interpreter
  for all 256 first bytes against the kernel tests' models, and a constant one too small is caught by four tests.
- **Escape hatch.** `CompilerOptions.CheckLoopBounds` / `--no-loop-check` turns both checks off, to see what the
  verifier says: a loop the compiler cannot prove bounded can still be one the verifier takes.
- **How it is checked.** On **6.8.12 and 6.18.64**: each of the 11 bounded shapes runs in the kernel on 10 inputs
  against a C# model of the same loop (110 cases), and a packet loop on 6 frame lengths; the three refused shapes are
  compiled with the check off and refused by both kernels, so the errors are not spurious.

  On the host: negative fixtures with the expected lines marked (`LoopBounds` holds accepted and refused loops side by
  side, among them byte counters that wrap, `!=` a variable, a limit from a map value, a loop bounded by a parameter of
  its callee, and a counter whose test only runs on some iterations), and the exact trip count of each loop.

  Mutations that make a test fail: a bound off by one, the wrap check removed, a type-wide limit accepted as a bound, an
  exit that need not run every iteration.
- **Not done, and refused although the verifier would take them.**

  A counter that does not move by a constant (`i *= 2`), a loop bounded only by a parameter of its function (a callee is
  analysed alone, whatever its callers pass), a bound the analysis cannot range (the result of a call, an arithmetic mix
  it does not model), several conditions where each alone leaves the loop unbounded, and loops with no counter that end
  on data (a linked-list walk): each says so at the loop, and `--no-loop-check` is the way through. The budget estimate
  has only been compared with the verifier on the cases above.
