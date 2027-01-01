#!/usr/bin/env bash
# Runs the test suite inside a Linux container with the privileges bpf(2) needs
# (CAP_BPF/CAP_SYS_ADMIN). Uses Apple's `container` on macOS when installed, docker
# otherwise — see eng/container-runtime.sh.
#
#   eng/test-linux.sh [dotnet test args...]
#
# It runs the loader's tests and then the hosting package's; TEST_PROJECT names one project to run instead.
set -euo pipefail
cd "$(dirname "$0")/.."
source eng/container-runtime.sh

# A named volume keeps the NuGet cache across runs.
if [ "$CONTAINER_RUNTIME" = container ]; then
    container volume inspect nbpf-nuget >/dev/null 2>&1 || container volume create nbpf-nuget >/dev/null
fi

# Containers start without tracefs, which the tracepoint tests read tracepoint ids
# from, and without bpffs, which the pinning tests pin to. Mount both if the kernel has
# them; if one can't be mounted, its tests skip. The same for securityfs, which the LSM
# tests ask whether the bpf LSM is active.
projects="${TEST_PROJECT:-tests/Nbpf.Core.Tests tests/Nbpf.Extensions.Hosting.Tests}"
exec "$CONTAINER_RUNTIME" run --rm "${BPF_PRIVILEGE[@]}" \
  -v "$PWD":/src -w /src \
  -v nbpf-nuget:/root/.nuget/packages \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  -e "NBPF_DUMP_HELPER_PROBES=${NBPF_DUMP_HELPER_PROBES:-}" \
  -e "NBPF_EXPECT_MODULES=${NBPF_EXPECT_MODULES:-}" \
  -e "NBPF_TEST_PROJECTS=$projects" \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  sh -c 'mount -t tracefs nodev /sys/kernel/tracing 2>/dev/null || true; mount -t bpf bpf /sys/fs/bpf 2>/dev/null || true; mount -t securityfs securityfs /sys/kernel/security 2>/dev/null || true
status=0
for project in $NBPF_TEST_PROJECTS; do dotnet test "$project" -l "console;verbosity=normal" "$@" || status=$?; done
exit $status' sh "$@"
