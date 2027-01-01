# What the compiler optimizes

The compiler makes a program smaller and cheaper where that changes nothing it does. The passes are in
`src/Nbpf.Compiler/Optimization` and run on the IR after every check (packet bounds, null checks, restrictions) has
judged the program as it was written. The header reads and the dead stores run before the stack is counted, since a
header that is read where it lies takes none; the rest run after the loop check and the stack's count, so that those say
the same of a program with the optimizer and without.

`--no-optimize` (`-p:NbpfOptimizePrograms=false`, `CompilerOptions.Optimize`) leaves them out and writes the plain
translation, to tell the optimizer's work from the program's when a verifier refusal or a wrong answer has to be
explained. `Goldens/sizes.tsv` records what the passes buy ([testing the compiler](../testing/compiler-tests.md)).

## A header is read where it lies

`HeaderReads`. `p.TryRead(out Iphdr ip)` checks that the header is in the packet and copies it to `ip`; the plain
translation then reads `ip`'s fields from the stack. Where the program only reads fields, the copy is not made: the
`TryRead` becomes the check alone and each field is loaded from the packet, through the pointer the check compared (the
cursor's own register at a constant offset, as clang's code does; the register the sum was made in at a variable one).
The local takes no stack, so a parser's frame is what its map calls need.

- **When.** The local's address goes nowhere: each use of it is the destination of a whole `TryRead` or a load of some
  of its bytes. And each load finds, on every path to it, the bytes of one `TryRead` that succeeded (the branch on its
  result is what says so), with nothing since that may have changed or moved the packet. A load on the path where the
  read failed finds the zeroes `default` left, and is the constant 0.
- **What may change the packet** (`PacketWrites`): a store through a pointer that may be into it; a helper the kernel
  lists as changing packet data (`HelperTable.ChangesPacket`, generated) or one that writes into it where it is
  (`bpf_xdp_store_bytes`, `bpf_skb_ecn_set_ce`, `bpf_dynptr_write`: the verifier keeps pointers across these, so the
  kernel's list does not have them, and they are named by hand); a helper or kernel function handed a pointer that may
  be into it; any call of a kernel function (nothing in BTF says what one writes); a call of a function that does any of
  these, or that is handed a callback that does.

  A map lookup, an update and a store to a map value are none of these, so the usual parser (read a header, look
  something up, read more fields) copies nothing.
- **Which pointers may be into the packet.** Not what `PtrKind` says: a checked pointer is a "map value" whatever
  returned it, and a function's pointer parameter is "mixed". A pointer is followed back to what made it (a stack
  address, a global, a map lookup and a helper's result are not the packet; `ctx.Data`, `RefAt`, a kernel function's
  result and a pointer read back from memory may be), and a function's parameter may be into the packet if some call
  passes one that may. That is why `Read(Packet p, ref ParsedPacket r)` writing through `r` keeps no copy when every
  caller hands it a map value.
