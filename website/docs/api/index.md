---
title: API reference
sidebar_label: Overview
sidebar_position: 0
slug: /api
---

# API reference

Generated from the XML documentation of the libraries, so it is always the code's own wording, and rebuilt on every push to `main`.

| Library | What it is | Package |
|---|---|---|
| [Nbpf.Core](Nbpf.Core/Nbpf.Core.md) | The loader: `BpfObject`, maps, ring buffers, programs and every way of attaching them. Code that runs in your program. | [`Nbpf.Core`](https://www.nuget.org/packages/Nbpf.Core) |
| [Nbpf.Extensions.Hosting](Nbpf.Extensions.Hosting/Nbpf.Extensions.Hosting.md) | Programs as hosted services of a .NET host: dependency injection, events, logging, metrics and a health check. | [`Nbpf.Extensions.Hosting`](https://www.nuget.org/packages/Nbpf.Extensions.Hosting) |
| [Nbpf.Kernel](Nbpf.Kernel/Nbpf.Kernel.md) | What C# programs that run in the kernel are written against: attributes, typed maps, helper stubs, XDP and tc contexts, the packet cursor. Compiled to BPF by `Nbpf.Compiler`. | [`Nbpf.Kernel`](https://www.nuget.org/packages/Nbpf.Kernel) |
| [Nbpf.Btf](Nbpf.Btf/Nbpf.Btf.md) | A BTF reader and the CO-RE relocation resolver. | [`Nbpf.Btf`](https://www.nuget.org/packages/Nbpf.Btf) |
| [Nbpf.Elf](Nbpf.Elf/Nbpf.Elf.md) | An ELF reader, for BPF objects. | [`Nbpf.Elf`](https://www.nuget.org/packages/Nbpf.Elf) |

| [Nbpf.Kernel.Types](Nbpf.Kernel.Types/Nbpf.Kernel.Types.md) | The kernel's own structures, generated from its BTF, for programs that read kernel memory: a type for each of thousands of structures, and accessors for the common ones. **GPL-2.0-only**: see below. | [`Nbpf.Kernel.Types`](https://www.nuget.org/packages/Nbpf.Kernel.Types) |

:::warning The kernel's structures are GPL-2.0-only
`Nbpf.Kernel.Types` and the `Nbpf.Kernel.Types.*` packages are generated from the Linux kernel's BTF: the names of its structures and fields, their sizes and their offsets. The kernel is licensed
GPL-2.0, so these types are `GPL-2.0-only`, which is also the license of nBPF as a whole. Every page of that section says so. No text from the kernel's source is copied, and the documentation comments are this project's own words.
See [the notice](https://github.com/aarani/nBPF/blob/main/src/Nbpf.Kernel.Types/NOTICE.md) and the [license](https://github.com/aarani/nBPF/blob/main/LICENSE).
:::

The other `Nbpf.Kernel.Types.*` packages (`.Net`, `.Fs`, `.Mm`, `.Sched` and the rest) have the accessors of the structures that are not in the core, made from the same BTF at build time; their pages are not here.
