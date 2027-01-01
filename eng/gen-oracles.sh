#!/usr/bin/env bash
# Builds the clang oracles for the C# to BPF compiler (docs/testing/compiler-tests.md): the C twin of
# each fixture in tests/Nbpf.Compiler.Fixtures. clang appears nowhere else in that track.
#
#   eng/gen-oracles.sh           rewrites the checked-in Oracles/*.bpf.o
#   eng/gen-oracles.sh <dir>     writes them to <dir> instead, leaving the checkout alone
#
# CI runs the first form before the tests, so they see the oracles fresh from CI's clang.
# Oracles are built for ISA v3 (-mcpu=v3), the compiler's default, which the 5.15 floor
# supports; the older loader fixtures use v2 because they must load on 5.4.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
src="$root/tests/Nbpf.Compiler.Fixtures/Oracles"
out="${1:-$src}"

clang="${CLANG:-clang}"

command -v "$clang" >/dev/null || {
    echo "error: $clang not found (set CLANG to override)" >&2
    exit 1
}

"$clang" --print-targets | grep -q '^ *bpf ' || {
    echo "error: $clang has no BPF target" >&2
    exit 1
}

mkdir -p "$out"

shopt -s nullglob
sources=("$src"/*.bpf.c)
[[ ${#sources[@]} -gt 0 ]] || { echo "error: no oracles in $src" >&2; exit 1; }

for c in "${sources[@]}"; do
    o="$out/$(basename "${c%.c}").o"
    # -g is mandatory: no debug info means no BTF section at all.
    # An oracle that includes a kernel header needs the machine's asm/, which -target bpf does not search; after all else, so no other include changes.
    "$clang" -target bpf -O2 -g -mcpu=v3 -idirafter "/usr/include/$(uname -m)-linux-gnu" -c "$c" -o "$o"
    echo "wrote ${o#"$root/"} ($(wc -c < "$o" | tr -d ' ') bytes)"
done
