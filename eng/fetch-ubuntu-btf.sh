#!/usr/bin/env bash
# Fetches Ubuntu's kernel packages for the pinned release and writes their BTF to eng/vmlinux/, which is what eng/gen-vmlinux.cs and eng/gen-kfuncs.cs
# read: the kernel's own, and that of each module with something a BPF program uses, which is split BTF on top of it.
#
#   eng/fetch-ubuntu-btf.sh          download the pinned packages and write the BTF
#   eng/fetch-ubuntu-btf.sh --pin    first write eng/vmlinux/packages.sha256 again, from Ubuntu's signed index
#
# No module and no package is listed here. The packages are every one of the release that carries kernel modules (by name, from the index), and the modules
# are the ones eng/scan-module-btf.cs finds in them: a new kernel brings its own.
#
# Ubuntu 22.04 and newer ship their BTF inside the kernel (BTFHub, which exists for kernels that shipped without, stops at 20.04), so the packages are the
# source: the boot image holds a compressed vmlinux whose .BTF section is the file, and each module has a .BTF section of its own. The download goes
# through apt, in a Debian container with Ubuntu's archive keyring, so the package index is checked against Ubuntu's signature before a package's hash is;
# and each package must also match its sha256 in eng/vmlinux/packages.sha256, which is what keeps a later run honest. To move to a newer kernel, change
# the settings, run it with --pin, and commit the files it writes.
#
# Runs in a container (Apple's `container` on macOS, docker elsewhere; see eng/container-runtime.sh) and needs network access.
set -euo pipefail

suite=resolute-updates                                    # Ubuntu 26.04
release=7.0.0-48-generic
version=7.0.0-48.48
pinned=eng/vmlinux

pin=0
case "${1:-}" in
    "") ;;
    --pin) pin=1 ;;
    *) echo "usage: eng/fetch-ubuntu-btf.sh [--pin]" >&2; exit 1 ;;
esac

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$root/eng/container-runtime.sh"

exec "$CONTAINER_RUNTIME" run --rm -i -v "$root":/src -w /src \
    -e SUITE="$suite" -e RELEASE="$release" -e VERSION="$version" -e PINNED="$pinned" -e PIN="$pin" \
    -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 \
    mcr.microsoft.com/dotnet/sdk:10.0 bash -s <<'EOF2'
set -euo pipefail
apt-get update -qq >/dev/null
DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends ca-certificates ubuntu-keyring xz-utils zstd >/dev/null

# A second, separate apt, for Ubuntu's archive only, for the amd64 package whatever this container's architecture is. restricted has NVIDIA's modules.
apt=/tmp/ubuntu-apt
mkdir -p "$apt/state/lists/partial" "$apt/cache/archives/partial"
echo "deb [arch=amd64 signed-by=/usr/share/keyrings/ubuntu-archive-keyring.gpg] http://archive.ubuntu.com/ubuntu $SUITE main restricted" > "$apt/sources.list"
apt_opts=(-o Dir::Etc::sourcelist="$apt/sources.list" -o Dir::Etc::sourceparts=/dev/null -o Dir::State="$apt/state" -o Dir::Cache="$apt/cache"
          -o APT::Architecture=amd64 -o APT::Architectures=amd64 -o Dir::State::status=/dev/null)
apt-get "${apt_opts[@]}" update -qq

# The boot image, and every package of the release with modules: linux-modules (the kernel's own), linux-modules-* and linux-main-modules-* (drivers
# Ubuntu builds beside it). The -unsigned packages are the same modules again, before signing.
apt-cache "${apt_opts[@]}" pkgnames > /tmp/names
grep -E "^linux-(image-unsigned|modules|modules-.+|main-modules-.+)-$RELEASE\$" /tmp/names |
    grep -vE "^linux-main-modules-.+-unsigned-$RELEASE\$" | LC_ALL=C sort > /tmp/packages
for package in "linux-image-unsigned-$RELEASE" "linux-modules-$RELEASE"; do
    grep -qx "$package" /tmp/packages || { echo "error: $SUITE has no $package" >&2; exit 1; }
done

