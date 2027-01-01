# MSBuild integration, loading by type and packaging

- **The compiler stays its own process** (decision 6, now final). The target runs `dotnet Nbpf.Compiler.dll obj ...` rather
  than loading the compiler into MSBuild: nothing is locked while the compiler is being rebuilt, and its diagnostics come back
  as text in MSBuild's own error format, which `Exec` turns into errors at the C# line, in `dotnet build` output and an IDE's
  error list. One consequence: a failure also gets MSBuild's own "command exited with code 1" line.
- **The targets** (`src/Nbpf.Compiler/build/Nbpf.Compiler.targets`, copied next to the compiler on build) are imported at the end
  of a project that references `Nbpf.Kernel`. `NbpfCompile` runs after the assembly is copied to the output directory and writes
  `<Type>.bpf.o` next to it (`NbpfObjectDirectory` to change that). Properties: `NbpfEnabled`, `NbpfCompilerPath`,
  `NbpfTargetKernel`, `NbpfCheckLoopBounds`, `NbpfVerify`, `NbpfVerifyCommand`.
- **Incremental.** The target's inputs are the assembly, its pdb when there is one, the compiler and a small file of the
  options; its output is a stamp. Because the objects it writes depend on the program (one per `[BpfObject]` class),
  `obj --list` writes their paths to a manifest, and a build first checks that every object named there still exists: a
  deleted one is a reason to build again.

  The objects, the stamp and the manifest are registered as build outputs on every build, skipped or not, so `dotnet
  clean` removes them and the incremental clean at the end of a build does not take them for leftovers.
- **Optional kernel verify.** `NbpfVerify=true` runs `verify` on the objects the build just wrote (`verify` takes `.bpf.o` files, so
  it checks exactly what is emitted). On Linux that is the compiler's own command and needs BPF privileges. Elsewhere it is an
  error that says to set `NbpfVerifyCommand`, and `eng/verify-linux.sh` is the command that uses the Linux container (honouring
  `CONTAINER_KERNEL`, so the kernel can be 5.15 or 6.8). A refusal fails the build at the C# line.
- **How it is checked.**

  Eight tests run real `dotnet build` invocations on a temporary project: the object appears next to the assembly and is
  a BPF ELF with the program, its map and line info; an unchanged build skips the compiler and leaves the object alone;
  a changed source, a changed option and a deleted object each build again; a project with no pdb skips when unchanged
  and builds again when its assembly changes; `clean` removes the objects and bookkeeping; an unbounded loop fails the
  build at its line; the target can be turned off and a missing compiler says so; and, in the kernel containers,
  `NbpfVerify` accepts a good program and fails the build at the line of a refusal.

  By hand on a Mac the same refusal came back through `eng/verify-linux.sh`. Mutations that make a test fail: the
  missing-object check removed, the options not an input, the objects not registered as outputs, and the assembly not an
  input.
- **Always optimized, and refused otherwise.** Debug IL is not compiled: measured on the fixtures, it compiled for 16 of
  18 objects and gave *false* errors for the other two (a null check and a loop bound hidden behind the temporaries that
  `||`, `&&` and `?:` leave in Debug IL), and none of the Debug-built objects was run in a kernel.

  So the compiler itself reads only optimized assemblies (**NBPF3005**: an assembly with a `[BpfObject]` that carries
  `DebuggableAttribute(DisableOptimizations)` is an error from every command, `verify` included).

  The MSBuild target used to stop a Debug build before the C# compiler ran (`NBPFBUILD4`, *Release only*); it now does
  the better thing, which the loading-by-type work made necessary: a host application builds as Debug and builds the
  program's project the same way, and asking every user to put `<Optimize>true</Optimize>` in the program's project, or
  `SetConfiguration="Configuration=Release"` on every reference, was a rule a library should not impose on its users'
  applications.

  `NbpfOptimize` sets `Optimize` to true when the build runs (a property in the targets file would lose to the SDK's
  Debug default, which is chosen from the configuration's name first; setting `Configuration` in the project does not
  help either, measured) for any project that has the targets, except an editor's background build, a project that loads
  programs and `NbpfEnabled=false`.

  It overrides `-p:Optimize=false` too: there is no usable program to get from it, and the compiler is the check that
  does not depend on the build. Not verified: how a particular IDE behaves.
