# `dotnet nbpf` on each system: what CI boots and what it costs

**Live kernels** runs the tool on Linux, macOS and Windows on every pull request (`eng/tool-demo.sh`), each runner with
kernels of its own architecture, on every supported series. Emulation is slow, not too slow. The accelerators, events
and QEMU builds that have never run, with what stands in the way of each, are in
[#277](https://github.com/aarani/nBPF/issues/277).

## The hosts

| Runner | What runs the guest | One kernel takes |
|---|---|---|
| `ubuntu-24.04` (x86_64) | KVM | 3 to 5 s |
| `ubuntu-24.04-arm` (arm64) | TCG: there is no `/dev/kvm` | 36 to 55 s |
| `macos-15` (Apple silicon) | TCG: HVF answers `HV_UNSUPPORTED`, with no nested virtualisation | 25 to 55 s |
| `macos-15-intel` (x86_64) | TCG: the runner is a virtual machine itself; one boot asks for HVF | 55 to 120 s |
| `windows-2025` (x86_64) | WHPX | 9 to 15 s (54 to 60 s emulated) |
| `windows-11-arm` (arm64) | TCG: WHPX finds no hypervisor | 43 to 60 s |
| Rocky Linux 9 and 10 containers with `/dev/kvm` | RHEL's `qemu-kvm`, which is KVM only | 3 to 5 s |

A time is from boot to report, with the tutorial's eight objects and three tests.

What the hosts taught:

- Some `windows-2025` runners show a guest under WHPX an XSAVE layout that contradicts itself, and 6.18 and newer panic
  in `fpu__init_system_xstate`; which runner a job lands on is chance. The tool boots x86 guests under WHPX with `noxsave`.
- HVF in the Intel Mac runner takes the whole runner down after some seventeen to thirty-five VMs, which leaves no log.
  Thirty emulated boots in a row run there, no slower than nested HVF, so the tool emulates on such a machine.
- QEMU for Intel Macs is MacPorts': Homebrew builds no bottles for them any more, and `brew install qemu` compiles for
  longer than a job should take.
- Without `no_timer_check` on the kernel's command line, some x86_64 kernels under HVF panic at boot counting timer
  interrupts.
- QEMU for Windows does not read its monitor from a pipe, so the probe stops it at the monitor's greeting.
- Chocolatey's QEMU is an x86_64 build, which cannot use WHPX on arm64; that runner takes QEMU's own arm64 build.

On Windows the tutorial's code is built from the checkout's packages, not the published ones, whose compiler targets
cannot compile there (a trailing backslash in a quoted directory,
[#163](https://github.com/aarani/nBPF/issues/163)); the next release makes `examples/Tutorial` itself run on Windows.

## Another architecture

| Kernel, host | Time under TCG |
|---|---|
| x86_64 on x86_64 | 33 to 120 s |
| arm64 on arm64 | 31 to 60 s |
| arm64 on x86_64 | 27 to 31 s |
| x86_64 on arm64 | 63 to 70 s |

So a kernel of another architecture costs what losing the accelerator costs, about seven times for arm64 on an x86_64
host, and an x86_64 kernel on an arm64 host is the worst case: QEMU translates its stronger memory model on one thread.
No runner has hardware acceleration for arm64.

## Sizes

A kernel, compressed, is 11.9 to 19.6 MB for x86_64 and 8.0 to 11.5 MB for arm64. The guest's image (about 110 MB) and the test
runner (10 MB) are fetched once.

## arm64

The same series are built for arm64 (`KERNEL_ARCH=arm64`, from the Kata config plus `qemu-arm64.config`), on an arm64
runner, so that an arm64 host boots its own architecture. The repository's test suite does not run on them, so arm64
stays best effort ([KERNELS.md](../../KERNELS.md)).
