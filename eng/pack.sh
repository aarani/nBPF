#!/usr/bin/env bash
# Makes every NuGet package into artifacts/packages/ (a local feed): nothing is published.
#
#   eng/pack.sh [Debug|Release]
#
# The libraries (Nbpf.Btf, .Elf, .Core, .Kernel, .Kernel.Types), the skeleton generator (Nbpf.SourceGen: an analyzer, with the two parsers it reads objects with), the compiler (Nbpf.Compiler: the tool and its MSBuild targets), Nbpf.Testing (for a program's tests), Nbpf.Extensions.Hosting (programs as hosted services; in neither meta package, as it brings Microsoft.Extensions.*), one package for each group of
# generated kernel types (Nbpf.Kernel.Types.Net, ... : their source is generated here from the pinned BTF), and the two meta packages, which only depend on others:
#
#   Nbpf.Kernel.All      the kernel side, code that runs in the kernel: Nbpf.Kernel, Nbpf.Compiler and every kernel types package
#   Nbpf.Userspace.All   the userspace side, code that runs in your program: Nbpf.Core, the parsers it uses and the skeleton generator
#
# eng/pack-smoke.sh then builds a program from them. The version is the one eng/version.sh works out from the git tags (v0.1.0-preview.2 on a tag is 0.1.0-preview.2; NBPF_VERSION overrides it), and it is written to artifacts/version.txt.
set -euo pipefail
cd "$(dirname "$0")/.."

configuration="${1:-Release}"
out=artifacts/packages
version="${NBPF_VERSION:-$(eng/version.sh)}"
rm -rf "$out"
mkdir -p "$out" artifacts
echo "$version" > artifacts/version.txt
echo "version $version"
# Every pack gets the version, and in CI the PDBs get the repository-relative paths a published package should have (ContinuousIntegrationBuild; not for ordinary builds, whose tests read sources by the PDB's paths).
extra=("-p:Version=$version")
if [ "${GITHUB_ACTIONS:-}" = true ]; then extra+=("-p:ContinuousIntegrationBuild=true"); fi

for project in Nbpf.Btf Nbpf.Elf Nbpf.SourceGen Nbpf.Core Nbpf.Kernel Nbpf.Kernel.Types Nbpf.Testing Nbpf.Extensions.Hosting Nbpf.Compiler Nbpf.Compiler.Tool; do
    dotnet pack "src/$project" -c "$configuration" -o "$out" -nologo -v:q "${extra[@]}"
done

groups="$(dotnet run eng/gen-vmlinux.cs -- --groups)"
for group in $groups; do
    dotnet pack src/Nbpf.Kernel.Types.Groups/Group.csproj -c "$configuration" -p:Group="$group" -o "$out" -nodeReuse:false -nologo -v:q "${extra[@]}"
done

# The meta package's dependencies on them, as a file it imports: the type packages are not projects, and an item list made from a property does not split.
{
    echo '<Project><ItemGroup>'
    for group in $groups; do echo "  <PackageReference Include=\"Nbpf.Kernel.Types.$group\" Version=\"\$(Version)\" />"; done
    echo '</ItemGroup></Project>'
} > artifacts/groups.props
dotnet pack src/Nbpf.Kernel.All -c "$configuration" -o "$out" -nologo -v:q "${extra[@]}"
dotnet pack src/Nbpf.Userspace.All -c "$configuration" -o "$out" -nologo -v:q "${extra[@]}"

ls -l "$out" | awk 'NR > 1 {printf "%8.1f KiB  %s\n", $5 / 1024, $9}'
