#!/usr/bin/env bash
# Checks that every docs.ebpf.io link in the sources is a page that exists. The links are made from kernel names (a helper's, a map type's, a program type's), so a page the site
# does not have, or has moved, shows up here as a 404.
#
#   eng/check-doc-links.sh
#
# It asks a third party's site about each distinct link, once, a little apart, so it is not part of the pull request checks: .github/workflows/doc-links.yml runs it every week.
set -uo pipefail
cd "$(dirname "$0")/.."

urls="$(grep -rhoE 'https://docs\.ebpf\.io/[A-Za-z0-9_./-]+' src --include='*.cs' | sort -u)"
total=0
missing=0
for url in $urls; do
    total=$((total + 1))
    code="$(curl -s -o /dev/null -w '%{http_code}' --location --max-time 30 --retry 2 "$url")"
    if [ "$code" != 200 ]; then
        missing=$((missing + 1))
        echo "$code $url"
    fi
    sleep 0.25
done

echo "$total links, $missing not found"
[ "$missing" = 0 ]
