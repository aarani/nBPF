# Testing strategy

## 8.1 Unit tests via `BPF_PROG_TEST_RUN`

Makes XDP, TC, and socket programs testable with synthetic packets, and works for
fentry/raw_tp on recent kernels. `Nbpf.Testing` builds the packets, has a typed run for every
program type the kernel can test-run, and reads what comes out:

```csharp
[BpfFact]   // the test's own attribute: its Skip comes from Requirements
public void DropsTheBlockedPort()
{
    using var firewall = FirewallSkeleton.Load(new() { BlockedPort = 9999 });
    var frame = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(40000, 9999).Build();
    var run = firewall.Filter.Run(frame);
    Assert.Equal(XdpAction.Drop, run.Action);
}
```

## 8.2 The libbpf differential oracle

For every test program, relocate with **both** the managed engine and libbpf, against
the same BTF, and assert **identical instruction streams**. This is the primary defense
against the CO-RE risk in [Risks](../risks.md) — "mostly working" CO-RE is
indistinguishable from "silently corrupting field reads on some kernels."

**Built** (`eng/interop-libbpf-oracle.sh`, in CI's `interop` job). The objects are every clang-built one of the tests:
the loader's C fixtures, `tests/Interop` and the compiler's oracles. Those on the tests' module (`eng/kernel/testmod`)
are left out: the runner has no such module, so neither side can resolve their kfuncs or structures.

`tests/Interop/libbpf-relocate.c` relocates them with libbpf (a release pinned by commit and built by the script)
through `bpf_object__prepare`, which applies every relocation and makes the maps but loads no program, so an object is
compared even where the verifier of the kernel at hand would refuse it.

`LibbpfOracleTests` takes the loader's own steps up to the linking, with made-up descriptors for the maps, and compares.
CO-RE's target is the BTF pinned in `eng/vmlinux`, and every object that has CO-RE relocations is relocated against the
BTF of each kernel of the matrix of above too, which is where the answers differ and some relocations have none.

What cannot be the same is compared by what it stands for: a map's descriptor by the map's name, and the invalid call
left where an instruction cannot be relocated without its number. A difference either fails the job, with a diff of the
program, or is listed with its issue in `eng/oracle-expected-differences.txt`.

The same goes for what programs **do**: each of the compiler's clang oracles and its C# twin
return the same, and leave the same in their maps, for the same `BPF_PROG_TEST_RUN` input, on
every kernel CI boots.

## 8.3 CO-RE portability matrix in CI

Take the BTF of many distribution kernels and, for each, resolve all relocations **without
loading**. You catch "this breaks on RHEL 9" at build time, on a GitHub runner, without booting
a single VM. Nothing else in the ecosystem makes this as easy as it could be here — lean on it
hard.

**Built.** `eng/btf-matrix.tsv` lists two dozen x86_64 kernels, from 5.4 to 7.4, of Ubuntu, Debian, CentOS, Oracle,
Rocky, Fedora, openSUSE and Azure Linux, at least one of every series [KERNELS.md](../../KERNELS.md) supports.

Kernels that shipped without BTF come from [BTFHub's archive](https://github.com/aquasecurity/btfhub-archive), which
stops at 5.11; a newer distribution kernel carries its own, cut out of the distribution's kernel package. Each download
is pinned by URL and sha256, fetched and cached by `eng/fetch-btf-matrix.sh` and never checked in.

`CoreReloMatrixTests` (in `Nbpf.Btf.Tests`, so in the `build` job) resolves every relocation of every fixture and
patches it as the loader does. One a kernel cannot satisfy — its instruction poisoned, or a type's value 0 — is listed
with its reason in `eng/btf-matrix-expected-failures.txt`, and one listed there that resolves fails too.

The `interop` job runs it again with the programs of `tests/Interop`, and the oracle of above has libbpf answer for the
same kernels. One thing that run shows: the BTF of 5.4 kernels has no `struct xdp_md`, so an XDP program built with
`vmlinux.h`, whose context accesses are CO-RE relocations, is poisoned there, under libbpf as under nBPF.

Two smaller fixtures remain for the tests that need exact values without a download:
Ubuntu 5.4.0-26's and 6.8.0-31's BTF, cut down with `bpftool gen min_core_btf`
(`eng/gen-kernel-btf.sh`) to what `core-kernels.bpf.c` touches. On 5.4.0-26 that surfaced two
identical `task_struct` definitions (a pahole dedup leftover) that make `TYPE_ID_TARGET` on
`task_struct` genuinely ambiguous, for libbpf as for nBPF.

## 8.4 Live-kernel integration tests

A matrix of VMs (5.4, 5.10, 5.15, 6.1, 6.8) for the attach paths that
`PROG_TEST_RUN` cannot cover — XDP on a real NIC, tc/clsact, cgroup.
Slower and separate from the main CI loop.

**Built so far:** two VM routes, one local and one in CI.

*Local (Apple `container`).* `eng/build-kernel.sh` builds an arm64 kernel that Apple's `container` boots per container
(`container run -k`, wired through `CONTAINER_KERNEL` in `eng/container-runtime.sh`): Apple's default kernel config plus
a checked-in BPF/tracing fragment, from a pinned kernel.org tarball, built by the *Container kernel* workflow on a
native arm64 runner and uploaded as a workflow artifact.

It is keyed by kernel version: a pinned sha256, a base config, and extra fragments per version. 6.18.64 is the everyday
kernel. 6.8.12, the live 6.8 half of phase 2's exit criterion, reuses the 6.18 base config plus `nbpf-pre-6.10.config`,
which enables module support because `BPF_JIT` and `KPROBES` depend on it before 6.10. The whole suite passes on it.

Prebuilt distro kernels are not an option here: they build vsock, virtiofs and overlayfs as modules, and `container`
boots without an initramfs. The route ends below 5.6: a 5.4 kernel builds and boots, but Apple's in-VM agent can't start
a process on it (`ENOSYS`, most likely `openat2`).

*CI (QEMU).* The *Live kernels* workflow runs the suite on such kernels in QEMU/KVM on a GitHub runner, with plain QEMU
and no VM tooling. `build-kernel.sh`'s `qemu` flavor builds an x86_64 bzImage from the kernel's own defconfig and KVM
guest config plus the same BPF fragments. Old kernels get an old builder image: 5.4.302 builds in Debian bullseye (gcc
10, pahole 1.20), from `archive.debian.org`.

`eng/qemu-test.sh` boots it on the runner's own root filesystem (read-only 9p) with the checkout writable, and
`eng/qemu-init.sh` runs the prebuilt tests as the guest's init. The tests are built once for the whole matrix, by a job
the kernel jobs depend on, and reach them as an artifact of the run: their `bin/` alone, since running a built test DLL
evaluates no project.

From 6.1 the kernel build makes a module too (`eng/kernel/testmod`), as the kernel's selftests have `bpf_testmod`, which
the guest loads: distribution kernels ship no module that defines a struct_ops, and QEMU's kernels have conntrack built
in. Bring-up lessons, each now a comment in the scripts:
- The guest's mounts over 9p directories vanish unless the root share uses the
  default cache mode and `multidevs=remap`.
- `dotnet test` needs loopback up.
- Output must go to a file, not only the slow serial console.

On the first 5.4.302 run: 75 passed, and 8 skipped because there's no ring buffer. The
matrix has since grown past the five kernels above to nine (5.4.302, 5.10.276, 5.15.227,
6.1.196, 6.6.166, 6.12.123, 6.18.64, 7.3.11 and 7.4), and carries the attach-path tests phase 3 built.

The compiler track ([Roadmap and phases](../roadmap-and-phases.md#the-parallel-track-compiling-c-to-bpf)) runs its
compiled-program tests here on 5.15 and every newer kernel of the matrix. Compiled programs require
5.15, so the 5.4 and 5.10 jobs run the loader suite and, of the compiled-program tests, only two classes: the checksum rewrites
(`KernelChecksumTests`), whose outcome is the kernel's doing, and the tunnel key ones (`KernelTunnelKeyTests`): `struct
bpf_tunnel_key` grew after those kernels, and they show that what the helpers are given fits.
