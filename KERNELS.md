# Supported kernels

Supported means tested: the kernel series the **Live kernels** workflow
([.github/workflows/live-kernels.yml](.github/workflows/live-kernels.yml)) boots in QEMU on every pull request, on x86_64.

| Series | The loader | Programs compiled from C# |
|---|---|---|
| 5.4, 5.10 | supported | not supported (the compiler's floor is 5.15) |
| 5.15, 6.1, 6.6, 6.12, 6.18, 7.3, 7.4 | supported | supported |

- On 5.4 and 5.10, CI runs two classes of compiled programs besides the loader and hosting package suites: the checksum rewrites
  (`KernelChecksumTests`), whose outcome is the kernel's doing, and the tunnel keys (`KernelTunnelKeyTests`), since
  `struct bpf_tunnel_key` grew after those kernels. It does not make compiled programs supported there.
- Any other kernel from 5.4 on (a series in between, a newer one, a distribution's patched kernel) and any other
  architecture is best effort: expected to work, and not tested by CI.
- 7.4 is not a longterm series: it is the newest stable release, booted so that what only it has is tested.
- 7.0 is no longer supported: it was dropped when 7.3 and 7.4 were added, being no longterm series and no longer
  listed by kernel.org. It is best effort, like any other kernel. CI still runs some jobs on a 7.0 kernel, that of
  GitHub's `ubuntu-latest` runner, and the pinned BTF is Ubuntu's 7.0: neither makes it a supported series.
- A longterm series stays supported after kernel.org ends it, as it has 5.4, 5.10 and 5.15, for as long as CI can
  still build and boot it: distributions go on shipping these kernels.
- Dropping a series or raising a floor is a decision, and the release notes of the release before say so.
- A series is added when CI boots it.
- The CO-RE relocations of the test programs are also resolved, without loading, against the BTF of distribution kernels
  ([eng/btf-matrix.tsv](eng/btf-matrix.tsv)); it has a kernel of every series above, and a test fails if it does not.
