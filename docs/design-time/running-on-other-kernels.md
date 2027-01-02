# Running on other kernels, in QEMU

Loading a program needs a Linux kernel, and a developer has one at most. `dotnet nbpf test` boots the others in QEMU,
which is the one thing to install, on Linux, macOS and Windows.

## What a run does

It builds the projects, asks MSBuild which compiled programs (`NbpfGetObjects`) and which are test projects, downloads
what it has not cached, and boots each kernel once with everything in its initramfs
([the guest](guest-image.md)). In the guest the compiler's own `verify` command loads the objects (the translation of
the verifier's log is the compiler's, not a second one) and vstest runs each test project. Each kernel gets a report,
and the exit code is 1 if any failed.

## Both kinds of test project

They run as `dotnet test` runs them. A project with `Microsoft.NET.Test.Sdk` is vstest's. A Microsoft.Testing.Platform
one without it (MSTest's, xunit v3's) is an executable that need not say it is a test project, and runs itself in the
guest, with its `TestingPlatformCommandLineArguments`: the tool asks it for a TRX report where it has that extension,
and reads the summary it prints where it does not. The tool builds with `UseMicrosoftTestingPlatformRunner`, without
which an xunit v3 executable takes xunit's own command line. `examples/TestingPlatform` has one of each.

## Which kernels

`all` (the default of `test`): every series of [`eng/supported-kernels.tsv`](../../eng/supported-kernels.tsv) that is
supported for what is run, from 5.4 for the loader and from 5.15 for programs compiled from C#, and not older than the
project's `NbpfTargetKernel`. `target` (the default of `verify`): the oldest of those, the target's series. Or series
and releases by name.

On a kernel older than a project's target, none of that project runs, named or not: the report says `not run`, and a run
in which no kernel ran anything fails. A built test assembly given in place of a project has no target, so it runs on any
kernel named.

That file is the one list of supported series: the tool carries it, and `tests/Nbpf.Tool.Tests` fails when
[KERNELS.md](../../KERNELS.md)'s table or the **Live kernels** matrix says something else.

## Acceleration

It is found by trying it: KVM on Linux, HVF on macOS, WHPX on Windows, each by starting a machine that runs nothing.
Where it fails, or the kernel is of another architecture than the host, QEMU emulates (TCG): the tool says so and why,
and allows 45 minutes a kernel instead of 10.

One accelerator works and is still not chosen: HVF on an Intel Mac that is itself a virtual machine
(`kern.hv_vmm_present`). Guests boot there, and after a couple of dozen, each gone before the next starts, the machine
that holds them stops answering altogether. It does so whatever the kernel and however many processors the guest has,
and emulation costs about the same there. `--accel hvf` uses it anyway.

An x86_64 guest under WHPX boots with `noxsave`. On some hosts WHPX describes the processor's extended state to the guest
with sizes that contradict each other (seen on an Intel host that shows AMX), and kernels from 6.18 on crash while turning
XSAVE off on finding that out. The guest's userland has no AVX there.

## Where the kernels come from

Kernels are published as OCI artifacts on ghcr.io, which anyone can download without an account: a package the workflow
of a public repository creates is public from its first publish. The name is
`ghcr.io/aarani/nbpf-kernels:<release>-<arch>-<recipe>`, where the recipe is a hash of `eng/build-kernel.sh`, the config
fragments and the pinned releases. The tool is built with a copy of those, so it asks for exactly the kernels of its own
sources, and a published tag is never written again. The tool checks the sha256 digest of what it downloads and caches
it for the user.

The guest's image comes from `ghcr.io/aarani/nbpf-guest` ([the guest](guest-image.md#where-it-is-published)). Apart from
the registry, a run downloads only the test runner, from nuget.org.

Beside them are the kernels' sources (`source-<release>`), kernel.org's tarballs unchanged, which the GPL asks to be
offered where the binaries are.

**Live kernels** publishes from `main` and release tags; the repository's own pull requests publish to
`nbpf-kernels-ci`, so that the download is tested before a merge; forks publish nothing. Not GitHub releases, which are
the changelog.
