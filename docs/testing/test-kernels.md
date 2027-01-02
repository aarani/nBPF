# Running the tests on a kernel: containers and QEMU

The `Nbpf.Core` tests exercise real `bpf(2)` syscalls and need `CAP_BPF` (or
`CAP_SYS_ADMIN`) on a Linux kernel, so they won't run on macOS/Windows hosts
directly — they skip rather than fail. Run them in a privileged Linux
container instead:

```bash
eng/test-linux.sh
```

This runs `dotnet test` inside `mcr.microsoft.com/dotnet/sdk:10.0`, with NuGet packages cached in a named volume. On
macOS it uses Apple's `container` CLI (`--cap-add ALL`; every container is its own VM, and `container system start` must
have run). Elsewhere, including CI, it uses `docker run --privileged`. Set `CONTAINER_RUNTIME=docker|container` to
choose.

Containers start without tracefs or bpffs, so the script mounts them at `/sys/kernel/tracing` and `/sys/fs/bpf` before
running the tests (`dotnet nbpf`'s guest mounts them too). Where that isn't possible, the tracepoint attach and pinning tests
skip with the reason.

Apple's default kernel has `bpf(2)` but no `CONFIG_FTRACE`/`KPROBES` and no
`CONFIG_DEBUG_INFO_BTF`, so tracepoint programs fail to load with `EINVAL` and
`/sys/kernel/btf/vmlinux` is absent. Under it, the tests that need tracepoint
programs (the object loads, the probe_read fallback) and the two kernel-BTF
tests skip with the reason, while maps, ring buffers and hand-assembled
programs pass. CI's Ubuntu kernel runs the full suite.

## Container kernels

To run everything locally, boot a BPF-capable kernel instead (`container run
-k`) by setting `CONTAINER_KERNEL`:

```bash
run=$(gh run list -R aarani/nBPF -w container-kernel.yml -b main -s success -L 1 --json databaseId -q '.[0].databaseId')
```

```bash
gh run download "$run" -R aarani/nBPF -n container-kernel-6.18.64 -D artifacts/kernel
```

```bash
CONTAINER_KERNEL=artifacts/kernel/vmlinux-6.18.64-nbpf eng/test-linux.sh
```

The same works with `container-kernel-6.8.12` and `vmlinux-6.8.12-nbpf`, the 6.8
kernel phase 2's cross-kernel exit criterion boots. 6.18.64 is the everyday one.

Each kernel is Apple's default kernel config (`eng/kernel/kata-6.18.15.config`) plus the BPF and tracing options in
`eng/kernel/nbpf.config`, built from a pinned kernel.org tarball by `eng/build-kernel.sh`.

Options that exist only from a release on are in `eng/kernel/nbpf-since-<version>.config`, merged for that version and
newer ones (LSM programs, HID-BPF, sched_ext, the BPF qdisc), and those whose first release depends on the architecture
in `eng/kernel/nbpf-<arch>-since-<version>.config`, merged for that architecture only (fprobe: x86_64 from 5.18, arm64 from
6.14, so the 6.8 container kernel has none).

Kernels before 6.10 also merge `eng/kernel/nbpf-pre-6.10.config`, which turns on module support: until then, `BPF_JIT`
and `KPROBES` depend on it. Prebuilt distro kernels don't work here: they ship vsock, virtiofs and overlayfs as modules,
and `container` boots without an initramfs.

Building takes a few GB of RAM, so it runs in CI: the **Container kernel** workflow
(`.github/workflows/container-kernel.yml`, native arm64 runner) builds every pinned version on pushes to `main` that
change those files, or when run manually, and uploads each as a `container-kernel-<version>` workflow artifact, as
downloaded above.

It doesn't run on PRs: GitHub matches PR path filters against the whole PR, so every push would rebuild every kernel. A
manual run can name just the versions it needs:

```bash
gh workflow run container-kernel.yml -R aarani/nBPF -f kernels='["6.8.12"]'
```

Artifacts expire after 90 days; rerun the workflow from the Actions tab to get a
fresh one. To build locally anyway, run `eng/build-kernel.sh` (`KERNEL_VERSION`
picks the version; output in `artifacts/kernel/`, git-ignored). After editing a
fragment, `CONFIG_ONLY=1 eng/build-kernel.sh` checks in about a minute, without
compiling, that every option in it survives `make olddefconfig`.

## Older kernels, in QEMU

Apple's `container` can't run processes on kernels before 5.6: a 5.4 kernel builds and boots, but its in-VM agent
fails with `ENOSYS`, most likely on `openat2`. So the **Live kernels** workflow (`.github/workflows/live-kernels.yml`)
runs the Linux suite on those in QEMU/KVM on a GitHub runner, on every push to `main` and every PR, and on a release tag
before anything is published.

It covers nine kernels: 5.4.302 and 5.10.276 (the loader suite and, of the compiled programs, the checksum rewrites of
`KernelChecksumTests` and the tunnel keys of `KernelTunnelKeyTests`), and 5.15.227, the C# compiler's floor, 6.1.196,
6.6.166, 6.12.123, 6.18.64, 7.3.11 and 7.4 (the loader suite and the compiled-program tests).

The test projects are built once, by a job of their own, and each kernel job downloads their `bin/` as an artifact of
the run and gives the built test DLLs to [`dotnet nbpf`](../design-time/running-on-other-kernels.md) (`src/Nbpf.Tool`),
the tool a user's project runs on the same kernels. The guest gets the sources and fixtures the tests open at the paths
they were built with (`--include`).

Each kernel comes from `KERNEL_FLAVOR=qemu eng/build-kernel.sh`: an x86_64 bzImage from the kernel's own defconfig and
KVM guest config, plus `eng/kernel/qemu-x86.config`, `eng/kernel/qemu-net.config` (the networking a test sets up with
the guest's commands) and the same BPF fragments. 5.4 builds in a Debian bullseye container (gcc 10, pahole 1.20) and
fetches bullseye from `archive.debian.org`, now that its security updates are gone from the regular mirrors.

The kernel is cached on the build script and fragments, so it's only rebuilt when they change. From 6.1 the build also
makes the tests' module, `nbpf_testmod` (`eng/kernel/testmod`: kfuncs, a function and a tracepoint to trace, a per-CPU
variable and, from 6.12, a struct_ops), which the guest loads before the tests (`--module`), so that the module BTF cases
run on kernels with no distribution modules.

The workflow also uploads it as a workflow artifact, `qemu-kernel-<version>-<hash of the script and fragments>`, which a
later run (another pull request, whose cache can't see this one's) downloads instead of building.

The same workflow builds the series for arm64 (`KERNEL_ARCH=arm64`), publishes both architectures to `ghcr.io`, where
`dotnet nbpf` fetches them (`eng/publish-kernels.cs`), and [runs the tool on each system](tool-on-each-system.md).

To run the suite on one of them on a Linux, macOS or Windows machine with QEMU, build the test project and give the
tool its DLL (the tool fetches the published kernel of this checkout's sources):

```bash
dotnet build tests/Nbpf.Core.Tests -c Release
dotnet run --project src/Nbpf.Tool -- test tests/Nbpf.Core.Tests/bin/Release/net10.0/Nbpf.Core.Tests.dll \
  --kernels 7.3 --include tests --include src --include eng --include nBPF.sln
```

`--kernel-dir artifacts/kernel` boots a kernel `eng/build-kernel.sh` built instead.

Lessons of booting them: `dotnet test` needs loopback up, and results must not go only through the slow serial console,
where what is still buffered at power-off is lost.

## Options of the container script

`TEST_PROJECT=<path>` makes `eng/test-linux.sh` run another test project (the compiler's kernel tests,
`tests/Nbpf.Compiler.Tests`) instead of `tests/Nbpf.Core.Tests`.

Extra arguments are forwarded to `dotnet test`, e.g.:

```bash
eng/test-linux.sh --filter FullyQualifiedName~RingBufTests
```
