# Testing strategy

## Unit tests via `BPF_PROG_TEST_RUN`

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

## The libbpf differential oracle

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
BTF of each kernel of the matrix below too, which is where the answers differ and some relocations have none.

What cannot be the same is compared by what it stands for: a map's descriptor by the map's name, and the invalid call
left where an instruction cannot be relocated without its number. A difference either fails the job, with a diff of the
program, or is listed with its issue in `eng/oracle-expected-differences.txt`.

The same goes for what programs **do**: each of the compiler's clang oracles and its C# twin
return the same, and leave the same in their maps, for the same `BPF_PROG_TEST_RUN` input, on
every kernel CI boots.

## CO-RE portability matrix in CI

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

The `interop` job runs it again with the programs of `tests/Interop`, and the oracle above has libbpf answer for the
same kernels. One thing that run shows: the BTF of 5.4 kernels has no `struct xdp_md`, so an XDP program built with
`vmlinux.h`, whose context accesses are CO-RE relocations, is poisoned there, under libbpf as under nBPF.

Two smaller fixtures remain for the tests that need exact values without a download:
Ubuntu 5.4.0-26's and 6.8.0-31's BTF, cut down with `bpftool gen min_core_btf`
(`eng/gen-kernel-btf.sh`) to what `core-kernels.bpf.c` touches. On 5.4.0-26 that surfaced two
identical `task_struct` definitions (a pahole dedup leftover) that make `TYPE_ID_TARGET` on
`task_struct` genuinely ambiguous, for libbpf as for nBPF.

## Live kernels

The attach paths `PROG_TEST_RUN` cannot cover (tc and clsact, cgroup, XDP) are tested on booted kernels, in two VM
routes: [containers and QEMU](test-kernels.md). XDP on a physical NIC is not tested.

The compiler's tests run there on 5.15 and every newer kernel of the matrix. Compiled programs require 5.15, so the 5.4
and 5.10 jobs run the loader suite and, of the compiled-program tests, only the checksum rewrites
(`KernelChecksumTests`), whose outcome is the kernel's doing, and the tunnel keys (`KernelTunnelKeyTests`): `struct
bpf_tunnel_key` grew after those kernels, and they show that what the helpers are given fits.

## Interop with libbpf

Both directions run in CI's `interop` job, on the runner's kernel only.

- **libbpf loads and links what the compiler writes.** `eng/interop-bpftool.sh` compiles every fixture to an object and
  has bpftool, which is libbpf, parse its BTF and `loadall` it: libbpf reads the ELF, creates the maps and applies the
  relocations (CO-RE against the runner's BTF included), and the verifier loads each program.

  It then links each with libbpf's [static linker](../compiler/backend-and-object-writer.md#static-linking), on its own
  and with a clang-built object (`tests/Interop/link/partner.bpf.c`), links two pairs of the compiler's own, and loads
  what came out. `StaticLinkerTests` checks on any machine what the linker asks of symbols.

  `eng/interop-expected-failures.txt` lists the objects that are meant to be refused (one for its map flags, and one per
  architecture that names the other architecture's system call).
- **nBPF loads what libbpf's headers build.** `eng/interop-libbpf-objects.sh` builds `tests/Interop/*.bpf.c`, programs
  written with libbpf's headers and a `vmlinux.h` made from the running kernel's BTF (a firewall with `.rodata`, `.bss`, a
  per-CPU array and a ring buffer; a tracepoint and a `BPF_KPROBE` with a `BPF_CORE_READ`; five map types), and
  `InteropTests` has nBPF's loader load, attach and run them and check the values. A test that finds no objects fails in
  the script's run.

What neither covers is in the [compiler's open items](../compiler/open-items.md).
