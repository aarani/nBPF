# The verifier analyzer, pinned BTF and generator rules

## The verifier as a design-time oracle (P4)

The real payoff of thinking in type-provider terms: a live **kernel** is to eBPF what a live database is to an F#
type provider. Verifier rejection is the single worst part of writing eBPF, and by default it happens at the latest
possible moment, on the one kernel that loads the program.

The plan was a Roslyn **analyzer** that loads each program while the user edits and shows the refusal as a squiggle,
with an out-of-process helper for machines that have no Linux kernel. **That analyzer is no longer planned**
([#59](https://github.com/aarani/nBPF/issues/59)). What it was for is covered by two pieces that need no editor
integration:

- **A refusal at run time names the C# line and says what to change** ([#246](https://github.com/aarani/nBPF/issues/246)).
- **A project's programs are verified, and its tests run, on every supported kernel in QEMU, from Linux, macOS and
  Windows**: [`dotnet nbpf`](running-on-other-kernels.md). A refusal is an error at the C# line that names the kernel,
  in the form MSBuild and editors read, and `NbpfVerify=true` runs it on a host with no Linux kernel.

The rest was there already: the compiler reports what it can predict as build errors at the C# line (the `NBPF1...`
diagnostics), which an editor underlines.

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

**P4 is the exception** — it produces diagnostics, not types, so a live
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
