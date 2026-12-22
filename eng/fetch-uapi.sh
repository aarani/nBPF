#!/usr/bin/env bash
# Downloads include/uapi/linux/bpf.h, pkt_cls.h, if_ether.h, in.h, in6.h, netfilter.h and lirc.h at every kernel release
# from 3.19 to the newest one the repository pins, into artifacts/kernel-uapi/ (git-ignored).
# eng/gen-helpers.cs reads them to find the first release that had each BPF helper (COMPILER.md,
# M7) and each constant (the TC_ACT_* values are macros of pkt_cls.h; EtherType and IpProto come from the
# three after it, and netfilter verdicts and infrared sample kinds from the last two). Releases are immutable,
# so a header that is already there is not fetched again.
#
#   eng/fetch-uapi.sh                 fetch what is missing
#   UAPI_DIR=<dir> eng/fetch-uapi.sh  keep them somewhere else
#
# Source: git.kernel.org's Linux tree, over HTTPS. The tags are not checked against any
# signature or hash here (the files are only read by the generator, whose output is
# reviewed as a diff), so the table is only as trustworthy as that mirror.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${UAPI_DIR:-$root/artifacts/kernel-uapi}"
base="https://git.kernel.org/pub/scm/linux/kernel/git/torvalds/linux.git/plain/include/uapi/linux"
mkdir -p "$out"

tags=(v3.19)
for minor in $(seq 0 20); do tags+=("v4.$minor"); done
for minor in $(seq 0 19); do tags+=("v5.$minor"); done
for minor in $(seq 0 18); do tags+=("v6.$minor"); done

for header in bpf pkt_cls if_ether in in6 netfilter lirc; do
    for tag in "${tags[@]}"; do
        file="$out/$header-$tag.h"
        if [ -s "$file" ]; then continue; fi
        echo "fetching $header.h at $tag"
        status=$(curl --silent --show-error --location --retry 3 --max-time 60 -w '%{http_code}' \
            -o "$file.part" "$base/$header.h?h=$tag")
        if [ "$status" = 200 ]; then
            mv "$file.part" "$file"
        elif [ "$status" = 404 ]; then
            rm -f "$file.part" # not every header is in every release (lirc.h arrived after 3.19)
        else
            rm -f "$file.part"
            echo "fetching $header.h at $tag: HTTP $status" >&2
            exit 1
        fi
        sleep 0.3
    done
done
echo "$(ls "$out" | wc -l | tr -d ' ') headers in $out"
