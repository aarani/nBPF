#!/usr/bin/env bash
# Builds VS Code for the Web from its sources, at the version playground/vscode-version.txt pins, into artifacts/vscode-web.
# Needs Node (the version of VS Code's .nvmrc), pnpm through corepack, libkrb5-dev and about 8 GB of memory; it takes tens of minutes, so CI caches it.
set -euo pipefail
cd "$(dirname "$0")/.."

version="$(cat playground/vscode-version.txt)"
source=artifacts/vscode-source
rm -rf "$source" artifacts/vscode-web
mkdir -p artifacts
git clone --depth 1 --branch "$version" https://github.com/microsoft/vscode.git "$source"

(
    cd "$source"
    corepack enable
    pnpm install --frozen-lockfile
    pnpm run gulp vscode-web-min
)
# The task writes beside the sources, which is artifacts/vscode-web.
test -f artifacts/vscode-web/out/vs/workbench/workbench.web.main.internal.js
