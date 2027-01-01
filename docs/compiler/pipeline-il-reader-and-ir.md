# Pipeline, IL reader and IR

## Pipeline

```
C# source → Roslyn → IL assembly (+ portable PDB)
  → IL reader (System.Reflection.Metadata)
  → CFG + stack-to-SSA IR with pointer-kind types
  → restriction and verifier-shape checks (diagnostics at C# lines)
  → optimization of the IR (off with --no-optimize)
  → SSA destruction + register allocation + instruction selection
  → ELF + BTF + BTF.ext writer
  → .o  → Nbpf.Core loader
```

## IR design

The IR serves correctness and diagnostics first. The [optimizer](optimization.md) works on the same IR, after every check
has judged the program as it was written.

- **SSA via Braun et al. on-the-fly construction.** Cheap, and it makes
  pointer-kind tracking, null-check refinement and loop-bound analysis clean.
- Typed values: integer widths, and pointer kinds: context, packet, map value,
  maybe-null map value, stack, ringbuf reservation, kernel BTF pointer.
- Null-check refinement: on the non-null edge, a new name carries the refined
  type. Dereferencing an unrefined maybe-null value is a compile error:
  "possible null dereference, add a null check after Lookup".
- Source location on every op, from the PDB.
- Address-taken locals (`ldloca`, passing `&key` to a helper) stay in stack
  slots, not SSA values.
- Phi elimination before allocation, with correct parallel-copy sequencing
  (lost-copy and swap cases).

## The IL reader

- **The oracle changed.** The plan said "dump matches ILSpy". ILSpy isn't installed here and wasn't downloaded for this.
  The oracle is the CLR's own reflection instead, which decodes the same metadata with the runtime's code, and is a
  stronger check on the parts that matter to a compiler (signatures and token resolution) than reading a dump by eye.

  `IlReaderOracleTests` runs it over every method of the fixtures, `Nbpf.Kernel`, `Nbpf.Compiler`, `Nbpf.Core` and the
  test assembly (about 22,000 instructions: generics, switches, try regions, constrained calls). It compares IL size,
  max stack, init-locals, handler regions, every parameter, return and local type, and the member, type and string
  behind every token.

  Operand arithmetic that reflection can't check (branch targets, constants, `switch`) has hand-written IL tests, and
  malformed IL has negative ones. Comparing the dump with ILSpy's output is still possible later and would not change
  the reader.
- **Where it is.** `src/Nbpf.Compiler/IL`: `LoadedAssembly` and `AssemblySet`
  (assemblies read from files, never loaded into the process), `SignatureProvider`
  (signatures and handles to `TypeSig`, `FieldRef`, `MethodRef`), `InstructionDecoder`,
  the `ClrType`/`ClrField`/`ClrMethod` definitions with decoded custom attributes, and
  `IlDumper`. The opcode table comes from `System.Reflection.Emit.OpCodes`, so no
  hand-typed list. `Cli` holds the commands; `dump` is the only one.
- **Cross-assembly resolution.** A reference scoped to an assembly found next to the
  input (or in a `--ref` directory) is chased to its definition: a `TypeSig` carries
  `NamedSig.Definition`, a `MethodRef` or `FieldRef` its `Definition`. A reference
  into an assembly that isn't found, the framework in practice, stays symbolic with
  `Definition = null`. The compiler never needs framework bodies; it recognizes
  those calls by name. Facade assemblies with type forwards are not followed.
- **What the IL of the fixture looks like** (`dotnet run --project src/Nbpf.Compiler -- dump
  <Nbpf.Compiler.Fixtures.dll>`), which M2 onward must handle: `TryRead<T>` is a generic *method* instantiation (a
  method spec); `drops.Lookup(0)` is a `callvirt` on `ArrayMap<uint, ulong>` returning `MapValue<!1>` into a local; the
  header getters are instance calls on `ldloca` locals, so the compiler has to inline them; `Atomic.Add(ref n.Value, 1)`
  widens the constant with `ldc.i4.1; conv.i8`; `BlockedPort` is `ldsfld` of a field that the `.cctor` fills with
  `ldc.i4; stsfld`; and a `&&`/`||` chain compiles to several branches into one shared `return`, which Roslyn duplicates
  into separate blocks with their own sequence points.
- **Sequence points** are attached per method (`SourceAt(offset)` gives the visible
  point at or before an offset; hidden ones return null). Every instruction of the
  fixture's `Filter` has a source line, which is what M12's `line_info` needs. Both
  embedded and side-by-side portable PDBs are found; Windows PDBs are not supported.
- **Known limits.** An enum custom-attribute argument whose enum lives in an
  assembly that isn't loaded is read as `int`, which is right for `AttributeTargets`
  and nearly every enum; it would be wrong for a `byte`-based enum from such an
  assembly. `calli` signatures decode but no corpus assembly exercises one.

## The SSA front end

- **Where it is.** `Frontend/` (`IlCfg`, `FunctionBuilder` with `Translate` and
  `Intrinsics`, `TypeLayouts`, `ObjectModel`), `Ir/` (model, printer, verifier) and
  `Analysis/KindAnalysis`, under `src/Nbpf.Compiler`; `Diagnostics.cs` beside them. `nbpf-compiler
  ir <assembly>` compiles every `[BpfObject]` and prints the IR.
