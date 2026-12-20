# Nbpf.Kernel.Types

Everything in this assembly that is generated (`Vmlinux.g.cs`) comes from the BTF of a Linux kernel (`eng/vmlinux/`, built from
Linux 6.18.64): the names of kernel structures and their fields, their sizes and their offsets. The Linux kernel is licensed
GPL-2.0, and these files are `SPDX-License-Identifier: GPL-2.0-only`, which is also the license of the whole repository (see
`LICENSE` and `REUSE.toml`).

It is still a separate assembly, on purpose: `Nbpf.Kernel` has the authoring surface (maps, helpers, attributes, `KPtr<T>`) and takes
from the kernel only what its UAPI headers publish (helper ids, `xdp_action`), which the kernel licenses `GPL-2.0 WITH Linux-syscall-note`.
Only a program that reads kernel structures references this assembly, so that is the only place kernel internals enter a build.

No text from the kernel's source is copied here: BTF has none, and the documentation comments are this project's own words.