- **A field read after the packet may have changed is saved when the header is read.** A load that does not qualify has
  to read what the header was then, whatever was written to the packet since. Only the fields such loads read are saved:
  each is loaded from the packet where the read succeeded and is zero where it failed, into a local of its own size. The
  loads that do qualify still read the packet, and the header is not copied.

  What is saved is then a value like any other: with nothing in the way it [stays in a
  register](#a-value-in-hand-is-not-computed-or-loaded-again) and takes no stack, and across a call it waits in its four
  or eight bytes. `HeaderReads.AfterAWrite` copied the twenty bytes of an IPv4 header for one four-byte field.
- **The whole copy stays** where the local's address is needed (it is handed to a map or a helper), where the read's
  result is kept for later and not branched on where the read is made (there has to be a place reached only when it
  succeeded, and one only when it failed), or where two fields that are read late share some bytes and not all.

- **Why the moved read is the same read.** It uses the cursor and the offset the `TryRead` used. The `TryRead` is on
  every path to the load, so none of what those were computed from can have been computed again in between; and the
  verifier has the range on the pointer's register from the `TryRead`'s own comparison, which a covered `RefAt` already
  relied on.

The `HeaderReads` fixture has a program for each of these, run in a kernel with the optimizer and without it
(`KernelHeaderReadTests`) and held to the same answers: a program reads from its local what the header was when it was
read.

## A place in the packet is the checked pointer and an offset

The selector. A field of `RefAt<T>(n)` at a constant `n` is `*(data + n + field)` on the cursor's register, with no
pointer made for it, and the check of a constant offset computes only the limit it compares.

## A value is the simpler value it equals

`Simplify`, the last pass on the IR, after the loop check, which reads a loop's bound off the very mask this may remove.

- A mask or a narrowing that cannot change its operand is the operand: `(byte)(x & 15)`, or the `& 0xf` of a byte
  shifted right by four, which is how a generated bit-field getter reads. `ValueRanges` says what a value can be, from
  how it is computed: a byte loaded is at most 255, masked with 15 at most 15, times four at most 60. This pass
  concludes nothing from a comparison the program made; the selector does, below.
- A store of one or two bytes stores the value before it was masked or narrowed down to what the store writes anyway
  (`r.Tags++` on a byte).
- A byte swap compared for equality with a constant is the value compared with the swapped constant: `eth.HProto ==
  EtherType.Ip` loads two bytes and compares them with `0x0008`, as clang's code does. A 16-bit swap only where the
  operand is 16 bits already; a swap compared with anything that is not a constant stays.
- A conversion or a byte swap of a constant, and arithmetic on two, is a constant, so that it is an instruction's
  immediate (`data + sizeof(Ethhdr)` adds 14; it loaded 14 into a register first; `NetworkOrder.ToNetwork(0x7f000002)`
  is stored swapped). Adding or shifting by zero and multiplying by one are the value.
- A byte swap of a byte swap of the same width is the value (`NetworkOrder.ToNetwork(ip.Saddr)`, where the getter had
  swapped it to read it).
- A narrowing of a narrowing that kept the same bits is one narrowing, and a load that extends a sign which its one use
  narrows or stores away again is the plain load: `(ushort)(short)field` was two shifts and a mask after the load.
- A divisor that folds to zero stays in a register: the verifier refuses a division by the immediate 0, and by a
  register that holds 0 it is defined.

## A packet offset the verifier can bound is not compared first

The selector. A variable offset is compared with the largest packet offset before it moves a packet pointer, because the
verifier refuses an unbounded one. Where the verifier works the bound out for itself the comparison is not made: `14 +
ip.Ihl * 4` is a nibble times four plus fourteen.

This uses the stricter reading of `ValueRanges`, which holds only what every supported verifier follows: loads, masks,
shifts by constants, sums, and a product of two values of 16 bits or less. It knows nothing of a remainder or a
quotient, and before Linux 6.8 nothing of a byte swap's result, so an offset made with those is still compared.

The selector asks with the function in view, which adds two things (`FlowFacts`), each only as far as every supported
verifier follows it in the same instructions:

- **A comparison the program made.** After `if (n > 64) return`, `n` is at most 64 wherever that branch was decided on
  every way there. The comparison has to be one the verifier learns from: of a 32-bit value with a constant, unsigned (or
  signed, of a value that cannot be negative), and the branch's own instruction, so that it is one conditional jump on
  the register `n` lives in.

  The verifier narrows that register and nothing else. So a sum made from `n` before the comparison learns nothing
  (`var offset = 18 + n; if (n > 64) return;` keeps the compiler's comparison of `offset`), nor does a value compared
  with another value (verifiers before 6.8 learn nothing there). Two reads of one field count as one value where
  [they are one load](#a-value-in-hand-is-not-computed-or-loaded-again), and otherwise the second is a value the
  comparison said nothing about.
- **A counted loop.** Where a loop's exit test, run on every round, compares with a constant a counter that starts at a
  constant and moves by a constant, the verifier walks the loop with the counter's exact value, and leaves when the
  program would. The counter is then at most what it reaches, and a value that grows by a bounded amount a round (the
  parse's offset, four more for each VLAN tag) at most its start and that many amounts. The rounds are counted by walking
  the counter in 32 bits, as the machine does.

  Not in a loop that calls a kernel function: round an iterator's `next` a verifier forgets what it knew of the values
  that changed, and nothing in BTF says which kernel function is one.

**A value kept on the stack.** The verifier narrows a register, not the slot a spilled value waits in: a spilled value
is compared in a scratch register, and reloaded as wide as it was stored. Whether a value is spilled is known only after
allocation. So the allocator is told which values something was left out for and counts the reads that were left out as
reads, which keeps them in registers where it can; and if one is spilled all the same, the function is selected again
without that comparison's word, until none is. `CheckedOffsets.KeptAcrossACall` has five such values across a call: the
ones that kept a register are not compared again, the ones on the stack are.

**A mask a comparison left nothing for** is not made either (`if (n > 63) return; ... n & 63`), nor a narrowing to a
byte or a short of a value a comparison put in range, nor the `& 31` C# gives a shift by a loop's counter that stays
under 32. Only on the verifier's reading, since a mask is often written for the verifier: it goes where the verifier has
the bound without it.

The `CheckedOffsets` fixture has a program for each of these; it loads on every kernel of the matrix and answers, in a
kernel and in the tests' interpreter, what a model in C# says, optimized and not (`KernelCheckedOffsetTests`,
`OptimizerTests`).

Nor is the comparison skipped, on any of this, in a function the kernel calls back (`bpf_loop`,
`bpf_for_each_map_elem`): there a verifier from Linux 6.8 forgets between rounds what it knew of a scalar it did not
need exactly. No program can get a cursor into a callback
today (its context is an unmanaged struct, and a cursor and every program context are ref structs, which C# does not let
one hold), so this is a rule for the day one can; a test holds both.

## A function goes where it is called

`Inliner`. A `static` method a program calls is a BPF-to-BPF call in the plain translation. The optimizer puts the body
where the call was, so that the call, the moves of its arguments and the registers kept across it are not paid for, and
so that the passes after it see across what was a call: a header read in the caller and used in the callee, a local of
the caller that the callee fills through a reference. clang does the same; its build of the packet parser is one
function.

- **Which.** A function that no program calls from more than one place, whatever its size, and a short one wherever it
  is called. The places are counted for each program by itself, along every chain of calls from it, because a program is
  loaded with its own copy of each function it calls: `Read`, called once from each of two programs, is in both of them
  either way, and inlined it is in neither a second time.
- **Only where it is measured not to cost.** The caller is compiled as it is and with the call inlined, and the call is
  inlined if the caller is then no more instructions than it was (with the callee's added, where the callee is no longer
  in the program) and no chain of calls from it needs more stack. Nothing smaller than the backend itself says this:
  what an inlined body costs is mostly how the registers then fall, since more values are alive at once in one function
  than in either of two.
- **The stack.** A callee's locals become locals of the caller, for as long as the caller runs. Two functions called
  one after the other took turns on the stack, and inlined they would lie side by side, so two functions with large
  frames stay calls. That is part of what is measured, and it is why the pass runs after the header reads have taken
  away the locals they make unnecessary.
- **Which not.** A function the kernel calls back (its address is taken), and one marked
  `[MethodImpl(MethodImplOptions.NoInlining)]`, which says in C# what it says here. The fixtures that are there for
  BPF-to-BPF calls are marked so, as their C originals are `__noinline`.
- **When.** After every check, the loop check and the stack's count included, so that a program is accepted or refused
  the same with the optimizer and without: a loop bounded by a parameter is refused although the argument, once inlined,
  would be a constant. The callee's instructions keep their C# lines, which is what the verifier's log is read by.
- **A callee's local that it reads before writing all of it** is zero when the callee starts, as C# says a local is.
  That was the fresh frame of a call, and is a zeroing where the body starts, since the body may be in a loop.

A function nothing calls any more is not in the object. The `InlinedCalls` fixture has a program for each of these; each
answers as its plain translation does, in a kernel (`KernelInlinedCallTests`) and in the tests' interpreter, and the
fuzzer's programs, which call one another, go through the pass.

## Loops

Four things, each about time and not size.

- **A short loop over a packet is written as its rounds** (`LoopUnroller`). A loop that reads the packet at an offset
  its counter gives checks a variable offset in every round: the pointer has to be made, and compared, before anything
  is read. Round by round the counter is a constant, so each offset is one, each check is the cheap one of a constant
  offset, and the counter, its step and the loop's test are gone. clang does the same.

  Which loops: one with no loop inside it, that the verifier walks with an exact counter for a known number of rounds
  (the [counted loops](#a-packet-offset-the-verifier-can-bound-is-not-compared-first) of `FlowFacts`), at most 32 of
  them, in which a packet check or a place in the packet takes its offset from such a counter. Other loops stay loops:
  unrolled they would only be longer.

  This trades instructions for time, so it is bounded. The function is compiled with the loop and with its rounds, and
  the rounds are kept if they are at most 96 instructions more and the stack no deeper. It is the one thing the optimizer
  does that can make a program longer than its plain translation: `LoopOverPacket.Run`, twenty rounds of one byte each,
  is as long as clang's build of it.

  How: the loop's blocks are copied once for each round. In a copy the counters are their constants, the loop's test is a
  jump (on, or out in the copy after the last round), and what a round left for the next is what the copy before it
  computed. A value of the loop that is used after it is, there, the value of whichever copy was left: a phi where more
  than one can have been.
- **A branch on what is known is a jump** (`Branches`). In a round the counter is a constant, so `if (i == 0)` is
  decided, and the side that is not taken goes with everything only it led to. The same for a branch on a value that a
  stored constant was read back as.
- **What a loop computes the same in every round is computed before it** (`LoopInvariants`): a computation on values
  from outside the loop, the packet's ends where nothing in the loop can move the packet, a field read through the
  context pointer, a checked map value or a local where nothing in the loop can write it.

  It goes to the end of the one block that leads into the loop, and then runs even when the loop would not have computed
  it, so only what cannot fail is moved: arithmetic, which in BPF cannot, and those loads. A load from the packet needs
  its check first, and the check is in the loop. A computation on a value that a branch in the loop compares stays where
  it is, since the verifier knows more of that value after the comparison.

  It costs no instruction, but a value kept for the whole loop takes a register for the whole loop: the function is
  compiled both ways, and the values are moved if it is then no more instructions and no more stack.
- **A loop's test is written at the bottom** (`LoopLayout`, after allocation). A `for` or a `while` has its test at the
  top in the plain translation: the test jumps out when it fails and the end of the body jumps back to it, two jumps for
  every round. With the test written after the body, the body's end falls into it and it jumps back while it holds: one
  jump a round.

  Which loops: one whose test holds the first time it is made (a counter that starts at a constant below its constant
  limit) and whose test is all its block does. Such a loop is entered at its body, and the test is made for the first
  time after the first round, which is one instruction fewer than the loop had. A loop whose first test is not known
  would need the test written twice, once before the loop, and stays as it is.

  Entering at the body is also what the verifiers of Linux 5.15 and 6.1 need. Their check of the control flow takes a
  loop only where the edge that closes it is a jump; a body that falls into a test which was jumped to from before the
  loop closes it by falling, and they refuse it ("back-edge from insn 49 to 50").

  The blocks of the loop are written together, the test last, and the blocks written among them that are not of the
  loop (where a `break` goes) after it. An order is taken only if it is no more instructions than the one it replaces,
  counted as the emitter will write them.
All four are held to the plain translation by the tests' interpreter and in a kernel (the oracle pairs, which include
the loop over a packet and the parse), and the fuzzer writes every loop it can as its rounds, not only the ones over a
packet.

## A value in hand is not computed or loaded again

`CommonValues`, after the loop check (so that it says the same of a program either way) and between two runs of
`Simplify`. One question for both: is what this instruction would give already in hand, on every way here, with nothing
since that could have made it something else? It is answered for all blocks at once, forward, a block starting with what
the blocks that lead to it agree on.

- **A field read twice is loaded once.** `ip.Ihl` three times in the parse is one load, and the six TCP flags one byte.
  A load finds what an earlier load of the same bytes found unless something in between may have written them: a store, a
  zeroing, an atomic operation or a `TryRead` into bytes that may be the same ones.
- **A field read back is the value that was stored.** `r.L4 = ip.Protocol; if (r.L4 == 6)` compares the value, narrowed
  as the load would narrow it when it is stored in fewer bits than it has.
- **Where ways meet.** A place that holds one value on one way and another on the other (`r.L4` set in the IPv4 branch
  and in the IPv6 one) holds, after they meet, a phi of the two, which is made only if a load then reads it. Round a loop
  too: a field added to in every round is the phi of what it was and what the last round stored, and only the stores are
  left.
- **The packet's ends are loaded once.** `ctx.Packet`, `ctx.Data` and `ctx.DataEnd` are loads of the context, and two
  of them with no call between are the same pointers. One pair then serves every check made through them, which is what
  the verifier gives the checked range to: all the pointers made from one load.
- **A value computed twice is computed once**: a sum, a mask, a shift, a conversion, a byte swap of the same operands.
  Not a comparison, which the selector wants next to its branch, and not a computation on constants alone, which
  `Simplify` folds (two constants are cheaper than one kept in a register).

What is the same place: a local at an offset, or the same pointer (by what it is computed from) at an offset. Two
different pointers may be one place, unless one is into the packet and the other cannot be, which is
[`PacketWrites`](#a-header-is-read-where-it-lies)' answer: a store to a map value between two reads of a header field
does not part them. A local whose address was handed on may be anywhere a pointer points.

Three things end what is in hand:

- **A call** (of a helper, a kernel function or a function of the program), for everything but what is known of a local
  whose address was never handed on. A call may write anywhere else; and a value kept for after a call needs one of the
  four registers a call keeps, or the stack, which costs more than computing or loading it again.
- **A call written in between**, even where no way from the first to the second goes through it. The allocator gives a
  value one stretch of the order the blocks are written in, so a value taken from before such a call would be kept
  across it all the same.
- **A branch that compares a value**, for everything computed from that value. The verifier narrows a register at such
  a branch, so a sum made after it has a bound that the same sum made before it has not, and a program that computes it
  again after its check may be relying on that.

Only values of 32 and 64 bits: a pointer read back from memory is another pointer to the verifier, with its own checks to
pass. The `RepeatedReads` fixture has a program for each of these; each answers as its plain translation does, in a
kernel (`KernelRepeatedReadTests`) and in the tests' interpreter.

## A write nothing reads is not made

`DeadStores`. A local is read by the loads of it and by whatever its address is handed to; once the address has been
handed on, on some path to a point, the local counts as read from there on. A store or a zeroing with no such read after
it on any path is removed, and a local left with no use takes no stack.

The zeroes a failed `TryRead` leaves in its local are not written when nothing reads the local on that path, which is
nearly always: the program returns there.

## A copy is not made between registers that are never needed together

`Coalescer`, on the machine code before allocation. The selector gives every value a register and copies into it: the
left operand of a two-address operation, the value a phi takes on each edge, a 32-bit value widened. Two registers that
never hold a needed value at the same time become one, and the copy nothing: `r9 = r6; w9 += 4; ... r6 = r9` round a
loop is `w6 += 4`.

Before that, a 32-bit move, which exists to clear the upper half of a register, is made a plain copy where the upper
half is clear already (every write of the source is a 32-bit operation, a load of four bytes or less, a byte swap to 16
or 32 bits, or the 32-bit result of a function of the program, which every return of such a function leaves clear) or
where the upper half is not needed afterwards.

The second is liveness of upper halves: going backward, a register's upper half is needed where all 64 bits of it are
read (64-bit arithmetic whose own upper half is needed, a 64-bit comparison, an address, an 8-byte store, an argument)
and no longer where the register is written or its upper half shifted out. That is what `w1 = w1` was.

A `wN = wN` that is still in a listing is a real truncation: a 64-bit value (a helper's result, a field of a tracing
context) made 32 bits and then read whole, by a return or as an argument. A test proves each of them needed, and each
`&= 0xff` and `&= 0xffff`, over all the paths of its function (some write that reaches it can set the bits it clears,
and for a move something afterwards reads all 64), and fails on one it cannot prove.

## Registers

`RegisterAllocator`. The [plain translation's allocation](backend-and-object-writer.md) is as M4 built it; the
optimizer's differs in this:

- R0 and R5 are registers like the others, for values no call is in the way of, when that leaves nothing to spill.
  Where they are kept aside for the reloads of spilled values, what a call returned, and what the function returns,
  still stays in R0 where no instruction in its way touches a spilled value.
- A value is given the register it will be needed in where that is free: the one a parameter arrives in, the one an
  argument is passed in, R0 for a call's result and for the return value, and the register of the value it is a copy of.
  A free register that a value starting soon is needed in is left for it. So `r1 = r0; if r1 == 0` after a lookup is
  `if r0 == 0`, and arguments are computed where they are passed.
- A value that has no register for its whole life is not on the stack for all of it. Where it is used it is reloaded
  into whatever register holds nothing there (one a call keeps, if there is one, so that it is still there after a
  call), and it stays in that register for the uses that follow, until the register is written. And R0 and R5 are given
  to values like any other register where every such reload still has a register to go through.

  Whether that comes out shorter depends on how the registers then fall, so a function that spills is compiled three
  ways (through R0 and R5 at each use, as the plain translation does; through any free register; and with R0 and R5
  given out too) and the shortest is kept.
- What is spilled is what is read and written in the fewest places, not what lives longest (the parse's record pointer
  was spilled and reloaded for every field it wrote). Spilled values that are never alive together share a slot. A
  reload into a register that still holds the value is not made, nor a store to a slot that nothing reads before it is
  stored to again, and slots left unused at the far end of the frame are given back (`SpillReloads`).

## Blocks that are the same instructions are one block

`BlockMerger`, after allocation. Four `return XdpAction.Pass` are one `w0 = 2; exit`, at the place of the last of them
so that the jumps to it go forward; a block that ends as a whole exit block reads jumps there for its end; a block that
is only a jump is skipped. Not in a function of more than 32,767 instructions, where a jump to a shared block might not
reach.

## Selection

A byte swap and the conversions copy their operand without clearing an upper half the next instruction discards; an
atomic add that does not fetch adds the value's own register.

## How it is tested

`OptimizerTests` holds each rewrite, and runs every fixture's programs in the tests' interpreter as the plain translation
and optimized, to the same answers. It fails when optimizing makes a program, with what it calls, larger or its stack
deeper than the plain translation; the one exception it names is a loop over a packet written as its rounds, and that by
no more than the unroller's bound. The fuzzer runs every random program through the passes and against the program left
alone (`OptimizerFuzzTests`). In a kernel, the oracle pairs and the fixtures of the passes (`HeaderReads`,
`CheckedOffsets`, `RepeatedReads`, `InlinedCalls`) run both ways, and the [timing table](../testing/compiler-tests.md)
has the plain translation's time beside the optimized one and clang's.

## What is left as it is, and why

Each of these is a line the passes above draw, not something waiting to be done.

- **A loop that does not walk the packet stays a loop**, and so does one of more than 32 rounds: written out it would
  only be longer.
- **Nothing is kept across a call** by the pass that takes a value already in hand: the value would need one of the four
  registers a call keeps, or the stack.
- **A function that a program calls from two places stays a call** unless it is as short as the call, and so do
  functions whose locals would add up in the caller's frame.
- **A load from the packet is not moved before a loop**: its check is in the loop.
- **A pointer read back from memory is read again**: to the verifier it is another pointer, with its own checks to pass.
- **A header's copy stays whole** where its address is needed, or where the read's result is not branched on where the
  read is made.
