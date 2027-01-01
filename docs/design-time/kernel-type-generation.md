# Generating the kernel's types

`Vmlinux.TaskStruct`, `Vmlinux.XdpMd`, `Vmlinux.SkBuff`.

**The rule: everything is there, and nothing unused ships.** A user never copies a struct, an enum
or a flag out of a kernel header. Generated code carries the kernel's documentation comments where
the source has them, and an SPDX license line. A compiled `.bpf.o` holds only the BTF of the types
its program touched, as clang's output does, and a host binary holds only the types its code names.

**Names are PascalCase, always,** whatever the kernel calls them. The rule is mechanical so nobody has to guess a name:
split on underscores and on lower-to-upper changes, drop leading underscores, upper-case the first letter of each part,
keep an all-caps acronym of two or three letters (`Ip`, `Tcp`) as written in the kernel's lower case (`tcp_sock` is
`TcpSock`).

Enum members drop the prefix they all share, as `XdpAction.Pass` already does for `XDP_PASS`. **The generator never
invents a name and never numbers one.**

Where the rule gives two kernel names the same spelling (`sk_buff` and `__sk_buff`), or gives none (a name that starts
with a digit), it stops and says which, and the fix is a line in `eng/vmlinux/names.txt` that says what tells them apart
(`__sk_buff` is `UapiSkBuff`, a leading underscore elsewhere is a `Raw` prefix, `bpf_iter__task` is `BpfIterTaskCtx`).

The generated attribute still carries the real kernel name, which is what relocations and BTF matching use. Helpers were
already PascalCase.

Two groups, handled differently because their sizes differ by three orders of magnitude:

- **The UAPI surface** (context structs such as `xdp_md` and `__sk_buff`, enums, flags like
  `BPF_F_*`, program, map and attach type ids, helper signatures). It is small and stable, comes
  from the pinned `bpf.h` and the other UAPI headers, and ships in the main package. The headers'
  own comments become the XML docs, which is what IntelliSense then shows.
- **Kernel-internal types** (the roughly 100k types in vmlinux BTF). They come from the pinned BTF. Following a pointer
  to one goes through `KPtr<T>`'s accessors ([decision 9](../compiler/kernel-pointers.md)), so a type costs one
  near-empty marker plus one extension member per field.

  Each structure is also laid out in C#, in `Nbpf.Kernel.Structs`, with the BTF's size and offsets, for code that holds
  the bytes: a packet header read in place or copied out, or a copy on the host ([packet access](../compiler/packet-access.md)).

  BTF carries names and types but no comments, so these fields have no documentation beyond their kernel name and offset
  unless a later step reads the kernel source for kernel-doc text.

**Structures a program hands a helper** are of the UAPI surface, not the internal types, and are laid out from `bpf.h`
by `eng/gen-helpers.cs` (`HelperStructs.g.cs`, in `Nbpf.Kernel.Structs` of the core, with the header's comments;
`eng/gen-vmlinux.cs` leaves them to it).

The rule that picks them, applied to every helper of the table: **the newest `bpf.h` defines the structure, a helper
takes it by pointer as memory, and no helper says it is anything else.** A context or a socket is the kernel's memory; a
spin lock, a timer and a dynptr are objects with types of their own in `Nbpf.Kernel`; the structures the maps' members
take (`BpfPerfEventValue`) are declared there already.

What is left today is `bpf_fib_lookup`, `bpf_pidns_info`, `bpf_redir_neigh`, `bpf_sock_tuple`, `bpf_tunnel_key`,
`bpf_xfrm_state` and `btf_ptr`. Their `Bpf.*` stubs stay generic (`in T`, `ref T`), so they take the generated type and
a program's own layout alike.

**A structure that grew** is why each of those stubs also has an overload with a `size`, C's
`bpf_skb_set_tunnel_key(skb, &key, size, flags)`.

A helper refuses a size its kernel does not know, so a program built with today's whole type passes an older kernel the
size the structure had then, which the generator records from every release's header as `SizeFromLinux<x>_<y>` constants
(`bpf_tunnel_key` is 28 bytes before Linux 5.19 and 44 from it; `net/core/filter.c` of every supported series takes
both, the older ones only the first).

The compiler refuses a constant size beyond the type. A constant size larger than the structure was on the target
kernel, as the plain overload passes of a structure that has grown since, is a warning (NBPF5004, from the same
history); the verifier checks a size the compiler cannot see. The others have had one size.

**How the internal types ship** (decided): everything, pre-generated, split into packages named for what is in them.

The core, `Nbpf.Kernel.Types`, has the marker type of every structure (`Vmlinux.TaskStruct`, so a pointer to any of them
can be named) and the accessors of a curated list (`eng/vmlinux/roots.txt`: `task_struct` and what it embeds, `sk_buff`,
the packet headers and the `BPF_PROG_TEST_RUN` contexts that `Nbpf.Testing` reads and writes).

The rest of the accessors are in `Nbpf.Kernel.Types.Net`, `.Fs`, `.Mm`, `.Sched`, `.Block`, `.Trace`, `.Bpf`,
`.Security`, `.Drivers`, `.Virt`, `.Arch`, and `.Misc` for what the map does not know, so a project references only the
packages whose structures it reads.

BTF says nothing of subsystems, so which package a structure is in is a guess from the first word of its name, in
`eng/vmlinux/groups.txt`, kept by hand; `dotnet run eng/gen-vmlinux.cs -- --where <struct>` says where one is.

