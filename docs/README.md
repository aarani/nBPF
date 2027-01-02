# Documentation

Design and reference documents of nBPF, one topic to a file. The user guides and tutorial are on [nbpf.io](https://nbpf.io)
(`website/docs/learn`). Find the file by its name and the line here; a new document gets a line here.

## The project

- [goals-and-scope.md](goals-and-scope.md): what nBPF is for, what it will not do, why it is managed code rather than libbpf, and the intended user experience.
- [roadmap-and-phases.md](roadmap-and-phases.md): the phases 0 to 8, what is done in each, and what is out of scope for now.
- [risks.md](risks.md): what could go wrong with the plan (CO-RE, the kernel's API surface, verifier messages, generator speed) and what is done about it.
- [prior-art-and-glossary.md](prior-art-and-glossary.md): libbpf, cilium/ebpf, Aya, BCC and bpftool, and what the eBPF terms mean.
- [packages.md](packages.md): every NuGet package, what is in it and its target framework.
- [guest-image-and-test-runner-pins.md](guest-image-and-test-runner-pins.md): what `dotnet nbpf`'s guest is built from, how each part is pinned, and who moves the pins.
- [releasing.md](releasing.md): how versions come from git tags, and how a tag publishes the packages to nuget.org.
- [repository-layout.md](repository-layout.md): what is in every directory of src/, tests/ and examples/.

## The loader

- [loader/bpf-syscall-layer.md](loader/bpf-syscall-layer.md): how bpf(2) is called, its attribute structures, handles and the typed exceptions for errno.
- [loader/elf-reader.md](loader/elf-reader.md): Nbpf.Elf: which sections of a BPF object are read, and why it is its own netstandard2.0 assembly.
- [loader/btf-parser.md](loader/btf-parser.md): Nbpf.Btf: the type graph, split BTF of modules, vmlinux BTF and .BTF.ext records.
- [loader/object-loading.md](loader/object-loading.md): what BpfObject.Load does with a .bpf.o: maps, global data, the object's BTF, older kernels, typed map views.
- [loader/relocations-and-co-re.md](loader/relocations-and-co-re.md): the order relocations are applied in: BTF, maps, global data, subprograms, CO-RE and externs.
- [loader/kernel-feature-probes.md](loader/kernel-feature-probes.md): how the loader asks the running kernel what it has, the errors that name the release, and the fallbacks.
- [loader/maps.md](loader/maps.md): BpfMap, per-CPU maps, the views of the other map types and batch operations.
- [loader/ring-and-perf-buffers.md](loader/ring-and-perf-buffers.md): how events are consumed: mapping, epoll, threads, and the two APIs.
- [loader/structs-from-btf.md](loader/structs-from-btf.md): the rules that turn a BTF struct into a C# one.

## Attaching programs

- [attach/how-attaching-works.md](attach/how-attaching-works.md): the mechanism and fallback for every kind of hook, netlink, and why bpf_link is preferred.
- [attach/xdp.md](attach/xdp.md): AttachXdp, its modes, bpf_link and netlink, multi-buffer XDP.
- [attach/tc-and-netkit.md](attach/tc-and-netkit.md): AttachTc and AttachNetkit, TCX and netlink, the order of programs on a hook.
- [attach/cgroup.md](attach/cgroup.md): every cgroup hook with its section name and release, AttachCgroup and sock_ops.
- [attach/tracepoints-kprobes-uprobes.md](attach/tracepoints-kprobes-uprobes.md): attaching one probe at a time: section names, tracefs, which binary and which processes.
- [attach/kprobe-multi-and-uprobe-multi.md](attach/kprobe-multi-and-uprobe-multi.md): one program on every function that matches a pattern, the per-function fallback and sessions.
- [attach/usdt.md](attach/usdt.md): AttachUsdt, what the loader reads from the binary, libbpf's two spec layouts and the limits.
- [attach/fentry-and-fexit.md](attach/fentry-and-fexit.md): loading against a function's BTF (modules too) and attaching.
- [attach/lsm-iterators-struct-ops-freplace.md](attach/lsm-iterators-struct-ops-freplace.md): raw and BTF tracepoints, fmod_ret, LSM, iterators, syscall, perf_event, struct_ops, freplace: sections, releases and host calls.
- [attach/sockets-netfilter-and-lwt.md](attach/sockets-netfilter-and-lwt.md): section names, releases and attach calls, and which attachments replace others.
- [attach/replacing-programs.md](attach/replacing-programs.md): Update without detaching, for each mechanism.
- [attach/listing-and-querying.md](attach/listing-and-querying.md): programs, maps, links and BTF by id, BpfQuery and InterfaceAttachments.Query.
- [attach/pinning-and-privileges.md](attach/pinning-and-privileges.md): bpffs pins, maps by descriptor, what an unprivileged process can do, memlock and capabilities.

## The C# to BPF compiler

- [compiler/goal-scope-and-decisions.md](compiler/goal-scope-and-decisions.md): what the C# to BPF compiler is, what is out on purpose, and the numbered decisions.
- [compiler/authoring-surface.md](compiler/authoring-surface.md): Nbpf.Kernel: attributes, maps, contexts and helpers as C# programs see them, with samples.
- [compiler/kernel-pointers.md](compiler/kernel-pointers.md): KPtr<T>, how a program follows kernel pointers, and which reads are direct or probe reads.
- [compiler/pipeline-il-reader-and-ir.md](compiler/pipeline-il-reader-and-ir.md): from Roslyn's IL to SSA IR, and the null-check analysis.
- [compiler/restriction-checker.md](compiler/restriction-checker.md): the C# that BPF cannot express, its diagnostics and the stack accounting.
- [compiler/backend-and-object-writer.md](compiler/backend-and-object-writer.md): instruction selection, register allocation, and the ELF, BTF and BTF.ext it writes.
- [compiler/command-line.md](compiler/command-line.md): dump, ir, asm, obj and verify, run from the repository.
- [compiler/helpers.md](compiler/helpers.md): the generated helper table, which program types may call what, and helpers that take more than integers.
- [compiler/map-types.md](compiler/map-types.md): every map type beyond the array and hash tables, as C# declarations.
- [compiler/kfuncs-and-externs.md](compiler/kfuncs-and-externs.md): kfunc stubs, iterators, allocated objects, per-CPU variables and __ksym.
- [compiler/tail-calls-and-subprograms.md](compiler/tail-calls-and-subprograms.md): program arrays and BPF-to-BPF calls.
- [compiler/loop-bounds.md](compiler/loop-bounds.md): which loops the compiler can prove bounded, and NBPF6001.
- [compiler/ring-buffer-events-and-constants.md](compiler/ring-buffer-events-and-constants.md): Output, Reserve and Submit, and static readonly fields set before load.
- [compiler/verifier-messages.md](compiler/verifier-messages.md): how the kernel verifier's log becomes an NBPF7 diagnostic.
- [compiler/msbuild-integration.md](compiler/msbuild-integration.md): the targets, incremental builds, the optimized-IL rule, embedding objects in the host and the packages.
- [compiler/skeleton-classes.md](compiler/skeleton-classes.md): the typed class generated for each embedded object, writable globals, typed ring buffers and shared structs.
- [compiler/packet-access.md](compiler/packet-access.md): header types, the packet cursor and what is refused at compile time.
- [compiler/program-types-and-contexts.md](compiler/program-types-and-contexts.md): the generated context types and the attribute of each program type.
- [compiler/tracing-programs.md](compiler/tracing-programs.md): typed arguments of fentry, kprobes, uprobes, USDT, LSM and struct_ops programs, and tracepoint fields.
- [compiler/design-rules.md](compiler/design-rules.md): the rules to hold to while changing the compiler.
- [compiler/milestones.md](compiler/milestones.md): M0 to M14, what each had to do and whether it is done.
- [compiler/open-items.md](compiler/open-items.md): what is still open and everything that remains.

## Design-time surfaces (the plan)

- [design-time/type-provider-surfaces.md](design-time/type-provider-surfaces.md): the plan for types generated at design time: why, the skeleton and the attach surface.
- [design-time/kernel-type-generation.md](design-time/kernel-type-generation.md): every kernel type generated from pinned BTF, split into packages and trimmed from output (P3).
- [design-time/verifier-analyzer-and-pinned-btf.md](design-time/verifier-analyzer-and-pinned-btf.md): the planned editor-time verifier (P4), why generation uses a checked-in BTF, and what a generator may not do.
- [design-time/build-pipeline-and-cli.md](design-time/build-pipeline-and-cli.md): the plan for clang-built programs in a .NET build, and the dotnet nbpf tool.
- [design-time/running-on-other-kernels.md](design-time/running-on-other-kernels.md): what a run of dotnet nbpf does, which kernels, acceleration and where the kernels come from.
- [design-time/guest-image.md](design-time/guest-image.md): the guest's image and initramfs: what is in them, who publishes the image, what the tool trusts, and what was rejected.

## Testing

- [testing/running-tests.md](testing/running-tests.md): the test projects, the commands that need no kernel, fixtures, oracles and goldens.
- [testing/test-kernels.md](testing/test-kernels.md): eng/test-linux.sh, the container kernels, the QEMU kernels of CI and how to boot one.
- [testing/testing-strategy.md](testing/testing-strategy.md): test runs, the libbpf differential oracle, the CO-RE portability matrix and live kernels.
- [testing/compiler-tests.md](testing/compiler-tests.md): loading in real kernels, the 5.15 floor, golden outputs, fuzzing and selftest shapes.
- [testing/tool-on-each-system.md](testing/tool-on-each-system.md): dotnet nbpf on each CI host: what accelerates it, boot times, sizes and other architectures.
- [testing/attach-tests.md](testing/attach-tests.md): what a test of attaching has to work around to count exactly.

## Elsewhere

- [../eng/README.md](../eng/README.md): what every script in eng/ does.
- [../website/README.md](../website/README.md): how nbpf.io is built.
- [../KERNELS.md](../KERNELS.md): which kernels are supported.
