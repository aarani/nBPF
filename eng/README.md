# Scripts

```
eng/test-linux.sh      Runs the Linux-only tests in a privileged container
eng/container-runtime.sh  Picks Apple `container` (macOS) or docker for the above
eng/gen-fixtures.sh    Regenerates the checked-in test fixtures via clang
eng/gen-oracles.sh     Regenerates the compiler's clang oracles (ISA v3)
eng/fetch-uapi.sh      Downloads the kernel's UAPI headers at every release (bpf.h for the helper table, others for constants), and the networking ones of the
                       newest release (--newest: only those of the newest)
eng/gen-net-constants.cs  Generates the loader's networking constants and the netfilter enums from those headers, and CgroupIteratorOrder and a map flag from the pinned
                       kernel BTF (dotnet run; CI runs it with --check)
eng/gen-helpers.cs     Generates the compiler's helper table, the Bpf.* stubs and the layouts of the structures helpers take (dotnet run)
eng/gen-bpf-uapi.cs    Generates the loader's bpf(2) commands, attach types and info structures from the pinned kernel BTF (dotnet run; CI runs it with --check)
eng/gen-lsm-hooks.cs   Generates the compiler's list of the security hooks that answer a bool (the pinned release's kernel/bpf/bpf_lsm.c) and of the hooks and
                       security_* functions whose parameters newer releases changed (their headers), from sources it downloads once and checks against pinned
                       sha256s (dotnet run; CI runs it with --check)
eng/gen-vmlinux.cs     Generates the kernel-structure accessors (Vmlinux.g.cs, and each group's) from the pinned BTF in eng/vmlinux/ (dotnet run)
eng/gen-tracepoints.cs Generates the context types of the tracepoints from the formats in eng/tracefs/ and the pinned BTF (dotnet run; Group.csproj runs it)
eng/dump-tracefs.sh    Writes the formats of the running kernel's tracepoints (the content of a file in eng/tracefs/)
eng/gen-site-docs.sh   Writes the website's generated pages: the API reference (DefaultDocumentation, a tool in .config/dotnet-tools.json, from the libraries' XML docs)
                      and the project pages (the repository's Markdown files); eng/gen-site-docs.cs finishes them, writes the data of the availability
                      matrix, and checks that every code sample of the learning pages is the file of examples/Tutorial it names
eng/pack.sh            Makes every NuGet package into artifacts/packages (a local feed; the release job in ci.yml publishes them)
eng/pack-smoke.sh      Builds a program from those packages, restored from that feed alone, and runs the tool package on it
eng/tutorial-smoke.sh  Builds examples/Tutorial from those packages; with --run, runs each chapter's application and the tests as root and checks them
eng/interop-bpftool.sh, eng/interop-libbpf-objects.sh  Interop with libbpf in both directions (CI's `interop` job): bpftool loads every object our compiler writes; our loader runs the libbpf-style programs of tests/Interop
eng/interop-expected-failures.txt  The objects the first of them expects libbpf or the verifier to refuse
eng/interop-libbpf-oracle.sh  The differential oracle (docs/testing/testing-strategy.md, same job): libbpf and our loader relocate every clang-built object of the tests, and the instructions are compared
eng/oracle-expected-differences.txt  Where the two are known to differ, with the issue that tracks it
eng/check-doc-links.sh  Checks that every docs.ebpf.io link in the sources is a page that exists (the weekly doc-links.yml workflow)
eng/cla.cs             Checks that the authors of a pull request agreed to the contributor agreement (CLA.md), records it when one signs with a comment, and sets the
                      commit status "CLA" (the CLA workflow, cla.yml; the record is signatures.json on the branch cla-signatures)
eng/version.sh         The version of the checked-out commit, from the git tags (MinVer, in eng/version/); eng/check-release-tag.sh refuses a release tag that must not be published
eng/build-kernel-types.sh  Builds the group packages (Nbpf.Kernel.Types.Net, ...) from it
eng/fetch-ubuntu-btf.sh  Writes the pinned kernel BTF, and that of the modules with kfuncs or a struct_ops structure of their own (every module package of Ubuntu's release, verified by apt and the hashes in eng/vmlinux/packages.sha256, which --pin rewrites), to eng/vmlinux/
eng/scan-module-btf.cs Finds those modules, by the BTF of every module in the packages; the script above runs it, and nothing names a module
eng/extract-vmlinux-btf.cs  Cuts the .BTF section out of a kernel boot image or a module (`dotnet run eng/extract-vmlinux-btf.cs -- <vmlinuz or .ko.zst> <out.btf>`); eng/fetch-ubuntu-btf.sh and eng/gen-kernel-btf.sh run it in the .NET SDK container
eng/gen-helper-probes.sh  Records which helpers each program type may call, on the running kernel
eng/kernel/versions.tsv  The kernels eng/build-kernel.sh can build (sha256, builder image, config fragments); Live kernels boots nine of them
eng/helper-probes/     The recorded results per kernel
eng/gen-kernel-btf.sh  Regenerates the minimized 5.4/6.8 kernel BTF fixtures
eng/btf-matrix.tsv     The distribution kernels of the CO-RE portability matrix (docs/testing/testing-strategy.md): where their BTF is downloaded from, pinned by sha256
eng/btf-matrix-expected-failures.txt  The CO-RE relocations of the fixtures a kernel of the matrix cannot satisfy, and why
eng/fetch-btf-matrix.sh  Downloads that BTF to artifacts/btf-matrix (CI caches it)
eng/build-kernel.sh    Builds BPF-capable kernels: arm64 for Apple `container`, x86_64 and arm64 for QEMU
eng/kernel/            Their base config (Apple's default kernel) and config fragments
eng/kernel/testmod/    The module the module BTF tests load (C), which eng/build-kernel.sh builds for the QEMU kernels from 6.1 on
eng/supported-kernels.tsv  The supported kernel series: the one list KERNELS.md, Live kernels and dotnet nbpf agree on
eng/publish-kernels.cs Publishes built kernels, and their sources, to the registry dotnet nbpf fetches them from
eng/guest-image.cs     Builds the image of dotnet nbpf's guest (src/Nbpf.Tool/Guest/Dockerfile) and publishes it to ghcr.io; `-- root <tar>` builds it for --guest-root
eng/bump-guest-pins.cs Moves the pins of dotnet nbpf's guest (those of its Dockerfile, and vstest's); the Guest pins workflow runs it monthly
                       (docs/guest-image-and-test-runner-pins.md)
eng/tool-demo.sh       Runs dotnet nbpf on the examples as a user would, on Linux, macOS and Windows (CI)
```
