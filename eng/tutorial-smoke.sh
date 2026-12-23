#!/usr/bin/env bash
# Builds the tutorial of the website (examples/Tutorial, the code the pages under website/docs/learn show) from the packages eng/pack.sh made, the way a reader
# would: restored from the local feed alone into a package cache of its own. With --run it then runs every chapter's application for a few seconds, as root, and
# checks that it printed what the chapter says it prints. That loads programs into the running kernel, so it is for CI and for a machine you may break.
#
#   eng/pack.sh && eng/tutorial-smoke.sh [--run]
set -euo pipefail
cd "$(dirname "$0")/.."

root="$PWD"
version="${NBPF_VERSION:-$(cat artifacts/version.txt)}"
[ -d artifacts/packages ] || { echo "error: no artifacts/packages: run eng/pack.sh first" >&2; exit 1; }

dir=artifacts/tutorial
rm -rf "$dir"
mkdir -p "$dir"
export NUGET_PACKAGES="$root/$dir/.packages"

# A copy, with the version the packages were made as in place of the one the tutorial names.
for project in examples/Tutorial/*/; do
    name="$(basename "$project")"
    mkdir -p "$dir/$name"
    cp "$project"*.cs "$project"*.csproj "$dir/$name/"
    sed -i.bak -E "s/(Include=\"Nbpf\.[A-Za-z.]+\" Version=\")[^\"]+/\1$version/" "$dir/$name/"*.csproj
    rm "$dir/$name/"*.bak
done

cat > "$dir/nuget.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$root/artifacts/packages" />
  </packageSources>
</configuration>
XML

for host in "$dir"/Host.*/; do
    ( cd "$host" && dotnet build --configfile ../nuget.config -nologo -v:q )
    echo "ok: built $(basename "$host")"
done

[ "${1:-}" = "--run" ] || exit 0

# Something for the programs to see while they run: new processes, pings and datagrams for the port the firewall blocks.
(
    while true; do
        /bin/true
        ping -c 1 -W 1 127.0.0.1 > /dev/null 2>&1 || true
        echo hello > /dev/udp/127.0.0.1/9999 2> /dev/null || true
        sleep 0.2
    done
) &
activity=$!
trap 'kill "$activity" 2> /dev/null || true' EXIT

# chapter, then what lines of its output have to match
check() {
    local name="$1" out="$dir/$1.log"
    shift
    # Ctrl-C after a few seconds: each application stops on it, and detaches its programs.
    sudo env "PATH=$PATH" "DOTNET_ROOT=${DOTNET_ROOT:-}" timeout --signal=INT --kill-after=10 8 dotnet "$dir/Host.$name/bin/Debug/net10.0/Host.dll" > "$out" 2>&1 || true
    for pattern in "$@"; do
        if ! grep -Eq "$pattern" "$out"; then
            echo "error: $name did not print a line matching '$pattern':" >&2
            cat "$out" >&2
            exit 1
        fi
    done
    echo "ok: ran $name"
}

check Hello '^[1-9][0-9]* programs started$'
check Counter '^ +[0-9]+ +[1-9][0-9]*$'
check Events '^pid [0-9]+ +user [0-9]+ +true$'
check Family '^true \([0-9]+\) <- .+ \([0-9]+\) <- .+ \([0-9]+\)$'
check Packets '^icmp [1-9][0-9]* '
check Firewall '^a datagram for port 9999: Drop$' '^a datagram for port 53: Pass$' '^[1-9][0-9]* dropped$'
check Timing '^[1-9][0-9]* processes, '
check Debugging '^Attached\. '
