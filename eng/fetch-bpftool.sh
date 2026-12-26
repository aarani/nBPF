#!/usr/bin/env bash
# Fetches the two bpftool releases the signing tests run into artifacts/bpftool/<version>/bpftool, checked against the sha256 below.
#
#   eng/fetch-bpftool.sh
#
# Two, because what the kernel wants signed changed in Linux 7.3: 7.7.0 signs loaders for 6.18 to 7.2, and 7.8.1 for 7.3 and later (NbpfSign=kernel).
# The releases are libbpf/bpftool's statically linked builds, so they also run in the test containers and in the QEMU guest.
set -euo pipefail
cd "$(dirname "$0")/.."

case "$(uname -m)" in
    x86_64) arch=amd64 sha_7_7=09150596f09356b0ff632dd7f9856e0ea86bf96b269e9bc94278d9a9432a268c sha_7_8=112026bbdf48d0d00ccfc4926e59878d47943f97c197f959f110abe29c898ddc ;;
    aarch64|arm64) arch=arm64 sha_7_7=d68443d945c146080151eb215bebaa400294ab7ada22af4f5d0a940f5992b9d9 sha_7_8=678cc6fdc545f6baf9fc80bbca3ab4cb0efcd3f4d814c6fada00ca0987a4c6b0 ;;
    *) echo "error: no pinned bpftool for $(uname -m)" >&2; exit 1 ;;
esac

fetch() {
    local version=$1 sha=$2 directory="artifacts/bpftool/$1"
    [ -x "$directory/bpftool" ] && return
    mkdir -p "$directory"
    local archive="$directory/bpftool.tar.gz"
    curl -fsSL --retry 3 -o "$archive" "https://github.com/libbpf/bpftool/releases/download/v$version/bpftool-v$version-$arch.tar.gz"
    echo "$sha  $archive" | { if command -v sha256sum >/dev/null; then sha256sum -c --quiet -; else shasum -a 256 -c --quiet -; fi; }
    tar -xzf "$archive" -C "$directory" bpftool
    chmod +x "$directory/bpftool"
    rm "$archive"
}

fetch 7.7.0 "$sha_7_7"
fetch 7.8.1 "$sha_7_8"
echo "bpftool 7.7.0 and 7.8.1 are in artifacts/bpftool/"
