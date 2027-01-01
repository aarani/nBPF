# Skeleton classes (Nbpf.SourceGen)

## What is generated

Built, first slice; experimental. `src/Nbpf.SourceGen` reads each object a host embeds
([how it gets them](#how-the-generator-gets-the-objects)) with the loader's own parsers, and writes `<Type>Skeleton`
into the host's root namespace (or `NbpfSkeletonNamespace`; a name that is not C# is mapped part by part, `my-app` to
`my_app`, `3d` to `_3d`, `class` to `@class`, and empty parts are dropped).

The class has:

- the programs, as `BpfProgram` members ([typed by kind](#typed-attaching))
- the maps, typed: `BpfMap<K,V>`, per-CPU and sequence maps and the typed views of the other map types; the map itself
  for an untyped ring buffer, a perf event array or a program array
- for a struct that is a key or a value, [the host's own type](#shared-types) when it has one that is that struct, and
  otherwise a struct written into the class at the object's offsets
- the read-only integer globals, as nullable `Options` properties (set before the verifier sees them) with their
  compiled-in values in `Defaults`
- the [writable integer globals](#writable-globals), as get and set properties
- `Load(options)`, which reads the object back from the resource the build embedded

`XdpDropSkeleton.Load(new() { BlockedPort = 9999 })`, `skeleton.Filter`, `skeleton.Drops[0u]`. It is a package of its
own, `Nbpf.SourceGen`, an analyzer that carries the two parsers beside it, and a dependency of `Nbpf.Userspace.All`, so
it reaches an application the way the loader does (`eng/pack-smoke.sh` builds a Debug application from the packages and
compiles code against a generated class).

Checked: the object description and the writer on real objects, two host `dotnet build` tests (the class has the
members; renaming the program's global is a compile error at the host's line that uses it), and, in a Linux container
(6.18), a test that loads the generated class, runs the program, reads the typed map and sets the global before load (it
needs the container's 4 GB: `CONTAINER_MEMORY=4G eng/test-linux.sh`; the default 1 GB hangs a build inside it).

## Names

- **The class** of `[BpfObject] class Counter` is `CounterSkeleton`. When more than one object would be called that, as
  when two referenced projects each have a `Counter`, each of those gets its project's name first
  (`FirewallCounterSkeleton`, `MonitorCounterSkeleton`), and a number if that is still taken. The names follow from
  which objects there are, not from their order, and a name only one object has is never changed by the others.
- **Every other name** is the object's, made one that compiles: PascalCase for members, a number for two that come to
  one, a suffix for one the class needs itself (`LoadMap`, and `AdvancedGlobal` in `Options`), `@` for a keyword, and
  `NameStruct` for a struct named as a member. Two structs are one generated type only when they are written the same.
- The characters a symbol or a section may have are escaped where they go into a string or a comment.

## How the generator gets the objects

The generator does not read the program's assembly: the object has the names, types and defaults, and a reference
assembly drops the program's private fields. It reads no file either: `Nbpf.Core.targets` writes each object in base64
and that is the additional file ([why](../design-time/verifier-analyzer-and-pinned-btf.md#generator-constraints)). It is
incremental: an edit elsewhere in the application writes no class again.

The compiler loads an analyzer's dependencies only from the analyzers it is
given, so the package ships the two parsers beside the generator in `analyzers/dotnet/cs`, and a project that uses the
generator by project reference has to pass `Nbpf.Btf` and `Nbpf.Elf` as analyzers too (`OutputItemType="Analyzer"`).

An editor's background build is a design-time build, which turns `NbpfEnabled` off: nothing is compiled for it.
`NbpfGetObjects` still answers it with the objects the last real build listed in `nbpf-objects.txt`, the ones still on
disk, so the editor sees the skeleton classes. Before the first real build there are none, and the editor shows errors at
their uses until `dotnet build` has run once. A build test holds this
(`An_editors_background_build_of_a_host_hands_the_generator_the_objects_the_last_build_wrote`); it was found in VS Code,
and not run there since.

Another trap, found by a build test: files written by `EmitCompilerGeneratedFiles` inside the project are compiled again
by the project's `**/*.cs` glob on the next build.

## Writable globals

`BpfObject.Global<T>(name)` is a `BpfGlobal<T>` (`Value` get and set) over a `static` field of the
program that is not `readonly` (`.data`, `.bss`, and in clang's objects `.data.*` and `.bss.*`; a `static readonly` one
can be read, and writing it throws, since `.rodata` is frozen), and the skeleton has each integer one as a property.

On a kernel with `BPF_F_MMAPABLE` (5.5) the section's map is mapped into the host (as libbpf does), so the host reads
and writes the memory the program uses, as single volatile accesses for 1, 2, 4 and 8 bytes, and never touches the
globals beside it; the loader asks for the flag and falls back to a map without it on a kernel that refuses it, where
every access reads or writes the whole section through the map syscalls and a write can undo a write the program made to
a neighbour in between (documented on the type; `BpfLoadOptions.DisableGlobalDataMmap`, internal, runs that path in
tests).

Checked in the Linux container (6.18): the program's increments are seen, the host's write is what the program adds to,
a read-only global is readable and not writable, a wrong size or name is an error, and the value is not usable once the
object is unloaded, each with and without the mapping; and through a generated class. Not run on a kernel before 5.5
(the 5.4 job in CI is the check).

## Typed ring buffers

A `RingBuffer<TEvent>` is `BpfRingBuf<TEvent>` in the skeleton, ready to consume (the event is
the program's own struct when the host references its project, otherwise one written into the class), and the class
disposes it before the object. The object says the event type with a [decl tag](ring-buffer-events-and-constants.md).

## Typed attaching

A program is the kind its section says it is, with only that kind's ways of attaching:
`XdpProgram.Attach("eth0")`, `TcProgram` (`Attach(interface)` for the direction the section names, or with a
`TcAttachType`), `NetkitProgram.Attach(primaryDevice)`, `TracepointProgram.Attach()` (the tracepoint the section names,
or a category and name), `KprobeProgram` (`Attach()`, `Attach(function)`, `AttachReturn`), `UprobeProgram`,
`KprobeMultiProgram`, `UprobeMultiProgram`, `UsdtProgram`, `CgroupProgram.Attach(cgroupPath)` `TracingProgram.Attach()`
(fentry, fexit, fmod_ret, tp_btf), `RawTracepointProgram`, `LsmProgram`, `IteratorProgram`, `SyscallProgram` (`Run`),
`PerfEventProgram` and `FreplaceProgram`, in `Nbpf.Core` (`TypedPrograms.cs`, `TypedPrograms.Tracing.cs`), each wrapping
the `BpfProgram` (its `Program`, to which it converts implicitly; `XdpProgram` and `TcProgram` also have `TestRun`) and
refusing a program of another type.

The generator picks the kind from the program's section, as libbpf's names go (`xdp`, `tc`, `tcx/…`, `classifier`,
`netkit/…`, `tracepoint/…`, `tp/…`, `kprobe/…`, `kretprobe/…`, `uprobe/…`, `kprobe.multi`, `uprobe.multi`, `usdt`,
`xdp.frags`, `fentry/…`, `fexit/…`, `fmod_ret/…`, `tp_btf/…`, `raw_tp/…`, `lsm/…`, `iter/…`, `syscall`, `perf_event`,
`freplace/…`, `cgroup…`, `lsm_cgroup/…`, and their return forms); a section none is for stays a `BpfProgram`.

A wrong way of attaching is a compile error (an XDP program has no `AttachTracepoint`), and the attach methods of
`BpfProgram` are unchanged. Checked: the wrappers' refusals and conversions (on any host), the generator's choice for
every section name, and an XDP program attached to loopback through the wrapper in a Linux container.

Not done: a load-time check of members and offsets, and the host-side use of the class under CI's kernels.

## Shared types

The host's type is used for an object's struct when it is public and of that name, has a field (public or not) for each
of the object's members, is laid out as the object's (same size, each member at its offset with its size) and can be
named by the class: not generic or in a generic type, not a `ref struct`, not obsolete as an error, and not a name two
references both declare. One with the name and fields but another layout is the error NBPFGEN002, unless a type that
does match exists.

A struct that is a map's value, a longest-prefix key or an
event can be declared in a third project, or in a package, that both the program and the host reference: the compiler
reads its layout from the assembly it is in (the targets give it every reference that is not the framework's, as
`--ref`, since a library does not copy a package's assemblies beside itself), and the host uses the very same CLR type
with `AsTyped<,>` and `AsRingBuf<>`.

Checked by two `dotnet build` tests (a project reference and a package, restored from a folder of its own) that read the
struct's size and member offsets back out of the object's BTF.