The packages are generated at build time from the pinned BTF (`eng/build-kernel-types.sh`), so the repository holds no
more than the core's source, and the core's accessors are what the compiler's tests read. The demand-driven alternative
this section used to describe (a scan for `Vmlinux.*`, generating the closure with pointer fields cut off) is not
needed: compiling everything is cheap, as measured below.

**What a field becomes** (`eng/gen-vmlinux.cs`, input `eng/vmlinux/*.btf.gz`, roots in `eng/vmlinux/roots.txt`, output
`src/Nbpf.Kernel.Types/Vmlinux.g.cs`): integers; enums (the integer type, with the enum named in the attribute, so the
object's BTF describes the member as an enum; a 64-bit one is described by a 32-bit enum of the same name, a compatible
kind that every kernel accepts); pointers to structures, and to anything else (void, integers, pointers to pointers,
functions) as a `KPtr<Vmlinux.Void>`; embedded structures, as the member's address; arrays read one element at a time
(`task.Comm(0)`; of integers, enums, pointers, or structures, whose element is its address); and bit-fields
(`task.InExecve`, read as libbpf does: a relocated unit, size and two shifts). Anonymous members with no name are
flattened into the parent. What is not generated is in the [compiler's open items](../compiler/open-items.md).

**The pinned BTF** is Ubuntu 26.04's 7.0.0-48-generic for x86_64. `eng/fetch-ubuntu-btf.sh` takes it from Ubuntu's kernel
package, verified by apt and a pinned hash (BTFHub stops at Ubuntu 20.04, which is older, because later releases ship
their BTF). The offsets in the attributes are therefore x86 7.0's and only defaults: a field that exists only on x86
(`fpu`) has a relocation that is poisoned on an arm64 kernel, harmless unless the program reaches it, and a field that
exists only on arm64 is not generated at all.

**Docs and license.** The packages ship their XML documentation (`GenerateDocumentationFile` in
`src/Directory.Build.props`); the accessors' docs are built from names and offsets only, because BTF carries no comments,
and kernel-doc from the source would need a struct-to-header mapping BTF does not have. Kernel-derived files carry an SPDX
line, and `REUSE.toml` states the license of every file: GPL-2.0-only, the kernel's own (GPL-3.0 until the tag
`gpl-3.0-final`). The kernel types are their own assembly so that kernel internals enter a build only where a program
reads them.
**Which modules are pinned** beside the kernel's BTF is computed from the release, not listed: `eng/fetch-ubuntu-btf.sh` takes every package of the release with
kernel modules, and `eng/scan-module-btf.cs` keeps each module whose own BTF has a kfunc (`bpf_kfunc`) or a struct_ops structure (`bpf_struct_ops_<name>`),
which is what a program can use of it (SMC's `smc_hs_ctrl` is such a structure, which a `[StructOps]` class can implement): 8 of 7,021 in the pinned release (2026-12-31). The packages are pinned by sha256 (`eng/vmlinux/packages.sha256`), and a
package the release has and the file does not stops the script, so a newer kernel needs no edit of a list.

**Measured** on the pinned BTF, Ubuntu 26.04's Linux 7.0.0-48-generic for x86_64 (`eng/fetch-ubuntu-btf.sh`; 11,861
structures and unions, a 7.0 MiB BTF): the core, `Nbpf.Kernel.Types`, is 0.6 MiB (a marker type for every structure and
394 accessors for the curated ones; 566 accessors today), and the other accessors are 12 packages totalling 15.4 MiB,
the largest `Misc` (4,933 structures, 27,281 accessors, 5.9 MiB) and `Drivers` (2.8 MiB), built one after another in
about a minute.

BTF names no source file or subsystem, so which package a structure is in is a guess from the first word of its name,
and `Misc` is where the guesses give out. (The first measurement, on a 7,515-structure minimal-config BTF, was 10.5 MiB
in one assembly in 11.5 s with a peak of 1.7 GB; that is the figure the next paragraph is about.)

**With the value types** (issue #41), [a layout for every structure](../compiler/packet-access.md), measured on the same BTF: the 12 group packages grew from 15.8 to 17.8 MB and the core is
1.3 MB, and building the groups one after another went from 54 s to 75 s. A structure that one package's structure embeds by value is in the core, so no package
needs another.

**What the first attempt cost, and why.** Put in one class (`Vmlinux`) the same accessors took about 2.5 minutes and, in
the shared compiler server (`VBCSCompiler`), around 10 GB, which is more than a small development machine has.

The implementation of an extension member is a static method of the class that holds the block, so one class meant
thousands of overloads of `get_Pid`, `get_Next` and the like, and the compiler's duplicate-member checks grow with the
square of the overloads of one name: 21,594 accessors took 44 s and 3,600 structures of them 1.6 GB, against 5.8 s and
1.1 GB once each structure's accessors were a static class of its own (`TaskStructAccessors`).

That is what the generator does now, and the whole kernel compiles with no errors, which also checks the generator's
output for every structure. XML doc comments were not the cost (the same peak without them). The marker types stay
nested in `Vmlinux`.

If you see a compiler server holding many GB, it is a long-lived shared one that has compiled something large: `dotnet
build-server shutdown` frees it, and a build with `-p:UseSharedCompilation=false` does not leave one behind.

**What is still open:** the list of structures in the core (`roots.txt`) grows by need. (The pinned BTF is a distro kernel's, so the sizes above are
measured, not estimated.)

For the value structs host code can copy, `LayoutKind.Explicit` with `[FieldOffset]` taken from BTF
([C# structs from BTF](../loader/structs-from-btf.md)) still applies, and the pointer-cut rule
keeps their closure small. How compiled C# programs follow pointers into these types: [kernel pointers](../compiler/kernel-pointers.md).
