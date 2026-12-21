#!/usr/bin/env bash
# Fetches Ubuntu's kernel package for the pinned release and writes its BTF to eng/vmlinux/, which is what eng/gen-vmlinux.cs reads.
#
#   eng/fetch-ubuntu-btf.sh
#
# Ubuntu 22.04 and newer ship their BTF inside the kernel (BTFHub, which exists for kernels that shipped without, stops at 20.04), so the package is the
# source: its boot image holds a compressed vmlinux whose .BTF section is the file. The download goes through apt, in a Debian container with Ubuntu's archive
# keyring, so the package index is checked against Ubuntu's signature before the package's hash is; and the result must also match the sha256 below, which
# is what keeps a later run honest. To move to a newer kernel, change the four settings, run it, and commit the file it writes.
#
# Runs in a container (Apple's `container` on macOS, docker elsewhere; see eng/container-runtime.sh) and needs network access.
set -euo pipefail

suite=resolute-updates                                    # Ubuntu 26.04
package=linux-image-unsigned-7.0.0-48-generic
version=7.0.0-48.48
sha256=c995ae110306d1f771496210556af90885080bb851d1b9943d5cead7390eb4cd
output=eng/vmlinux/vmlinux-ubuntu-7.0.0-48-generic-amd64.btf.gz

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$root/eng/container-runtime.sh"

exec "$CONTAINER_RUNTIME" run --rm -i -v "$root":/src -w /src \
    -e SUITE="$suite" -e PACKAGE="$package" -e VERSION="$version" -e SHA256="$sha256" -e OUTPUT="$output" \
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

mkdir -p /tmp/work && cd /tmp/work
apt-get "${apt_opts[@]}" download "$PACKAGE=$VERSION" >/dev/null
deb="$(ls ./*.deb)"
echo "$SHA256  $deb" | sha256sum -c --quiet - || { echo "error: $deb is not the package pinned in eng/fetch-ubuntu-btf.sh" >&2; exit 1; }
echo "$deb: $(wc -c < "$deb") bytes, sha256 matches the pin"

dpkg-deb -x "$deb" extracted
image="$(ls extracted/boot/vmlinuz-*)"
dotnet run /src/eng/extract-vmlinux-btf.cs -- "$image" /tmp/work/vmlinux.btf
echo "BTF: $(wc -c < /tmp/work/vmlinux.btf) bytes"
gzip -9 -c /tmp/work/vmlinux.btf > "/src/$OUTPUT"
echo "wrote $OUTPUT ($(wc -c < "/src/$OUTPUT") bytes)"
EOF2
