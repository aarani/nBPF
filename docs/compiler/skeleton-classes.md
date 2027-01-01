# Skeleton classes (Nbpf.SourceGen)

## What is generated

Built, first slice; experimental. `src/Nbpf.SourceGen` reads each object a host embeds (the
targets also hand the objects to the C# compiler as additional files) with the loader's own parsers and writes
`<Type>Skeleton` into the host's root namespace (or `NbpfSkeletonNamespace`; a name that is not C# is mapped part by
part, `my-app` to `my_app`, `3d` to `_3d`, `class` to `@class`, and empty parts are dropped): the programs as
`BpfProgram` members, the maps typed (`BpfMap<K,V>`, per-CPU and sequence maps and the typed views of the other map
types; the map itself for an untyped ring buffer, a perf event array or a program array), a struct that is a key or a
value as the host's own type when it has a public one of that name and members laid out as the object's (same size, each
member at its offset with its size; one with the name and members but another layout is the error NBPFGEN002, unless a
type that does match exists), otherwise written into the class at the object's offsets, the read-only integer globals as
nullable `Options` properties (set before the verifier sees them) with their compiled-in values in `Defaults`, the
writable integer globals (`.data`, `.bss`) as get/set properties (below), and `Load(options)`, which reads the object
back from the resource the build embedded.

An editor's background (design-time) build compiles nothing, but `NbpfGetObjects` still answers it with the objects the
last real build wrote (listed in the program project's `obj/.../nbpf-objects.txt`), so the editor sees the skeleton
classes too; before the first real build there are none, and the editor shows errors at their uses until `dotnet build`
has run once.

`XdpDropSkeleton.Load(new() { BlockedPort = 9999 })`, `skeleton.Filter`, `skeleton.Drops[0u]`. It is a package of its
own, `Nbpf.SourceGen`, an analyzer that carries the two parsers beside it, and a dependency of `Nbpf.Userspace.All`, so
it reaches an application the way the loader does (`eng/pack-smoke.sh` builds a Debug application from the packages and
compiles code against a generated class).

Checked: the object description and the writer on real objects, two host `dotnet build` tests (the class has the
members; renaming the program's global is a compile error at the host's line that uses it), and, in a Linux container
(6.18), a test that loads the generated class, runs the program, reads the typed map and sets the global before load (it
needs the container's 4 GB: `CONTAINER_MEMORY=4G eng/test-linux.sh`; the default 1 GB hangs a build inside it).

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
disposes it before the object.

The object says it with a BTF decl tag on the event struct, `nbpf:ringbuf:<map name>` (a ring buffer's definition cannot
carry a value type: libbpf would give the map a value size, which the kernel refuses), which the generator reads; the
untyped `RingBuffer` has none and stays the map itself. libbpf reads the tag: `bpftool btf dump` lists it and `bpftool
prog loadall` loads the object (bpftool 6.8, in a Linux container).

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

A struct that is a map's value, a longest-prefix key or an
event can be declared in a third project, or in a package, that both the program and the host reference: the compiler
reads its layout from the assembly it is in (the targets give it every reference that is not the framework's, as
`--ref`, since a library does not copy a package's assemblies beside itself), and the host uses the very same CLR type
with `AsTyped<,>` and `AsRingBuf<>`.

Checked by two `dotnet build` tests (a project reference and a package, restored from a folder of its own) that read the
struct's size and member offsets back out of the object's BTF.

`RingBuffer<TEvent>` (`[MaxEntries(1 << 16)] static RingBuffer<PacketEvent> events;`) is a ring buffer that carries one
kind of event: `Output(in e)`, `Reserve()`, `Submit` and `Discard` take no type argument, so sending anything else is a
C# error, and it compiles to the same instructions and the same map as the untyped `RingBuffer` (checked, with the same
programs written both ways).

The untyped `RingBuffer` stays for a buffer that carries records of more than one type.

## Struct keys of hash maps

The hash-style maps (`HashMap`, `LruHashMap`, `PerCpuHashMap`, `LruPerCpuHashMap`) take
their key by `in`, as the longest-prefix trie always has (a by-value struct was refused, NBPF2011), so `HashMap<FlowKey,
ulong>` works and `flows.Lookup(key)` needs no change at the call; a scalar key still goes as before (the C# compiler
makes a temporary for `Lookup(0)`).

The `FlowCounts` fixture counts packets per (source, destination) and deletes a key, and passes in the kernel (6.18 in
the Linux container). The array maps keep their by-value `uint` key. The object carries the event type (a decl tag, see
the skeleton generator above).
