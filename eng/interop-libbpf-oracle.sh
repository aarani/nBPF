#!/usr/bin/env bash
# The libbpf differential oracle (docs/testing/testing-strategy.md): every clang-built object of the tests, relocated by libbpf and by nBPF against the same
# BTF, and the two compared instruction for instruction.
#
#   eng/interop-libbpf-oracle.sh   (Linux, root or sudo, clang, gcc, make, git, libelf and zlib headers, what eng/fetch-btf-matrix.sh needs,
#                                   the solution built in Release, and eng/interop-libbpf-objects.sh run before, which builds tests/Interop)
#
# The libbpf side is tests/Interop/libbpf-relocate.c, built against the libbpf release pinned below, so that the oracle does not move with
# the runner's image. It writes what it relocated to artifacts/interop/oracle, and Nbpf.Core.Tests' LibbpfOracleTests relocates the same
# objects with nBPF's loader and compares. Differences known and tracked are listed in eng/oracle-expected-differences.txt.
set -euo pipefail
cd "$(dirname "$0")/.."

libbpf_version=v1.8.0
libbpf_commit=85c0d575a447651bbeb8e2376eacd64c30dce9a6
out=artifacts/interop/oracle
theirs=artifacts/interop/theirs
build="$PWD/artifacts/libbpf-$libbpf_version"

[ -n "$(ls "$theirs"/*.bpf.o 2>/dev/null)" ] || { echo "error: no objects in $theirs: run eng/interop-libbpf-objects.sh first" >&2; exit 2; }

# libbpf, fetched by commit (which git checks) and built as a static library.
if [ ! -f "$build/root/usr/lib64/libbpf.a" ]; then
    rm -rf "$build"
    git init -q "$build/source"
    git -C "$build/source" fetch -q --depth 1 https://github.com/libbpf/libbpf "$libbpf_commit"
    git -C "$build/source" checkout -q FETCH_HEAD
    make -C "$build/source/src" -j"$(nproc)" BUILD_STATIC_ONLY=1 OBJDIR="$build/obj" DESTDIR="$build/root" LIBDIR=/usr/lib64 install > "$build/make.log" 2>&1 \
        || { cat "$build/make.log"; exit 2; }
fi

rm -rf "$out"
mkdir -p "$out"
gcc -O2 -g -Wall -Wextra -Werror -I"$build/root/usr/include" tests/Interop/libbpf-relocate.c "$build/root/usr/lib64/libbpf.a" -lelf -lz -o "$out/libbpf-relocate"

sudo=""
[ "$(id -u)" = 0 ] || sudo="sudo"

# Every clang-built object of the tests: the loader's C fixtures, tests/Interop, and the compiler's oracles. Not those on the tests' module
# (eng/kernel/testmod), which only the QEMU kernels have: neither side can resolve their kfuncs, variables or structures on this runner.
objects=()
for object in tests/Nbpf.Elf.Tests/Fixtures/*.bpf.o "$theirs"/*.bpf.o tests/Nbpf.Compiler.Fixtures/Oracles/*.bpf.o; do
    case "${object##*/}" in
        module-testmod.bpf.o | module-struct-ops.bpf.o) ;;
        *) objects+=("$object") ;;
    esac
done

# The target of CO-RE is the BTF the kernel types are generated from, the same on both sides whatever kernel this runs on.
gzip -dc eng/vmlinux/vmlinux-*.btf.gz > "$out/vmlinux-pinned.btf"
$sudo "$out/libbpf-relocate" "$out/vmlinux-pinned.btf" "${objects[@]}" > "$out/pinned.libbpf.txt" 2> "$out/pinned.libbpf.log" \
    || { cat "$out/pinned.libbpf.log"; exit 2; }
# The objects with CO-RE relocations again against every kernel of the portability matrix, where they have other answers, and some have none.
# The test fails if an object that has relocations is missing from this list.
eng/fetch-btf-matrix.sh
core=(tests/Nbpf.Elf.Tests/Fixtures/{core-sample,core-kernels,core-relos,iter-walk,module-conntrack,test-run-netfilter}.bpf.o "$theirs"/*.bpf.o)
while read -r name _ <&3; do
    [[ -z "$name" || "$name" == \#* ]] && continue
    $sudo "$out/libbpf-relocate" "artifacts/btf-matrix/$name.btf" "${core[@]}" > "$out/$name.libbpf.txt" 2> "$out/$name.libbpf.log" < /dev/null \
        || { cat "$out/$name.libbpf.log"; exit 2; }
done 3< eng/btf-matrix.tsv

# The variables go through `env` so that sudo cannot drop them; NBPF_ORACLE_REQUIRED makes a test that finds no dumps fail instead of passing without doing anything.
$sudo env "NBPF_ORACLE_DIR=$PWD/$out" "NBPF_ORACLE_ROOT=$PWD" "NBPF_ORACLE_REQUIRED=1" "PATH=$PATH" "DOTNET_ROOT=${DOTNET_ROOT:-}" "HOME=$HOME" \
    dotnet test tests/Nbpf.Core.Tests -c Release --no-build --filter "FullyQualifiedName~LibbpfOracleTests" -l "console;verbosity=normal"
