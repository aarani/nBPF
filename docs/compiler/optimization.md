# What the compiler optimizes

The compiler makes a program smaller and cheaper where that changes nothing it does. The passes are in
`src/Nbpf.Compiler/Optimization` and run on the IR after every check (packet bounds, null checks, restrictions) has
judged the program as it was written, and before the stack is counted.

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
- **Otherwise the copy stays**, for the whole local: one load that does not qualify, and the `TryRead` copies as before
  and every load reads the stack. So after a write to the packet, or a helper or a function that changes or moves it, a
  program reads from its local what the header was when it was read. The `HeaderReads` fixture has a program for each of
  these, run in a kernel with the optimizer and without it (`KernelHeaderReadTests`) and held to the same answers.
- **Why the moved read is the same read.** It uses the cursor and the offset the `TryRead` used. The `TryRead` is on
  every path to the load, so none of what those were computed from can have been computed again in between; and the
  verifier has the range on the pointer's register from the `TryRead`'s own comparison, which a covered `RefAt` already
  relied on.

## A place in the packet is the checked pointer and an offset

The selector. A field of `RefAt<T>(n)` at a constant `n` is `*(data + n + field)` on the cursor's register, with no
pointer made for it, and the check of a constant offset computes only the limit it compares.

## Not optimized

A local that is both read after the packet changed and read before keeps its copy whole (the fields read after are not
copied alone); nothing is done to loops (no unrolling, where clang unrolls a short loop over a packet); functions are
called, not inlined; and the register allocator and the instruction selector are as M4 left them, so moves of a register
onto itself (`w1 = w1`), masks a value cannot need, and shuffling around calls are still there.
