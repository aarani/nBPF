# Nbpf.Kernel.Types

Everything in this assembly that is generated (`Vmlinux.g.cs`) comes from the BTF of a Linux kernel
(`eng/vmlinux/`, built from Linux 6.18.64): the names of kernel structures and their fields, their sizes and their
offsets. The Linux kernel is licensed GPL-2.0 (and the files here say `SPDX-License-Identifier: GPL-2.0`).

It is a separate assembly on purpose. The rest of this repository does not contain anything derived from the kernel's
internal structures: `Nbpf.Kernel` has the authoring surface (maps, helpers, attributes, `KPtr<T>`), and what it takes from
the kernel's headers is the UAPI (helper ids, `xdp_action`), which the kernel licenses `GPL-2.0 WITH Linux-syscall-note`.
Only a program that reads kernel structures references this assembly.

No text from the kernel's source is copied here: BTF has none, and the documentation comments are this project's own words.

Which license the repository itself is under, and whether it can sit with these files, is not decided here: COMPILER.md, decision 10.
