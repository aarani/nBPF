#!/usr/bin/env bash
# Interop, one direction: libbpf and bpftool load every object nBPF's compiler writes.
#
#   eng/interop-bpftool.sh        (Linux, root or sudo, bpftool, the solution built in Release)
#
# The compiler's `obj` command compiles every [BpfObject] of the test fixtures to a .bpf.o file. For each, `bpftool btf dump file` has libbpf parse its BTF and
# `bpftool prog loadall` has libbpf read the ELF, create the maps, apply the relocations (maps, global data, CO-RE against this kernel's BTF) and load every program, which is
# the kernel's verifier too. An object the kernel refuses on purpose is listed in eng/interop-expected-failures.txt; any other failure fails this script, with libbpf's message.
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
[ -f "$compiler" ] && [ -f "$fixtures" ] || { echo "error: build the solution in Release first" >&2; exit 2; }

mountpoint -q /sys/fs/bpf || $sudo mount -t bpf bpf /sys/fs/bpf
refs=(--ref src/Nbpf.Kernel/bin/Release/net10.0 --ref src/Nbpf.Kernel.Types/bin/Release/net10.0 --ref artifacts/kernel-types)
dotnet "$compiler" obj "$fixtures" --out "$out" "${refs[@]}" > "$out/compile.log" 2>&1 || { cat "$out/compile.log"; echo "error: the compiler failed" >&2; exit 2; }

failed=0
unexpected=0
checked=0
for object in "$out"/*.bpf.o; do
    name="$(basename "$object" .bpf.o)"
    checked=$((checked + 1))
    $sudo rm -rf "$pins"
    $sudo mkdir -p "$pins"   # bpftool pins into $pins/<name> and wants the parent to be there
    if bpftool btf dump file "$object" > /dev/null 2> "$out/$name.btf.err" \
        && $sudo bpftool prog loadall "$object" "$pins/$name" 2> "$out/$name.load.err"; then
        echo "ok       $name"
    else
        failed=$((failed + 1))
        if grep -q "^$name\b" eng/interop-expected-failures.txt; then
            echo "refused  $name (expected: $(grep "^$name\b" eng/interop-expected-failures.txt | cut -d' ' -f2-))"
        else
            unexpected=$((unexpected + 1))
            echo "FAILED   $name"
            sed 's/^/           /' "$out/$name.btf.err" "$out/$name.load.err" | head -20
        fi
    fi
done
$sudo rm -rf "$pins"

echo "$checked objects, $((checked - failed)) loaded by libbpf, $((failed - unexpected)) refused as expected, $unexpected unexpected"
[ "$unexpected" = 0 ]
