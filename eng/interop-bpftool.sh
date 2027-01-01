#!/usr/bin/env bash
# Interop, one direction: libbpf and bpftool load every object nBPF's compiler writes, and libbpf's static linker links every one.
#
#   eng/interop-bpftool.sh        (Linux, root or sudo, clang, libbpf's headers, bpftool, the solution built in Release)
#
# The compiler's `obj` command compiles every [BpfObject] of the test fixtures to a .bpf.o file. For each, `bpftool btf dump file` has libbpf parse its BTF and
# `bpftool prog loadall` has libbpf read the ELF, create the maps, apply the relocations (maps, global data, CO-RE against this kernel's BTF) and load every program, which is
# the kernel's verifier too. Then `bpftool gen object`, libbpf's static linker, links each one on its own and with a clang-built object (tests/Interop/link/partner.bpf.c),
# and two pairs of the compiler's own objects, and what it links is loaded in the same way. An object the kernel refuses on purpose is listed in
# eng/interop-expected-failures.txt, which covers what is linked from it; any other failure, and any failure to link, fails this script, with libbpf's message.
set -uo pipefail
cd "$(dirname "$0")/.."

out=artifacts/interop/ours
pins=/sys/fs/bpf/nbpf-interop
rm -rf "$out"
mkdir -p "$out"
sudo=""
[ "$(id -u)" = 0 ] || sudo="sudo"

compiler=src/Nbpf.Compiler/bin/Release/net10.0/Nbpf.Compiler.dll
fixtures=tests/Nbpf.Compiler.Fixtures/bin/Release/net10.0/Nbpf.Compiler.Fixtures.dll
negative=tests/Nbpf.Compiler.NegativeFixtures/bin/Release/net10.0/Nbpf.Compiler.NegativeFixtures.dll
[ -f "$compiler" ] && [ -f "$fixtures" ] && [ -f "$negative" ] || { echo "error: build the solution in Release first" >&2; exit 2; }

mountpoint -q /sys/fs/bpf || $sudo mount -t bpf bpf /sys/fs/bpf
refs=(--ref src/Nbpf.Kernel/bin/Release/net10.0 --ref src/Nbpf.Kernel.Types/bin/Release/net10.0 --ref artifacts/kernel-types)
dotnet "$compiler" obj "$fixtures" --out "$out" "${refs[@]}" > "$out/compile.log" 2>&1 || { cat "$out/compile.log"; echo "error: the compiler failed" >&2; exit 2; }

# The clang-built object the linker merges with each of the compiler's.
partner="$out/partner"
mkdir -p "$partner" "$out/linked"
arch="$(uname -m | sed -e 's/x86_64/x86/' -e 's/aarch64/arm64/')"
gzip -dc eng/vmlinux/vmlinux-*.btf.gz > "$partner/vmlinux.btf"
bpftool btf dump file "$partner/vmlinux.btf" format c > "$partner/vmlinux.h" || exit 2
clang -g -O2 -target bpf -D__TARGET_ARCH_"$arch" -Wno-missing-declarations -I"$partner" -c tests/Interop/link/partner.bpf.c -o "$partner/partner.bpf.o" || exit 2

failed=0
unexpected=0
checked=0
unlinked=0

# load <what it is called> <object> <the fixture or fixtures it is from>
load() {
    local name=$1 object=$2 from
    local pin="$pins/${1//./_}"   # bpffs takes no name with a dot
    checked=$((checked + 1))
    $sudo rm -rf "$pins"
    $sudo mkdir -p "$pins"   # bpftool pins into a directory of it and wants the parent to be there
    if bpftool btf dump file "$object" > /dev/null 2> "$out/$name.btf.err" \
        && $sudo bpftool prog loadall "$object" "$pin" 2> "$out/$name.load.err"; then
        echo "ok       $name"
        return
    fi
    failed=$((failed + 1))
    for from in "${@:3}"; do
        if grep -q "^$from\b" eng/interop-expected-failures.txt; then
            echo "refused  $name (expected: $(grep "^$from\b" eng/interop-expected-failures.txt | cut -d' ' -f2-))"
            return
        fi
    done
    unexpected=$((unexpected + 1))
    echo "FAILED   $name"
    sed 's/^/           /' "$out/$name.btf.err" "$out/$name.load.err" | head -20
}

# link <what it is called> <objects>: one object of them, at $out/linked/<name>.o (not *.bpf.o, which is what is taken for a fixture's)
link() {
    local name=$1
    shift
    if ! bpftool gen object "$out/linked/$name.o" "$@" 2> "$out/$name.link.err"; then
        unlinked=$((unlinked + 1))
        echo "UNLINKED $name"
        sed 's/^/           /' "$out/$name.link.err" | head -20
        return 1
    fi
    # The linker leaves out the section by which the loader knows the compiler's objects: what it links is not taken for one (docs/compiler/verifier-messages.md).
    if readelf -S "$out/linked/$name.o" 2> /dev/null | grep -q '\.nbpf\.ident'; then
        unlinked=$((unlinked + 1))
        echo "UNLINKED $name: the linked object keeps .nbpf.ident"
        return 1
    fi
}

for object in "$out"/*.bpf.o; do
    name="$(basename "$object" .bpf.o)"
    load "$name" "$object" "$name"
    link "$name.alone" "$object" && load "$name.alone" "$out/linked/$name.alone.o" "$name"
    link "$name.partner" "$object" "$partner/partner.bpf.o" && load "$name.partner" "$out/linked/$name.partner.o" "$name"
done

# Two of the compiler's objects in one: each of the first pair has string literals, which are each object's own, and each of the second the USDT spec map, which is
# weak, so that neither pair has one name twice.
for pair in "MapIterators TaskIterator" "NamedProbes UsdtProbes"; do
    read -r first second <<< "$pair"
    link "$first+$second" "$out/$first.bpf.o" "$out/$second.bpf.o" && load "$first+$second" "$out/linked/$first+$second.o" "$first" "$second"
done

# A kernel variable of a structure's type, which the linker compares member by member with the partner's. No fixture has one: NewerKsyms needs Linux 6.8, and is among
# the negative fixtures, which are mostly wrong on purpose.
dotnet "$compiler" obj "$negative" --type NewerKsyms --target-kernel 6.8 --out "$out/ksym" "${refs[@]}" > "$out/compile-ksym.log" 2>&1 \
    || { cat "$out/compile-ksym.log"; echo "error: the compiler failed" >&2; exit 2; }
load NewerKsyms "$out/ksym/NewerKsyms.bpf.o" NewerKsyms
link NewerKsyms.partner "$out/ksym/NewerKsyms.bpf.o" "$partner/partner.bpf.o" && load NewerKsyms.partner "$out/linked/NewerKsyms.partner.o" NewerKsyms
$sudo rm -rf "$pins"

echo "$checked objects, $((checked - failed)) loaded by libbpf, $((failed - unexpected)) refused as expected, $unexpected unexpected, $unlinked not linked"
[ "$unexpected" = 0 ] && [ "$unlinked" = 0 ]
