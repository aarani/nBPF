# The restriction checker

- **Where it is.** `Analysis/RestrictionChecker` (the rules on code), `Analysis/StackAccounting`
  (NBPF2009, on the IR), `Frontend/KernelSurface` (the table the checker and the builder
  share), and the declaration rules in `Frontend/ObjectModel`.
- **It runs first, over everything a program can reach.** The checker reads the IL of each program
  and of every method it calls, so a program with three problems gets three diagnostics, and a
  problem in a callee is reported at the callee's line. A program with any problem in its
  reachable code is not compiled further (its null-check diagnostics appear once the
  restrictions are fixed); other programs in the object, and the whole object's declarations, are
  unaffected. One report per rule per source line.
- **The rules.** Each has a code, a message that says what to do instead, and a negative
  fixture that marks the line it must be reported on (`Restrictions.cs`, `StackUse.cs`,
  `BadDeclarations.cs`):

  | Code | Rule | Examples |
  |---|---|---|
  | NBPF1001 | possible null dereference (M2) | `Value` on an unchecked lookup, or a ring buffer record submitted before its check |
  | NBPF1002 | unreleased ring buffer record (M11) | a `Reserve` not submitted or discarded on every path |
  | NBPF2001 | allocation | `new object()`, `new int[4]`, boxing |
  | NBPF2002 | floating point | `double`, `float`, `conv.r8` |
  | NBPF2003 | exceptions | `throw`, `try`/`finally`/`using`/`lock`, `checked` arithmetic |
  | NBPF2004 | indirect calls | function pointers and delegates (but a static method given to a helper that calls it back), virtual and interface methods |
  | NBPF2005 | disallowed call | the framework, generic methods, instance methods of classes, a program called or given as a callback |
  | NBPF2006 | unsupported type | strings (but a literal given to a helper), objects, arrays, a `LayoutKind.Auto` struct, a map's attribute on a map of another kind, a map or `MapValue` passed or returned, a map chosen at run time (but the one a map of maps holds), a pointer of `Nbpf.Kernel`'s given to a kfunc as the memory of a structure |
  | NBPF2007 | signature | more than 5 register arguments (a `Packet` is two); an `[Xdp]` program that is not `(XdpContext) -> XdpAction`; a parameter that is not what the probed function has; an fentry program that may not return 0; an attribute given a hook its enum does not have |
  | NBPF2008 | recursion | a function that reaches itself, with the cycle named |
  | NBPF2009 | stack | a call chain needing more than 512 bytes, with where they go |
  | NBPF2010 | static state | a static field outside the object, a map assigned, a readonly global written |
  | NBPF2011 | struct copy | `var copy = header`, a struct passed or returned by value |
  | NBPF2012 | other | `stackalloc`, `typeof`, `is`/`as` on objects |
  | NBPF3001 to 3003 | declarations | a map without `[MaxEntries]`; a static constructor that is not constants; a global of an unfit type, a `[ThreadStatic]` one, or a map's attribute on a field that is not a map |
  | NBPF3005 | declarations | an assembly with BPF objects built without optimizations |
  | NBPF3006 | declarations (a warning) | parameters declared for a kernel function the pinned BTF does not have |
  | NBPF3007 | declarations | two `[BpfObject]` classes with one name (ignoring case), which would be written to one object file |
  | NBPF3008 | declarations | a `[BpfObject]` class that is not static (an instance program would take `this` first, and read its context from R2) |
  | NBPF3009 | declarations | two programs of one name (overloads), a method with two program attributes, or a program, map or global named as a kernel function the object calls: each is found by its name |
  | NBPF3010 | declarations | a static auto-property in a `[BpfObject]` class (a map or global is a field, not the compiler-named one behind a property) |

- **What may be called.** Intrinsics (`KernelSurface.Intrinsics`, plus `Bpf.*`); members of `Nbpf.Kernel` that have a
  body (inlined); static methods of the user's own code, which are then checked themselves; and methods of the user's
  structs (inlined with `this` as a pointer).

  A program method is never called, directly or as a callback: it is an entry point with its own section, and shared
  code goes in an ordinary static method. The framework is never compiled, even when its assemblies are on the search
  path.

  Two tests keep the table honest: every entry must be a real member of the surface, and every stub in the surface must
  be an entry, so a new stub that the compiler cannot lower fails a test instead of confusing a user.
- **Struct fields read in place.** The C# compiler reads `s.Field` of a struct local as
  `ldloc; ldfld`, which looks like a copy and is not. Found by the stack fixture, now handled:
  a struct local or field consumed at once by `ldfld` is the same as its address (nested
  `a.b.c` too). Any other use of a struct value is NBPF2011.
- **Stack accounting.** Each function's frame is its slots, each rounded up to 8, plus the
  scratch a map call stores a key in when the key is not already in memory (8 bytes, reused); a program's
  need is its frame plus the deepest chain of callees below it. Over 512 is NBPF2009, naming the
  functions on the worst chain and the biggest slot. Register spills are not counted, so
  this is a lower bound; M4 adds them (see [how](backend-and-object-writer.md)). The `ir` command prints each function's frame.
- **Program signatures.** An `[Xdp]` program takes exactly one `XdpContext` and returns an
  `XdpAction` (or an `int`). The other attributes' context types came later: every attribute of the surface has one now (decision 9
  says what programs on kernel functions and tracepoints take).
- **Known limits.** The virtual-call half of NBPF2004 can only be provoked through function
  pointers in a fixture, since a virtual call to user code needs an object, which NBPF2001
  already forbids; `castclass`/`isinst`/`ldtoken` have no dedicated fixture line (`stackalloc`
  stands for NBPF2012). Division by zero is not flagged: the CLR throws, BPF yields zero.
  Mutable statics of the object are allowed; they become `.data`/`.bss` in M11. Unbounded
  loops are NBPF6001 and oversized ones NBPF6002 (M9).
