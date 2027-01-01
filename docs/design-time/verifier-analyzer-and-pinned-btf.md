# The verifier analyzer, pinned BTF and generator rules

## The verifier as a design-time oracle (P4)

The real payoff of thinking in type-provider terms. F# providers connect to a live
*database* at design time; the eBPF analogue is connecting to a live **kernel**.

Ship a Roslyn **analyzer** (not a generator) that:

1. loads each program with a scratch fd
2. reads the verifier log
3. uses BTF `line_info` to map rejections back to source lines
4. surfaces them as squiggles — **in the `.bpf.c` file, in the IDE, before
   `dotnet build` is ever run**

Nothing in any eBPF ecosystem does this today. Verifier rejection is the single worst
part of writing eBPF, and it currently happens at the latest possible moment.

**Friction to be honest about:** it needs `CAP_BPF` and a Linux kernel. Design it as an
out-of-process helper spoken to over a Unix socket, so a developer on Windows or macOS
points it at a VM or container and gets the same experience.

Off by default. Opt in via `<NbpfDesignTimeVerify>true</NbpfDesignTimeVerify>`.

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

**P4 is the exception** — it is an analyzer producing diagnostics, not types, so a live
connection there is safe and in fact the whole point.

## Generator constraints

These bite hard and are worth planning for rather than discovering:

- **net10.0, not netstandard2.0.** A generator is netstandard2.0 to run in every Roslyn
  host, Visual Studio's .NET Framework one among them. Visual Studio is not supported
  ([decision 6](../compiler/goal-scope-and-decisions.md)), every supported host runs
  .NET 10, and [in an editor](../compiler/editor-diagnostics-and-live-skeletons.md) the
  generator calls the compiler, which is net10.0. The first slice was netstandard2.0, and
  `Nbpf.Btf` and `Nbpf.Elf` still are.
- **No arbitrary NuGet references** in analyzers without ILMerge/ILRepack. Transitive
  dependency conflicts inside the Roslyn load context are a known misery. The analyzers
  ship with this repository's own assemblies and use the host's Roslyn, **nothing else**.
- **All input through `AdditionalFiles`.** A generator that calls `File.ReadAllBytes`
  gets no change tracking, so the IDE will not re-run it and the incremental cache goes
  stale. The extended analyzer rules ban it (RS1035), and the generator suppresses none.
  In an editor it also compiles referenced projects, and the compiler it calls reads the
  assemblies they reference, which is outside what that rule sees:
  [what an editor reads](../compiler/editor-diagnostics-and-live-skeletons.md#what-is-read-from-disk)
  says what, why, and what keeps it current.

  **Decided:** Roslyn hands an additional file over as text, which a BPF object is not, so
  the build writes each object's bytes in base64 (`Nbpf.Core.targets`,
  `obj/…/nbpf/<AssemblyName>/<Type>.bpf.o.base64`), again only when the object's content
  changes, and that is the additional file. The bytes and not a text description of the
  object: the generator has the parsers already, so the text cannot disagree with the
  object, where a description would be a second format for BTF, written by one package
  and read by another.
- **Cache on parsed BTF, not file bytes.** Structure the pipeline as
  `AdditionalTexts → ParsedBtf (IEquatable) → generated source`, with a real equality
  implementation on the intermediate — otherwise every keystroke re-parses a
  multi-megabyte blob.

  **Built** as three stages, each of which passes on a value. Each file is parsed to a
  description of the object (names, sizes and offsets, with no type ids, instructions or
  line information, so a program whose code changed and whose maps did not is described as
  before). The compilation is reduced to the only thing read from it, which of the host's
  structs answer for the objects' (or why one is refused). A class is written from its
  object's description, its answers, its name and the namespace.

  An edit elsewhere in the application stops at the second stage, and that search of the
  host's assemblies is what runs on every edit, once for all objects. Tests drive the
  generator with step tracking and assert what ran again.
- **Generator perf is IDE perf.** It runs in-process on every edit. Budget accordingly.
