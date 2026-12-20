#!/usr/bin/env bash
# Refuses a tag that must not be published. Run by CI on a v* tag before anything is built, and fine to run by hand on a tagged checkout:
#
#   eng/check-release-tag.sh v0.1.0-preview.2
#
#   - the tag is a version: v<major>.<minor>.<patch>, with an optional -prerelease suffix of dot-separated identifiers (v0.1.0, v0.2.0-preview.1, v1.0.0-rc.2);
#   - its commit is on main (so a branch cannot publish);
#   - the version eng/version.sh works out from the tags is exactly the tag's, which also means nothing is added after the tag.
set -euo pipefail
cd "$(dirname "$0")/.."

tag="${1:?usage: eng/check-release-tag.sh <tag>}"
main="${NBPF_MAIN_REF:-origin/main}"

if ! [[ "$tag" =~ ^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$ ]]; then
    echo "error: '$tag' is not v<major>.<minor>.<patch>[-<prerelease>], for example v0.1.0 or v0.2.0-preview.1" >&2
    exit 1
fi
pre="${tag#*-}"
if [ "$pre" != "$tag" ]; then
    IFS=. read -ra identifiers <<< "$pre"
    for id in "${identifiers[@]}"; do
        if [[ "$id" =~ ^0[0-9]+$ ]]; then
            echo "error: '$tag' has the numeric prerelease identifier '$id' with a leading zero, which SemVer does not allow" >&2
            exit 1
        fi
    done
fi

commit="$(git rev-list -n 1 "refs/tags/$tag")"
if ! git merge-base --is-ancestor "$commit" "$main"; then
    echo "error: $tag is on ${commit:0:9}, which is not on $main: tag a commit of main" >&2
    exit 1
fi

computed="$(eng/version.sh)"
if [ "$computed" != "${tag#v}" ]; then
    echo "error: $tag is the version ${tag#v}, but the checkout works out as $computed (is the checked-out commit the tag's, with the full history and tags fetched?)" >&2
    exit 1
fi
echo "ok: $tag is version ${tag#v}, on $main"
