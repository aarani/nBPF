---
title: Load an object file you already have
sidebar_position: 2
---

# Load an object file you already have

The loader half of nBPF does not care who compiled a program. If you already have a BPF object file (a `.bpf.o`, from an existing
project or another toolchain), a .NET application can load it, attach its programs and use its maps, with no libbpf and no native
library. This part of nBPF is the mature one, and works on Linux 5.4 and newer.

Add the loader to your application:

```bash
dotnet add package Nbpf.Userspace.All --prerelease
```

## Load and attach

Say the object has an XDP program named `Filter` and an array map named `drops`:

```csharp
using Nbpf.Core;
using Nbpf.Core.ObjectFile;

using var obj = BpfObject.Load(File.ReadAllBytes("xdp_drop.bpf.o"));
using var attachment = obj.Programs["Filter"].AttachXdp("eth0");   // detaches when disposed

Console.WriteLine("dropping, press Enter to stop");
Console.ReadLine();

var drops = obj.Maps["drops"].AsTyped<uint, ulong>();
Console.WriteLine($"dropped {drops[0u]} packets");
```

- `BpfObject.Load` reads the file, creates its maps, applies CO-RE relocations against the running kernel and loads every
  program. A program the verifier refuses throws `BpfVerifierException` with the kernel's log.
- `obj.Programs` and `obj.Maps` are found by the names they have in the object file.
- `AsTyped<TKey, TValue>()` gives a map with C# types for its key and value. You say what they are, and the sizes are checked
  against the map.

## Ways to attach

A `BpfProgram` has a method for each kind of hook:

| Program | Method |
|---|---|
| XDP | `AttachXdp("eth0")` |
| tc | `AttachTc("eth0")` |
| netkit | `AttachNetkit("nk0")` |
| Tracepoint | `AttachTracepoint()` |
| Kprobe, kretprobe | `AttachKprobe()` |
| Uprobe | `AttachUprobe()` |
| cgroup | `AttachCgroup("/sys/fs/cgroup/...")` |
| fentry, fexit | `AttachTracing()` |

Where the object file already names the target (a tracepoint program's section says which tracepoint), the method needs no
argument. Each returns an attachment; dispose it to detach.

## Events and settings

```csharp
using var ring = obj.Maps["events"].AsRingBuf<MyEvent>();
ring.Consume((scoped ref readonly MyEvent e) => Console.WriteLine(e.Pid), cancellationToken);
```

Constants of the program (its `.rodata`) can be set before the verifier sees them, through `BpfLoadOptions`:

```csharp
using var obj = BpfObject.Load(bytes, new BpfLoadOptions { Constants = new Dictionary<string, long> { ["blocked_port"] = 9999 } });
```

## When the program is C# too

If the program is written in C# in a project your application references, you need no file and none of the names above. The
application's build carries the compiled objects inside its own assembly, so this also works published as a single file, and it
generates a typed class for each program. That is what the [tutorial](../tutorial/setup.md) uses from its first chapter:

```csharp
using var xdp = XdpDropSkeleton.Load(new() { BlockedPort = 9999 });
using var attachment = xdp.Filter.Attach("eth0");
Console.WriteLine(xdp.Drops[0u]);
```

| In the program | In the generated class |
|---|---|
| A `static readonly` integer | An option of `Load`, set before the verifier sees the program |
| An integer global the program writes | A get and set property over the memory the program uses |
| A map | A member typed by the object, such as `BpfMap<uint, ulong>` |
| A `RingBuffer<TEvent>` | A `BpfRingBuf<TEvent>`, ready to consume |
| A program | Typed by its kind (`XdpProgram`, `TcProgram`, ...), so attaching it another way does not compile |

A struct that is a key, a value or an event is your own type when a project both sides reference declares a public one of that name
(one laid out differently is a build error), and is otherwise written into the class.

Without the generated classes, `BpfObject.Load(typeof(XdpDrop))` loads the same embedded object, and you find programs and maps by
name. That call throws under NativeAOT ([#61](https://github.com/aarani/nBPF/issues/61)); the generated classes do not make it.

Every kind of program, with its section names, attach calls and the kernel release it needs, is under
[attaching programs](/guide/docs/attach/how-attaching-works) in the project documents.
