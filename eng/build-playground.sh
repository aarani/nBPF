#!/usr/bin/env bash
# Builds the browser playground's VS Code extension into artifacts/playground/extension: the language service as WebAssembly, the assemblies it compiles
# against, and the sample workspaces (the tutorial's chapters and examples/Mistakes, copied, so they cannot drift from what the site shows).
#
#   eng/build-playground.sh [--aot] [--skip-kernel-types]
#
# --aot needs the wasm-tools workload and about 8 GB of memory. --skip-kernel-types when eng/build-kernel-types.sh has already run.
set -euo pipefail
cd "$(dirname "$0")/.."

aot=false
types=true
for argument in "$@"; do
    case "$argument" in
        --aot) aot=true ;;
        --skip-kernel-types) types=false ;;
        *) echo "usage: $0 [--aot] [--skip-kernel-types]" >&2; exit 2 ;;
    esac
done

[ "$types" = false ] || eng/build-kernel-types.sh Release

out=artifacts/playground
rm -rf "$out"
mkdir -p "$out/extension/dotnet/refs" "$out/extension/projects"

# One core for the optimizer: with all of them it can run a 16 GB machine out of memory.
BINARYEN_CORES=1 dotnet publish playground/Wasm -c Release -o "$out/publish" -nologo -v:q \
    -p:RunAOTCompilation="$aot" -p:WasmNativeDebugSymbols=false
cp -r "$out/publish/wwwroot/_framework" "$out/extension/dotnet/"
find "$out/extension/dotnet" -name '*.br' -delete -o -name '*.gz' -delete

refs="$out/extension/dotnet/refs"
cp artifacts/kernel-types/Nbpf.Kernel.Types.*.dll artifacts/kernel-types/Nbpf.Kernel.Types.*.xml "$refs/"
for project in Nbpf.Kernel.Types Nbpf.Core; do
    dotnet build "src/$project" -c Release -nologo -v:q
done
for name in Nbpf.Kernel Nbpf.Kernel.Types; do
    cp "src/Nbpf.Kernel.Types/bin/Release/net10.0/$name.dll" "src/Nbpf.Kernel.Types/bin/Release/net10.0/$name.xml" "$refs/" 2>/dev/null \
        || cp "src/Nbpf.Kernel.Types/bin/Release/net10.0/$name.dll" "$refs/"
done
for name in Nbpf.Core Nbpf.Btf Nbpf.Elf; do
    cp "src/Nbpf.Core/bin/Release/net10.0/$name.dll" "$refs/"
done
pack="$(dotnet msbuild playground/Session -getProperty:NetCoreTargetingPackRoot -nologo)/Microsoft.NETCore.App.Ref"
pack="$(ls -d "$pack"/10.* | sort -V | tail -1)/ref/net10.0"
grep -v '^#' playground/framework-references.txt | while read -r name; do
    if [ -n "$name" ]; then cp "$pack/$name.dll" "$refs/"; fi
done
(cd "$refs" && ls | grep -v index.txt > index.txt)

cp playground/extension/{package.json,extension.js,worker.js} "$out/extension/"

projects="$out/extension/projects"
for host in examples/Tutorial/Host.*; do
    name="${host#examples/Tutorial/Host.}"
    # The chapters' applications. The one of the how-to page on running as a service references Microsoft.Extensions.*, which the browser does not have.
    if [ "$name" = Service ]; then continue; fi
    mkdir -p "$projects/$name/Kernel" "$projects/$name/Host"
    cp examples/Tutorial/Kernel/*.cs examples/Tutorial/Kernel/Kernel.csproj "$projects/$name/Kernel/"
    cp "$host"/*.cs "$host"/*.csproj "$projects/$name/Host/"
done
for mistake in examples/Mistakes/*.cs; do
    name="$(basename "$mistake" .cs)"
    mkdir -p "$projects/$name/Kernel"
    cp "$mistake" "$projects/$name/Kernel/"
done
dotnet run eng/playground-index.cs -- "$projects"
echo "extension in $out/extension"
