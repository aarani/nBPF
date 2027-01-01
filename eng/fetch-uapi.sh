#!/usr/bin/env bash
# Downloads include/uapi/linux/bpf.h, pkt_cls.h, if_link.h, if_ether.h, in.h, in6.h, netfilter.h, lirc.h, seg6_local.h and tcp.h, and
# include/uapi/asm-generic/socket.h, at every kernel release from 3.19 to the newest one the repository pins, into
# artifacts/kernel-uapi/ (git-ignored).
# eng/gen-helpers.cs reads them to find the first release that had each BPF helper (docs/compiler/helpers.md)
# and each constant (the TC_ACT_* values are macros of pkt_cls.h; EtherType and IpProto come from the
# three after it, netfilter verdicts and infrared sample kinds and protocols from the two after those, the SRv6
# actions from seg6_local.h, and the socket options and their levels from tcp.h, socket.h, in.h and in6.h).
# Releases are immutable, so a header that is already there is not fetched again.
# Of the newest release alone it also downloads lwtunnel.h, rtnetlink.h, netlink.h and pkt_sched.h, whose numbers (with those of
# seg6_local.h and asm-generic/socket.h) the loader speaks to the kernel with (eng/gen-net-constants.cs).
#
#   eng/fetch-uapi.sh                 fetch what is missing
#   eng/fetch-uapi.sh --newest        of the newest release only: enough for eng/gen-net-constants.cs
#   UAPI_DIR=<dir> eng/fetch-uapi.sh  keep them somewhere else
#
# Source: git.kernel.org's Linux tree, over HTTPS. The tags are not checked against any
# signature or hash here (the files are only read by the generators, whose output is
# reviewed as a diff), so the tables are only as trustworthy as that mirror.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${UAPI_DIR:-$root/artifacts/kernel-uapi}"
base="https://git.kernel.org/pub/scm/linux/kernel/git/torvalds/linux.git/plain/include/uapi"
mkdir -p "$out"

tags=(v3.19)
for minor in $(seq 0 20); do tags+=("v4.$minor"); done
for minor in $(seq 0 19); do tags+=("v5.$minor"); done
for minor in $(seq 0 18); do tags+=("v6.$minor"); done
newest="${tags[${#tags[@]} - 1]}"

case "${1:-}" in
    "") ;;
    --newest) tags=("$newest") ;;
    *) echo "usage: eng/fetch-uapi.sh [--newest]" >&2; exit 2 ;;
esac

# fetch <header's path under include/uapi> <tag>: saved as <name>-<tag>.h
fetch() {
    local path=$1 tag=$2 name file status
    name="$(basename "$path" .h)"
    file="$out/$name-$tag.h"
    if [ -s "$file" ]; then return; fi
    echo "fetching $name.h at $tag"
    status=$(curl --silent --show-error --location --retry 3 --max-time 60 -w '%{http_code}' \
        -o "$file.part" "$base/$path?h=$tag")
    if [ "$status" = 200 ]; then
        mv "$file.part" "$file"
    elif [ "$status" = 404 ]; then
        rm -f "$file.part" # not every header is in every release (lirc.h arrived after 3.19)
    else
        rm -f "$file.part"
        echo "fetching $name.h at $tag: HTTP $status" >&2
        exit 1
    fi
    sleep 0.3
}

for header in linux/bpf linux/pkt_cls linux/if_link linux/if_ether linux/in linux/in6 linux/netfilter linux/lirc linux/seg6_local linux/tcp asm-generic/socket; do
    for tag in "${tags[@]}"; do
        fetch "$header.h" "$tag"
    done
done
for path in linux/lwtunnel.h linux/seg6_local.h linux/rtnetlink.h linux/netlink.h linux/pkt_sched.h asm-generic/socket.h; do
    fetch "$path" "$newest"
done
echo "$(ls "$out" | wc -l | tr -d ' ') headers in $out"