pins="/src/$PINNED/packages.sha256"
if [ "$PIN" = 1 ]; then
    {
        echo "# The packages eng/fetch-ubuntu-btf.sh reads, written by it with --pin from Ubuntu's signed index: sha256, package=version."
        while read -r package; do
            # The release's version, or a rebuild of it (restricted modules are rebuilt as <version>+1).
            found="$(apt-cache "${apt_opts[@]}" madison "$package" | awk -F'|' '{gsub(/ /, "", $2); print $2}' |
                grep -E "^${VERSION//./\\.}(\+[0-9]+)?\$" | sort -V | tail -n 1)" || true
            [ -n "$found" ] || { echo "error: $SUITE has no $package of version $VERSION" >&2; exit 1; }
            sha256="$(apt-cache "${apt_opts[@]}" show "$package=$found" | awk '$1 == "SHA256:" { print $2; exit }')"
            echo "$sha256  $package=$found"
        done < /tmp/packages
    } > /tmp/pins
    cp /tmp/pins "$pins"
    chown --reference="/src/$PINNED" "$pins"
    echo "wrote $PINNED/packages.sha256 ($(wc -l < /tmp/packages) packages)"
fi

[ -f "$pins" ] || { echo "error: no $PINNED/packages.sha256; run eng/fetch-ubuntu-btf.sh --pin" >&2; exit 1; }
grep -v '^#' "$pins" | awk '{ sub(/=.*/, "", $2); print $2 }' | LC_ALL=C sort > /tmp/pinned-packages
diff -u /tmp/pinned-packages /tmp/packages || {
    echo "error: the packages with modules of $RELEASE are not those in $PINNED/packages.sha256 (- pinned, + in $SUITE); run eng/fetch-ubuntu-btf.sh --pin" >&2
    exit 1
}

# Each package is downloaded and unpacked into a directory of its own, if its hash is the pinned one.
mkdir -p /tmp/work/packages /tmp/work/modules
while read -r sha256 wanted; do
    package="${wanted%%=*}"
    mkdir -p "/tmp/work/download/$package" && cd "/tmp/work/download/$package"
    apt-get "${apt_opts[@]}" download "$wanted" >/dev/null
    deb="$(ls ./*.deb)"
    echo "$sha256  $deb" | sha256sum -c --quiet - || { echo "error: $deb is not the package pinned in $PINNED/packages.sha256" >&2; exit 1; }
    echo "$package: $(wc -c < "$deb") bytes, sha256 matches the pin"
    dpkg-deb -x "$deb" "/tmp/work/packages/$package"
    rm "$deb"
done < <(grep -v '^#' "$pins")
cd /src

# The scan builds src/Nbpf.Btf, on a copy: building in /src would leave this container's intermediate files, owned by root, in the checkout.
mkdir -p /tmp/tools
tar -C /src --exclude=bin --exclude=obj -c Directory.Build.props src/Directory.Build.props src/Nbpf.Btf src/Shared eng/scan-module-btf.cs | tar -C /tmp/tools -x

write() { # btf-file name
    local output="$PINNED/$2-ubuntu-$RELEASE-amd64.btf.gz"
    # gzip stamps the time: a file that holds the same BTF already is left as it is.
    if [ -f "/src/$output" ] && gzip -dc "/src/$output" | cmp -s - "$1"; then
        echo "unchanged $output"
        return
    fi
    gzip -9 -c "$1" > "/src/$output"
    chown --reference="/src/$PINNED" "/src/$output"
    echo "wrote $output ($(wc -c < "/src/$output") bytes, from $(wc -c < "$1") of BTF)"
}

image="$(ls "/tmp/work/packages/linux-image-unsigned-$RELEASE"/boot/vmlinuz-*)"
dotnet run /src/eng/extract-vmlinux-btf.cs -- "$image" /tmp/work/vmlinux.btf
write /tmp/work/vmlinux.btf vmlinux

# Every directory but the image's: it has no modules.
rm -rf "/tmp/work/packages/linux-image-unsigned-$RELEASE"
dotnet run /tmp/tools/eng/scan-module-btf.cs -- /tmp/work/vmlinux.btf /tmp/work/modules /tmp/work/packages/*

for btf in /tmp/work/modules/module-*.btf; do
    write "$btf" "$(basename "$btf" .btf)"
done
# What the scan did not find this time goes: a module the release no longer has, or another release's.
for output in "/src/$PINNED"/module-*.btf.gz; do
    name="$(basename "$output")"
    name="${name%%-ubuntu-*}"
    if [ ! -f "/tmp/work/modules/$name.btf" ] || [ "$output" != "/src/$PINNED/$name-ubuntu-$RELEASE-amd64.btf.gz" ]; then
        rm "$output"
        echo "removed ${output#/src/}"
    fi
done
EOF2
