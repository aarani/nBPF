# Nbpf.Kernel.Types

Everything in this assembly that is generated (`Vmlinux.g.cs`) comes from the BTF of Ubuntu 26.04's Linux 7.0.0-48-generic for x86_64
(`eng/vmlinux/`, cut out of Ubuntu's kernel package by `eng/fetch-ubuntu-btf.sh`): the names of kernel structures and their fields, their sizes and their offsets. The Linux kernel is licensed
GPL-2.0, and these files are `SPDX-License-Identifier: GPL-2.0-only`, which is also the license of the whole repository (see
`LICENSE` and `REUSE.toml`).

It also has, in `Nbpf.Kernel.Structs`, value types with the layout of the kernel's structures (packet headers among them), from the same BTF; the ones no other package
embeds are in the group packages. The exception is the structures a program hands a helper on its stack (`HelperStructs.g.cs`: `bpf_fib_lookup`,
`bpf_tunnel_key` and the rest), which `eng/gen-helpers.cs` writes from the kernel's UAPI header `linux/bpf.h` (`GPL-2.0 WITH Linux-syscall-note`), with
the header's comments.

It is the core of a family: this assembly has the marker type of every kernel structure and the accessors of a curated few, and the accessors of the rest are in
packages named for what is in them (`Nbpf.Kernel.Types.Net`, `.Fs`, `.Mm`, ...), generated at build time by `eng/build-kernel-types.sh` from the pinned BTF
(`src/Nbpf.Kernel.Types.Groups`). They have the same origin and the same license.

So does `Nbpf.Kernel.Types.Tracepoints`, the context types of the tracepoints (`eng/gen-tracepoints.cs`): the names, offsets and sizes are what the kernel's tracefs
says of each event (`eng/tracefs/`), and the structures their reads are relocated against are the BTF's.

It is still a separate assembly, on purpose: `Nbpf.Kernel` has the authoring surface (maps, helpers, attributes, `KPtr<T>`) and takes
from the kernel only what its UAPI headers publish (helper ids, `xdp_action`), which the kernel licenses `GPL-2.0 WITH Linux-syscall-note`.
Only a program that reads kernel structures references this assembly, so that is the only place kernel internals enter a build.

The BTF has no text of the kernel's source, and the documentation comments of what comes from it are this project's own words; only `HelperStructs.g.cs`
carries comments of the kernel's, those of its UAPI header.
