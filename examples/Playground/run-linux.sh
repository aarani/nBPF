#!/usr/bin/env bash
# Builds and runs the example in a privileged Linux container, for a Mac (Apple's `container`) or any machine with docker.
# Arguments go to the program: examples/Playground/run-linux.sh --watch 10
#
# CONTAINER_KERNEL=<vmlinux> boots a kernel with tracing in it; Apple's default kernel has none, so the tracepoint half is skipped there
# (see eng/container-runtime.sh and eng/build-kernel.sh in the repository root).
set -euo pipefail
cd "$(dirname "$0")"
source ../../eng/container-runtime.sh

if [ "$CONTAINER_RUNTIME" = container ]; then
    container volume inspect nbpf-nuget >/dev/null 2>&1 || container volume create nbpf-nuget >/dev/null
fi

# Builds the Host project (which builds Kernel first), inside the container, into its own folder, so the Linux build does not overwrite the host's bin/ and obj/.
exec "$CONTAINER_RUNTIME" run --rm "${BPF_PRIVILEGE[@]}" \
  -v "$PWD/..":/examples -w /examples/Playground/Host \
  -v nbpf-nuget:/root/.nuget/packages \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  sh -c 'mount -t tracefs nodev /sys/kernel/tracing 2>/dev/null || true
         dotnet build -c Release -o /tmp/playground -v:q && cd /tmp/playground && exec dotnet Playground.dll "$@"' sh "$@"
