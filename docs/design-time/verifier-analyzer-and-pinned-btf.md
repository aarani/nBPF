# The verifier analyzer, pinned BTF and generator rules

## The verifier as a design-time oracle (P4)

The real payoff of thinking in type-provider terms. F# providers connect to a live
*database* at design time; the eBPF analogue is connecting to a live **kernel**.

The plan here was a Roslyn analyzer that loads each program into a kernel while the user edits and shows the verifier's
refusal as a diagnostic. **It is no longer planned** (#59): what it was for is covered by two pieces that need no editor
integration, beside the build, which already reports what the compiler can predict and, with `NbpfVerify`, what a kernel
refuses, at the C# line ([verifier refusals](../compiler/verifier-messages.md)).

- **A refusal at run time names the line and says what to change** (#246, built). It is the case no build step sees: a
  program that verifies where it was built and is refused where it is deployed. `BpfObject.Load` explains the refusal
  from the verifier's log and the object's `.BTF.ext` line info, for objects the compiler or clang built, with the rules
  `nbpf-compiler verify` uses (`src/Nbpf.Core/Verifier`); the exception's message begins with `file(line,col)` and the
  advice, and the log stays on it. The advice speaks of C# only for the compiler's own objects, which
  [say so](../compiler/verifier-messages.md).
- **A project's programs verified and tested in QEMU on every supported kernel**, or the target's alone, from Linux,
  macOS and Windows (#247).

## The pinned BTF

Type providers taught the ecosystem this lesson the hard way: a provider pointed at a
live database gives a delightful demo and a broken CI pipeline, because the schema is
not in source control.

Same trap here, and P2/P3 walk straight into it. So this is promoted from a build
detail to an architectural invariant:

> ### 🔒 Invariant
> **The kernel BTF used for generation is a file in the repository.**
> Never `/sys/kernel/btf/vmlinux` from whatever the build machine happens to be running.

```console
$ dotnet nbpf pin-kernel --from-running
wrote btf/6.8-generic.btf (4.2 MB)   # commit this
```

Live-kernel generation exists behind an explicit flag and prints a warning.

**P4 is the exception** — what it takes from a live kernel is diagnostics, not types, so a live
connection there is safe and in fact the whole point.

## Generator constraints

These bite hard and are worth planning for rather than discovering:

- **netstandard2.0.** The BTF parser lives in both the runtime library and the
  generator. Factor it as a source-only package or a netstandard2.0 slice — the
  generator cannot reference a net10.0+ `Nbpf.Core`. *Do not discover this in phase 4.*
- **No arbitrary NuGet references** in analyzers without ILMerge/ILRepack. Transitive
  dependency conflicts inside the Roslyn load context are a known misery. Keep the
  generator's dependency graph at **zero**.
- **All input through `AdditionalFiles`.** A generator that calls `File.ReadAllBytes`
  gets no change tracking, so the IDE will not re-run it and the incremental cache goes
  stale.
- **Cache on parsed BTF, not file bytes.** Structure the pipeline as
  `AdditionalTexts → ParsedBtf (IEquatable) → generated source`, with a real equality
  implementation on the intermediate — otherwise every keystroke re-parses a
  multi-megabyte blob.
- **Generator perf is IDE perf.** It runs in-process on every edit. Budget accordingly.
