# Tail calls and subprograms

- **Subprograms were already done.** Calls between functions of one object (a `static` method the program calls)
  became real BPF-to-BPF calls in M4 (a `.text` section, `R_BPF_64_32` relocations, R6 to R9 across calls, up to five
  register arguments), and M6 showed that 6.8.12 and 6.18.64 verify and run them (`Subprograms`) and 5.15.227
  verifies the same shape. M8 added nothing for them beyond the test below.

  The optimizer [inlines](optimization.md#a-function-goes-where-it-is-called) a method that no program calls from two
  places, and a very short one; `[MethodImpl(MethodImplOptions.NoInlining)]` keeps a method a function of its own, and
  the plain translation (`--no-optimize`) calls every one.
- **Tail calls.** `ProgramArray` is a map type (`[MaxEntries(n)] static ProgramArray next;`, BPF type 3, key and value
  `u32`, written to BTF like the other maps) with one member, `TailCall(XdpContext ctx, uint index)`.

  It lowers to `bpf_tail_call(ctx, map, index)`: the original context pointer in R1 (the verifier insists on it, and it
  is restored from its callee-saved register), the map as an `LD_IMM64` in R2, the slot in R3. It does not return when
  it succeeds, so the code after it is the fallback for an empty slot, an out-of-range index or the kernel's limit of 33
  chained calls.

  The host fills the slots after load with the programs' file descriptors (`obj.Maps["next"].AsTyped<uint, int>()[1] =
  program.Handle.Fd`); the loader already supported this.
- **How it is checked.** The interpreter runs the failure path: the call's three arguments (the context pointer, the
  map, the slot) and the fallback that follows it, and a swap of the first two arguments makes it fail.

  The kernel tests (`A_tail_call_hands_over_...`) chain `Entry` to `Second` to `Third` through the array on **6.8.12 and
  6.18.64** and check each program's counter: an empty array runs the fallback, a filled one reaches the last program's
  verdict, starting in the middle works, and deleting a slot makes the call fail again.

  These programs also call a subprogram, so the same run is the check that a BPF-to-BPF call and a tail call mix in one
  program, which a kernel or architecture may refuse (the local 6.8 and 6.18 kernels are arm64).
- **On 5.15** the chain passes (the Live kernels job, QEMU x86_64). **Not done.** The compiler does not check the
  kernel's limits on mixing the two: a program that uses both has a smaller stack budget (256 bytes in total on older
  kernels), and a JIT must support the combination.

  `ProgramArray.TailCall` takes an `XdpContext`, so a tail call is only from XDP to XDP; a tail call passes the context,
  so the target must be the same program type. The compiler does not check that the slots are filled or that the
  programs in them have the right type; the kernel refuses a slot of the wrong type when the host writes it.
