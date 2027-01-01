#!/usr/bin/env bash
# Loads BPF object files into the Linux container's kernel, so its verifier reads them, and reports a refusal at the C#
# line (nbpf-compiler verify, docs/compiler/verifier-messages.md). This is the optional verify step of the build on a machine whose
# own kernel can't do it, a Mac: set NbpfVerify=true and NbpfVerifyCommand=<this script> in the project.
#
#   eng/verify-linux.sh a.bpf.o [b.bpf.o ...]
#
#   NBPF_COMPILER=<Nbpf.Compiler.dll>   the compiler to run (the build passes its own; default: this checkout's Release build)
#   CONTAINER_KERNEL=<vmlinux>          boot a BPF-capable kernel (see eng/container-runtime.sh), such as 5.15 or 6.8
#
# Containers share nothing but what is mounted: the compiler's directory and a copy of the objects, both read-only.
set -euo pipefail
cd "$(dirname "$0")/.."
source eng/container-runtime.sh

[ "$#" -gt 0 ] || { echo "usage: eng/verify-linux.sh <object.bpf.o>..." >&2; exit 2; }
compiler="${NBPF_COMPILER:-$PWD/src/Nbpf.Compiler/bin/Release/net10.0/Nbpf.Compiler.dll}"
[ -f "$compiler" ] || { echo "error: $compiler not found (build the compiler, or set NBPF_COMPILER)" >&2; exit 2; }

# The objects, side by side in one directory, under their own names.
objects="$(mktemp -d)"
trap 'rm -rf "$objects"' EXIT
for file in "$@"; do cp "$file" "$objects/"; done

"$CONTAINER_RUNTIME" run --rm "${BPF_PRIVILEGE[@]}" \
  -v "$(dirname "$compiler")":/nbpf:ro \
  -v "$objects":/objects:ro \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  sh -c 'exec dotnet /nbpf/Nbpf.Compiler.dll verify /objects/*.o'