- **Loading by type** (after M13; the first step of phase 4).

  A host does not look for `<Type>.bpf.o` by name: `NbpfGetObjects` (in `Nbpf.Compiler.targets`) returns the objects a
  build wrote, each with its assembly's name, and `Nbpf.Core.targets` (in the loader's package, `build` and
  `buildTransitive`, so it arrives through `Nbpf.Userspace.All`) calls it on every project reference (the SDK's own
  reference item, with the properties it builds each reference with, so the reference is not built a second time with
  other settings) and embeds the results in the host's assembly as `Nbpf/<AssemblyName>/<Type>.bpf.o`.

  The object cannot be embedded in the program's own assembly: it is made from the finished assembly, so putting it back
  would mean rewriting the assembly's metadata. `BpfObject.Load(Type)` is the reader. It takes a `Type` because a
  `[BpfObject]` class is static, and C# refuses a static class as a type argument (CS0718).

  The host gets `Nbpf.Compiler.targets` too (`buildTransitive`, through the program's project), so `Nbpf.Core.targets`
  sets `_NbpfHostProject`, which keeps `NbpfOptimize` off the host: an application stays a Debug application, and the
  compiler's own NBPF3005 still refuses a Debug assembly that has a `[BpfObject]`, so a project that is both host and
  program is stopped there, not let through.

  `eng/pack-smoke.sh` found the first form of this (the old guard stopping a Debug application over the packages), the
  build tests had not; a test now gives the host both targets.
- **The skeleton generator** (after M13, phase 4; `src/Nbpf.SourceGen`, see [skeleton classes](skeleton-classes.md)). The host does not read the
  program's assembly: the object has the names, types and defaults, and a reference assembly drops the program's private
  fields.

  The compiler loads an analyzer's dependencies only from the analyzers it is given, so the package ships the two
  parsers beside the generator in `analyzers/dotnet/cs` (NuGet passes every assembly there), and a project that uses the
  generator by project reference has to pass `Nbpf.Btf` and `Nbpf.Elf` as analyzers too (`OutputItemType="Analyzer"`).

  A build test found a trap in its own setup: files written by `EmitCompilerGeneratedFiles` inside the project are
  compiled again by the project's `**/*.cs` glob on the next build. Another, found in VS Code: the skeleton classes were
  missing in the editor, though `dotnet build` was fine.

  An editor's background build is a design-time build, which turns `NbpfEnabled` off (nothing is compiled for it), and
  `NbpfGetObjects` then returned nothing, so no object reached the generator as an additional file. Now a design-time
  build answers with the objects the last real build listed in `nbpf-objects.txt` (the ones still on disk); it compiles
  nothing. Before the first real build there are none.

  Checked by a build test (`An_editors_background_build_of_a_host_hands_the_generator_the_objects_the_last_build_wrote`,
  which fails without the change); not run in VS Code itself.
- **Packaging** (the command line is also `Nbpf.Compiler.Tool`, a `dotnet tool` giving `nbpf-compiler`; a tool package
  has its own package type, so it cannot also carry the build targets and is a second package over the same code)
  (built; published to nuget.org by a `v*` tag through `ci.yml` and trusted publishing, see [releasing](../releasing.md)): `Nbpf.Compiler`
  is a package whose `build/tools` holds the compiler (published, framework-dependent) and whose `build/` and
  `buildTransitive/` hold the targets, so a project that references it, directly or through `Nbpf.Kernel.All`, compiles
  on build with no path to set.

  The targets give the compiler the directories of the program's own Nbpf references (`--ref`), because a library
  project does not copy package assemblies next to itself and the compiler reads the bodies of what a program calls.

  `eng/pack-smoke.sh` is the check: a new project that references only the two meta packages, from the local feed into
  an empty package cache, builds its three objects, one reading fields from three type packages; the tool package is
  installed from that feed and compiles the same assembly. Only the project's own assembly is read, not its project
  references. Visual Studio's MSBuild is not supported (decision 6).
