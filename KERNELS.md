# Supported kernels

Supported means tested: the kernel series in the matrix of the **Live kernels** workflow
([.github/workflows/live-kernels.yml](.github/workflows/live-kernels.yml)) boots in QEMU on every pull request, on x86_64.

| Series | The loader | Programs compiled from C# |
|---|---|---|
| 5.4, 5.10 | supported | not supported (the compiler's floor is 5.15) |
| 5.15, 6.1, 6.6, 6.12, 6.18, 7.0 | supported | supported |

- Any other kernel from 5.4 on (a series in between, a newer one, a distribution's patched kernel) and any other
  architecture is best effort: expected to work, and not tested by CI.
- A series stays supported after kernel.org ends it, as it has 5.4, 5.10 and 5.15, for as long as CI can still build
  and boot it: distributions go on shipping these kernels.
- Dropping a series or raising a floor is a decision, and the release notes of the release before say so.
- A series is added when that matrix boots it.

## Measured for information: RHEL 8

The **RHEL 8** job of the same workflow ([.github/workflows/rhel8-kernel.yml](.github/workflows/rhel8-kernel.yml)), outside
its matrix, boots the stock RHEL 8.10 kernel (4.18 with a newer BPF subsystem backported) on every pull request,
unmodified, and records what the helper probes find there and what both test suites do. Rocky Linux 8's build of the
kernel stands in for RHEL's: it is a rebuild of the same source, and its packages download with no login.

This is a measurement, **not a support claim**. RHEL 8 is not a supported kernel: the job is green when the measurement
was taken, whatever the tests said, its helper data is not part of the compiler's table, and its release number is below
both floors above. What it has found so far includes a kernel panic (a NULL dereference in `btf_obj_id`) when an fentry
or fexit program on another program's function is attached a second time. Upstream refuses that attach only from 6.8
and in the long-term releases that took the fix (5.15.148, 6.1.75, 6.6.14); earlier releases from 5.13 on have the
crash too. nBPF refuses the attach itself ([STATUS.md](STATUS.md)).
