#!/usr/bin/env bash
# Builds every package of the generated kernel types (Nbpf.Kernel.Types.Net, .Fs, .Mm, ...): the accessors of the structures that are not in the core
# assembly, generated at build time from the pinned BTF in eng/vmlinux. The list of packages comes from the generator (eng/vmlinux/groups.txt is the map
# from structure names to packages), so it cannot go stale.
#
#   eng/build-kernel-types.sh [Debug|Release] [Group...]     the assemblies end up in artifacts/kernel-types/ (all groups when none is named)
#
# `dotnet run eng/gen-vmlinux.cs -- --where <struct>` says which package a structure is in. A package's compiler is not shared, so no memory is left
# behind (a compile of everything in one go peaked at ~1.7 GB).
set -euo pipefail
cd "$(dirname "$0")/.."

configuration="${1:-Release}"
shift || true
groups="${*:-$(dotnet run eng/gen-vmlinux.cs -- --groups)}"
groups="$(echo "$groups" | tr ' ' '\n')"
out="artifacts/kernel-types"
mkdir -p "$out"

for group in $groups; do
    echo "Nbpf.Kernel.Types.$group"
    # Group.csproj gives each group its own intermediate directory (see it).
    dotnet build src/Nbpf.Kernel.Types.Groups/Group.csproj -c "$configuration" -p:Group="$group" -nodeReuse:false -o "$out" -v:q -nologo
done
echo "$(echo "$groups" | wc -l | tr -d ' ') packages in $out"
