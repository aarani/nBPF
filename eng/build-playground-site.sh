#!/usr/bin/env bash
# Puts the playground's static site together in artifacts/playground/site: the host page, VS Code for the Web and the extension. Any web server can serve it.
#
#   eng/build-playground-site.sh [<VS Code web build>]     default artifacts/vscode-web (eng/build-vscode-web.sh)
#
# eng/build-playground.sh builds the extension first.
set -euo pipefail
cd "$(dirname "$0")/.."

vscode="${1:-artifacts/vscode-web}"
extension=artifacts/playground/extension
[ -d "$vscode/out" ] || { echo "no VS Code web build in $vscode (eng/build-vscode-web.sh)" >&2; exit 1; }
[ -d "$extension/dotnet" ] || { echo "no extension in $extension (eng/build-playground.sh)" >&2; exit 1; }

site=artifacts/playground/site
rm -rf "$site"
mkdir -p "$site/vscode"
cp playground/site/index.html playground/site/boot.js playground/site/NOTICE.txt "$site/"
cp -r "$extension" "$site/extension"
cp -r "$vscode/." "$site/vscode/"
find "$site/vscode" -name '*.map' -delete
echo "site in $site ($(du -sh "$site" | cut -f1))"
