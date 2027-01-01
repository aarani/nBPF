#!/usr/bin/env bash
# Records which BPF helpers each program type may call on the kernel the Linux container runs, into
# eng/helper-probes/<kernel release>.txt (docs/compiler/helpers.md). The kernel headers say when a helper
# appeared but not which program types may call it, so each is measured by loading a program that
# calls it. Rerun eng/gen-helpers.cs afterwards to fold the files into the compiler's table.
#
#   CONTAINER_KERNEL=artifacts/kernel-6.8.12/vmlinux-6.8.12-nbpf eng/gen-helper-probes.sh
#
# The result depends on the privileges of the process (an unprivileged one is refused more), and the
# container runs it with every capability, which is what a program is loaded with in practice.
#
# For the kernels booted in QEMU, the Live kernels workflow writes the same files with `dotnet nbpf`
# (src/Nbpf.Tool, its "Record helper probes" step) and uploads them as helper-probes-<release>.
set -euo pipefail
cd "$(dirname "$0")/.."

NBPF_DUMP_HELPER_PROBES=/src/eng/helper-probes TEST_PROJECT=tests/Nbpf.Compiler.Tests \
    exec eng/test-linux.sh --filter "FullyQualifiedName~HelperProbeTests.Dump"
