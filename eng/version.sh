#!/usr/bin/env bash
# Prints the version of the commit that is checked out, from the git tags (see eng/version/Nbpf.Version.csproj): v0.1.0-preview.2 on a tag is 0.1.0-preview.2.
# The checkout needs its tags and history (actions/checkout with fetch-depth: 0).
set -euo pipefail
cd "$(dirname "$0")/.."
version="$(dotnet msbuild eng/version/Nbpf.Version.csproj -restore -t:MinVer -getProperty:MinVerVersion -nologo -v:q)"
# The build metadata (+<commit>) is not part of the version NuGet compares and is not in a package's file name.
echo "${version%%+*}"
