#!/usr/bin/env bash
# Fetches Ubuntu's kernel packages for the pinned release and writes their BTF to eng/vmlinux/, which is what eng/gen-vmlinux.cs and eng/gen-kfuncs.cs
# read: the kernel's own, and that of each module listed below, which is split BTF on top of it.
#
#   eng/fetch-ubuntu-btf.sh
#
# Ubuntu 22.04 and newer ship their BTF inside the kernel (BTFHub, which exists for kernels that shipped without, stops at 20.04), so the packages are the
# source: the boot image holds a compressed vmlinux whose .BTF section is the file, and each module has a .BTF section of its own. The download goes
# through apt, in a Debian container with Ubuntu's archive keyring, so the package index is checked against Ubuntu's signature before a package's hash is;
# and each package must also match its sha256 below, which is what keeps a later run honest. To move to a newer kernel, change the settings, run it, and
# commit the files it writes.
#
# Runs in a container (Apple's `container` on macOS, docker elsewhere; see eng/container-runtime.sh) and needs network access.
set -euo pipefail

suite=resolute-updates                                    # Ubuntu 26.04
release=7.0.0-48-generic
version=7.0.0-48.48
image_sha256=c995ae110306d1f771496210556af90885080bb851d1b9943d5cead7390eb4cd
modules_sha256=0f87d62c2a7204e4e27e7b7f7a3915d39b920fc1fac145fc315564b2d3a0f39b
pinned=eng/vmlinux

# The modules whose BTF is pinned, by their path under lib/modules/<release>/kernel: those the pinned release ships that have kernel functions for
# programs to call (kfuncs). A module new to the list is written as eng/vmlinux/module-<name>-ubuntu-<release>-amd64.btf.gz, and the generators and the
# compiler read every such file.
modules="net/netfilter/nf_conntrack net/netfilter/nf_nat net/netfilter/nf_flow_table net/ipv4/fou net/ipv4/tcp_bbr net/ipv4/tcp_dctcp net/xfrm/xfrm_interface"

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$root/eng/container-runtime.sh"

exec "$CONTAINER_RUNTIME" run --rm -i -v "$root":/src -w /src \
    -e SUITE="$suite" -e RELEASE="$release" -e VERSION="$version" -e IMAGE_SHA256="$image_sha256" -e MODULES_SHA256="$modules_sha256" \
    -e PINNED="$pinned" -e MODULES="$modules" \
    -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 \
    mcr.microsoft.com/dotnet/sdk:10.0 bash -s <<'EOF2'
set -euo pipefail
apt-get update -qq >/dev/null
DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends ca-certificates ubuntu-keyring xz-utils zstd >/dev/null

# A second, separate apt, for Ubuntu's archive only, for the amd64 package whatever this container's architecture is.
apt=/tmp/ubuntu-apt
mkdir -p "$apt/state/lists/partial" "$apt/cache/archives/partial"
echo "deb [arch=amd64 signed-by=/usr/share/keyrings/ubuntu-archive-keyring.gpg] http://archive.ubuntu.com/ubuntu $SUITE main" > "$apt/sources.list"
apt_opts=(-o Dir::Etc::sourcelist="$apt/sources.list" -o Dir::Etc::sourceparts=/dev/null -o Dir::State="$apt/state" -o Dir::Cache="$apt/cache"
          -o APT::Architecture=amd64 -o APT::Architectures=amd64 -o Dir::State::status=/dev/null)
apt-get "${apt_opts[@]}" update -qq

# Downloads a package and unpacks it into a directory of its own, if its hash is the pinned one.
unpack() { # package sha256 directory
    mkdir -p "/tmp/work/$3" && cd "/tmp/work/$3"
    apt-get "${apt_opts[@]}" download "$1=$VERSION" >/dev/null
    local deb
    deb="$(ls ./*.deb)"
    echo "$2  $deb" | sha256sum -c --quiet - || { echo "error: $deb is not the package pinned in eng/fetch-ubuntu-btf.sh" >&2; exit 1; }
    echo "$deb: $(wc -c < "$deb") bytes, sha256 matches the pin"
    dpkg-deb -x "$deb" extracted
}

pin() { # compressed-file-in-a-package name
    dotnet run /src/eng/extract-vmlinux-btf.cs -- "$1" "/tmp/work/$2.btf"
    local output="$PINNED/$2-ubuntu-$RELEASE-amd64.btf.gz"
    gzip -9 -c "/tmp/work/$2.btf" > "/src/$output"
    echo "wrote $output ($(wc -c < "/src/$output") bytes, from $(wc -c < "/tmp/work/$2.btf") of BTF)"
}

unpack "linux-image-unsigned-$RELEASE" "$IMAGE_SHA256" image
pin "$(ls /tmp/work/image/extracted/boot/vmlinuz-*)" vmlinux

unpack "linux-modules-$RELEASE" "$MODULES_SHA256" modules
for module in $MODULES; do
    # /lib is a link to usr/lib in the newer packages.
    file="$(find /tmp/work/modules/extracted -path "*/modules/$RELEASE/kernel/$module.ko.zst")"
    [ -n "$file" ] || { echo "error: the package has no $module.ko.zst" >&2; exit 1; }
    pin "$file" "module-$(basename "$module")"
done
EOF2