- **SSA by Braun et al.** The evaluation stack is variables too, one per stack position, so a
  value left on the stack across a branch (`n = c ? x : y`) needs no special case. Blocks are
  sealed when their last predecessor is translated, so loop headers get their phis late, and
  trivial phis are removed as they are found. Afterward, unreachable blocks go and blocks
  joined only by a `jmp` are merged (inlining leaves chains of them); that changes no value.
- **What lives where.** Locals and arguments are SSA values, except: a struct with a memory layout (a header) lives in a
  stack slot; and a primitive whose address is taken (`ldloca`, `ref x`) gets a slot too (above).

  The three kernel-surface structs that are really one value (`XdpContext`, `Packet`, `MapValue<T>`) are
  *scalar-replaced*: a local of that type is an SSA variable, and `ldloca` of it is only legal as the receiver of one of
  its own methods, which reads that variable.

  A `Packet` is its own IR shape (a `(data, data_end)` pair, two registers at lowering); a map is a compile-time handle,
  with no value in a register: comparing one, or testing it for null (`?.` too), is NBPF2006. A field of a struct cannot
  hold a context or a `Packet` either (NBPF2006).

  `BpfSocket` and `BpfTcpSocket` are the exception, being pointers the verifier follows through memory: a field of a
  `ref struct` keeps one, and a member asked of the field loads the pointer from it. The compiler's own null check
  (NBPF1001) follows variables, so for a socket read from a field it is the verifier that refuses an unchecked use.
- **Kernel surface.** Calls into `Nbpf.Kernel` are of two kinds. Intrinsics become IR operations:
  `get_Packet`, `Packet.TryRead/Has/RefAt`, `MapValue.IsNull/Value`, `ArrayMap/HashMap.Lookup/
  Update/Delete`, `Atomic.Add/FetchAdd`, `NetworkOrder.*`, and any `Bpf.X`, which becomes a
  helper call to the table's `bpf_x` (M7). Members with a body, the header
  getters, are *inlined* from their IL, with the call site's line on every instruction. A call to
  a method in the object's own assembly is a `call` to a separately built function (M8 lowers
  it); recursion, and anything else, is a diagnostic.
- **Null refinement.** A branch on `x.IsNull`, `x == null`, `!x.IsNull`, `x != 0`, or their negations records what is
  known about the pointer on each edge. In a block entered along one edge, every `MapValue` variable holding that
  pointer is rewritten to a `refine.nonnull` copy. A checked edge into a join, and any into a loop header, gets such a
  block of its own.

  Dominated code sees the copy, a join reached only through checks is non-null, and one with an unchecked path merges
  back to "maybe null". `MapValue.Value` on a maybe-null pointer is NBPF1001, at the statement's line; the message names
  the map. *Limit:* only variables holding the pointer at the branch are refined, so `var b = a; if (!a.IsNull) use(b)`
  is rejected. The error says to check the value used.
- **Pointer kinds.** `PtrKind` is computed by a fixed-point pass: `Ctx`, `Packet`, `Stack`,
  `Global`, `MapValue`, `MapValueOrNull`, `Null`, `Mixed`. Nothing consumes packet kinds yet;
  M3/M4 will, for the bounds-check rule.
- **Diagnostics.** `file(line,col): error NBPFnnnn: message`, the MSBuild format. Line and
  column are the statement's, from the PDB. NBPF1001 is the null dereference. The builder's
  own "unsupported" errors (an abort of one function) are now a backstop behind M3's checker,
  which finds every violation first and has a code per rule.
- **Layouts** (`TypeLayouts`) follow `StructLayout` packing (a `LayoutKind.Auto` struct is refused, since the runtime picks its layout), and equal `Unsafe.SizeOf` and
  `Marshal.OffsetOf` for the header types and for test structs with natural, `Pack = 1` and
  `Pack = 2` layout, nesting and enums. (Explicit field offsets and inline arrays, which the generated structures need, came later.)
- **How it is checked.** `IrVerifier` (phi arity, edges, dominance of every use) runs on every function the builder
  returns, and a failure is an internal compiler error.

  An IR interpreter in the tests runs the compiled IR of 18 integer functions with loops, switches, ternaries,
  narrowing, widening, signed and unsigned division and address-taken locals against the real C# methods on 400 inputs
  each; breaking `conv.u8` or the refinement edge makes it fail.

  The negative fixtures (`tests/Nbpf.Compiler.NegativeFixtures`) mark the expected error lines in a comment, so the
  tests compare reported against marked lines and a false positive fails as surely as a miss. A torture test builds
  every method of five assemblies: nothing may crash, and what is accepted must verify. That found one bug, a `void`
  return behind a `modreq` (`init` setters) read as a value.
- **Known limits, on purpose.** No floating point, strings (literals for helpers came with #40), exceptions, arrays or
  allocation (rejected); no struct copy by value; the lookup key and `Update` value are IR operands, and M4 puts them in stack
  memory. (Raw packet pointers, the `Has` a `RefAt` needs and the packet bounds analysis came later, with the headers.)
