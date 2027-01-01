# Open items of the compiler

What is not there yet or not proved, as an inventory. What a gap is and why is in the document of its topic.

## Language

- On purpose: no floats, strings (but a literal given to a helper), exceptions, arrays, allocation or recursion; a struct
  is not copied by value (`NBPF2011`); a map is a static field, named at the call, and is not passed to a method or chosen
  at run time (a map of maps gives the map it holds, `InnerMap<T>.Map`).
- [Loops](loop-bounds.md) refused although the verifier would take them: `i *= 2`, a bound that is only a parameter, a
  bound that cannot be ranged, loops that end on data.
- No warning yet for a loop body that branches on a value it carries to the next iteration. The walk grows with the paths
  and kernels prune differently, so it needs a conservative rule that does not fire on every loop.

## Programs, calls and helpers

- [Tail calls](tail-calls-and-subprograms.md): no check of the stack budget or of the JIT when they mix with subprogram
  calls, none that the slots are filled or hold the right program type, and `TailCall` takes an `XdpContext`.
- `ctx.Arg(n)` of a kprobe with a runtime index is not provided, only `Arg0` to `Arg5`.
- A `[StructOps]` class implements a structure the pinned kernel or one of its pinned modules has; another module's
  structure is not known to the compiler (the loader implements it from a clang object).
- Reading a context field newer than the target kernel is not a compile error (the verifier refuses it).
- Helpers that need an extern or a kfunc that does not exist yet have no stub.
- [Helper](helpers.md) availability is measured on the kernels in `eng/helper-probes`, none older than 5.15; helpers that
  need a GPL license are not checked at compile time.

## Maps

- Every map type has a declaration; a struct_ops map is written from a `[StructOps]` class. `Ipv6LpmKey` has no test of
  its own.

## Kernel types and docs

- Not generated: floats, arrays of arrays, bit-fields of enum type, zero-length arrays, named members of an unnamed struct
  type (`struct { ... } nanosleep;`: nothing sound can name them).
- The [pinned BTF](../design-time/kernel-type-generation.md) is x86_64's, so arm64-only fields are missing.
- The generated types' docs are names and offsets: descriptions from the kernel source are on hold until their coverage is
  measured, which needs a source download.

## Quality and infrastructure

- Interop with libbpf beyond the first programs: BTF-defined map-in-map, `bpf_iter`, `SEC("struct_ops")`, skeletons,
  `.kconfig` and `.ksyms` externs, and kernels other than the runner's.
- The build's verify step has not run on 5.15, and whether Apple's `container` can run the 5.15 kernel locally is
  untested, so `container-kernel.yml` does not build it and 5.15 runs only in CI.
- The [verifier advice](verifier-messages.md) covers ten kinds of refusal, and the verifier's line is not always where the
  mistake is.
- The weekly workflow that refreshes the pinned kernel BTF and the helper tables is not built.

## Host side

- Typed, generated access to maps and programs from host code has a first slice, the [skeleton
  classes](skeleton-classes.md). The rest of the [design-time surfaces](../design-time/type-provider-surfaces.md) and the
  [verifier analyzer](../design-time/verifier-analyzer-and-pinned-btf.md) are not built.
