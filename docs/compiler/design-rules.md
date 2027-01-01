# Design rules of the compiler

1. **Verifier-friendly by construction.** Null check immediately after a
   lookup, with the checked value kept live. Bounds checks adjacent to the
   access they guard. Full-width 8-byte spills. Constant offsets from checked
   pointers; clamp variable offsets with an unsigned compare first. Struct
   padding zeroed before it reaches a helper. Each rule gets a test.
2. **Diagnostics before codegen.** Every restriction is reported at compile
   time at the C# line, with the fix. The kernel verifier is the last line of
   defense, not the first.
3. **Kernel-version-aware.** The target kernel (or a minimum) is an input,
   gating ISA level, helper availability and CO-RE needs. Reuse the feature
   probe module. Features above 5.15 stay version-gated.
4. **Keep the IR optimization-ready.** A pass reads and rewrites the IR the front end makes, after the checks; nothing
   may make adding one painful. A pass changes nothing a program does, and is proved against the plain translation
   (`--no-optimize`) by tests that run both.
5. **No clang anywhere except tests.**
