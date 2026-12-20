#!/usr/bin/env bash
# Makes every NuGet package into artifacts/packages/ (a local feed): nothing is published.
#
#   eng/pack.sh [Debug|Release]
#
# The libraries (Nbpf.Btf, .Elf, .Core, .Kernel, .Kernel.Types), the compiler (Nbpf.Compiler: the tool and its MSBuild targets), one package for each group of
# generated kernel types (Nbpf.Kernel.Types.Net, ... : their source is generated here from the pinned BTF), and the two meta packages, which only depend on others:
#
#   Nbpf.Kernel.All      the kernel side, code that runs in the kernel: Nbpf.Kernel, Nbpf.Compiler and every kernel types package
#   Nbpf.Userspace.All   the userspace side, code that runs in your program: Nbpf.Core and the parsers it uses
#
# eng/pack-smoke.sh then builds a program from them. NBPF_VERSION overrides the version in Directory.Build.props (the release workflow sets it from the tag).
set -euo pipefail
cd "$(dirname "$0")/.."

configuration="${1:-Release}"
out=artifacts/packages
version=()
if [ -n "${NBPF_VERSION:-}" ]; then version=("-p:Version=$NBPF_VERSION"); fi
rm -rf "$out"
mkdir -p "$out"

for project in Nbpf.Btf Nbpf.Elf Nbpf.Core Nbpf.Kernel Nbpf.Kernel.Types Nbpf.Compiler Nbpf.Compiler.Tool; do
    dotnet pack "src/$project" -c "$configuration" -o "$out" -nologo -v:q ${version[@]+"${version[@]}"}
done

groups="$(dotnet run eng/gen-vmlinux.cs -- --groups)"
for group in $groups; do
    dotnet pack src/Nbpf.Kernel.Types.Groups/Group.csproj -c "$configuration" -p:Group="$group" -o "$out" -nodeReuse:false -nologo -v:q ${version[@]+"${version[@]}"}
done

# The meta package's dependencies on them, as a file it imports: the type packages are not projects, and an item list made from a property does not split.
{
    echo '<Project><ItemGroup>'
    for group in $groups; do echo "  <PackageReference Include=\"Nbpf.Kernel.Types.$group\" Version=\"\$(Version)\" />"; done
    echo '</ItemGroup></Project>'
} > artifacts/groups.props
dotnet pack src/Nbpf.Kernel.All -c "$configuration" -o "$out" -nologo -v:q ${version[@]+"${version[@]}"}
dotnet pack src/Nbpf.Userspace.All -c "$configuration" -o "$out" -nologo -v:q ${version[@]+"${version[@]}"}

ls -l "$out" | awk 'NR > 1 {printf "%8.1f KiB  %s\n", $5 / 1024, $9}'
