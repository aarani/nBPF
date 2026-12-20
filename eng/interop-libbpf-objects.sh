#!/usr/bin/env bash
# Interop, the other direction: nBPF's loader runs objects built the way libbpf programs are.
#
#   eng/interop-libbpf-objects.sh      (Linux, root or sudo, clang, libbpf's headers, bpftool, the solution built in Release)
#
# tests/Interop/*.bpf.c include libbpf's headers (<bpf/bpf_helpers.h> and the rest) and a vmlinux.h made from the running kernel's BTF, as libbpf-bootstrap does. They are built
# with clang into artifacts/interop/theirs, and Nbpf.Core.Tests' InteropTests load them with nBPF's loader, attach and run them, and check what they did.
set -euo pipefail
cd "$(dirname "$0")/.."

out=artifacts/interop/theirs
rm -rf "$out"
mkdir -p "$out"

arch="$(uname -m | sed -e 's/x86_64/x86/' -e 's/aarch64/arm64/')"
[ -r /sys/kernel/btf/vmlinux ] || { echo "error: this kernel has no BTF (/sys/kernel/btf/vmlinux), which vmlinux.h and CO-RE need" >&2; exit 2; }
bpftool btf dump file /sys/kernel/btf/vmlinux format c > "$out/vmlinux.h"

for source in tests/Interop/*.bpf.c; do
    name="$(basename "$source" .bpf.c)"
    echo "clang $name"
    clang -g -O2 -target bpf -D__TARGET_ARCH_"$arch" -I"$out" -c "$source" -o "$out/$name.bpf.o"
done

sudo=""
[ "$(id -u)" = 0 ] || sudo="sudo"
# The variables go through `env` so that sudo cannot drop them; NBPF_INTEROP_REQUIRED makes a test that finds no objects fail instead of passing without doing anything.
$sudo env "NBPF_INTEROP_DIR=$PWD/$out" "NBPF_INTEROP_REQUIRED=1" "PATH=$PATH" "DOTNET_ROOT=${DOTNET_ROOT:-}" "HOME=$HOME" \
    dotnet test tests/Nbpf.Core.Tests -c Release --no-build --filter "FullyQualifiedName~InteropTests" -l "console;verbosity=normal"
