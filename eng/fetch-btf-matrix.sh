#!/usr/bin/env bash
# Downloads the BTF of the kernels of the CO-RE portability matrix (eng/btf-matrix.tsv) to artifacts/btf-matrix/<name>.btf.
#
#   eng/fetch-btf-matrix.sh        (curl, tar with xz, dpkg-deb, bsdtar, zstd, gzip, lz4 and the .NET SDK)
#
# Each download is pinned by its sha256 in the table. BTFHub has the BTF of kernels that shipped without any, up to 5.11; a newer
# distribution kernel carries its own, so it is cut out of the distribution's kernel package (eng/extract-vmlinux-btf.cs). What is there
# already, from the same pin, is kept. Nothing here is checked in.
set -euo pipefail
cd "$(dirname "$0")/.."

out=artifacts/btf-matrix
mkdir -p "$out"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# Read on a descriptor of its own: what the loop runs must not take the table for its input.
while read -r name _ kind sha256 source <&3; do
    [[ -z "$name" || "$name" == \#* ]] && continue
    btf="$out/$name.btf"
    # A file of the repository is copied again: its line has no hash to tell a change by.
    [ "$kind" != repo ] && [ -f "$btf" ] && [ "$(cat "$out/$name.pin" 2>/dev/null)" = "$sha256" ] && continue

    rm -rf "$work/$name"
    mkdir -p "$work/$name/unpacked"
    if [ "$kind" = repo ]; then
        gzip -dc "$source" > "$btf"
    else
        package="$work/$name/download"
        curl -fsSL --retry 5 --retry-delay 5 --retry-all-errors --max-time 900 -o "$package" "$source" < /dev/null
        echo "$sha256  $package" | sha256sum -c --quiet - || { echo "error: $source is not what eng/btf-matrix.tsv pins for $name" >&2; exit 1; }
        case "$kind" in
            btfhub)
                tar -xJf "$package" -C "$work/$name/unpacked"
                mv "$work/$name"/unpacked/*.btf "$btf"
                ;;
            deb | rpm)
                if [ "$kind" = deb ]; then
                    dpkg-deb -x "$package" "$work/$name/unpacked"
                else
                    bsdtar -xf "$package" -C "$work/$name/unpacked"
                fi
                image="$(find "$work/$name/unpacked" -type f -name 'vmlinuz*' | head -1)"
                [ -n "$image" ] || { echo "error: no vmlinuz in $source" >&2; exit 1; }
                dotnet run eng/extract-vmlinux-btf.cs -- "$image" "$btf" < /dev/null
                ;;
            *)
                echo "error: eng/btf-matrix.tsv: unknown kind '$kind' of $name" >&2
                exit 1
                ;;
        esac
    fi
    echo "$sha256" > "$out/$name.pin"
    rm -rf "$work/$name"
    echo "$name: $(wc -c < "$btf" | tr -d ' ') bytes of BTF"
done 3< eng/btf-matrix.tsv
