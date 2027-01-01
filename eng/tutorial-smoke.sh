#!/usr/bin/env bash
# Builds the tutorial of the website (examples/Tutorial, the code the pages under website/docs/learn show) from the packages eng/pack.sh made, the way a reader
# would: restored from the local feed alone into a package cache of its own. With --run it then runs every chapter's application for a few seconds, as root, and
# checks that it printed what the chapter says it prints. That loads programs into the running kernel, so it is for CI and for a machine you may break.
# The tests of the how-to page on testing a program (examples/Tutorial/Tests) are built too, and with --run run as root: every one of them has to pass.
# So is the application of the how-to page on hosting (examples/Tutorial/Host.Service), which is also published with NativeAOT, with every warning an error,
# and with --run run both ways: it has to say what it attached, dropped, measured and found healthy, and to leave nothing attached when it is stopped.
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
    if compgen -G "$project*.json" > /dev/null; then cp "$project"*.json "$dir/$name/"; fi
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
    [ "$(basename "$host")" = Host.Service ] && continue # below: it needs packages of nuget.org too
    ( cd "$host" && dotnet build --configfile ../nuget.config -nologo -v:q )
    echo "ok: built $(basename "$host")"
done

# The tests also need a test framework, and the hosted application the generic host, which only nuget.org has: the Nbpf packages still come from the local
# feed alone.
cat > "$dir/nuget.mixed.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$root/artifacts/packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Nbpf.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
( cd "$dir/Tests" && dotnet build --configfile ../nuget.mixed.config -nologo -v:q )
echo "ok: built Tests"

( cd "$dir/Host.Service" && dotnet build --configfile ../nuget.mixed.config -nologo -v:q )
echo "ok: built Host.Service"
# NativeAOT, as a user of the package would publish it: a trim or AOT warning, of the loader, the package or the example, fails it.
( cd "$dir/Host.Service" && dotnet publish -c Release -o ../Service.native -p:RestoreConfigFile="$root/$dir/nuget.mixed.config" \
    -p:TreatWarningsAsErrors=true -p:TrimmerSingleWarn=false -nologo -v:q )
[ -x "$dir/Service.native/Host" ] && ! [ -e "$dir/Service.native/Host.dll" ] || { echo "error: Host.Service was not published as a native executable" >&2; exit 1; }
echo "ok: published Host.Service with NativeAOT"

[ "${1:-}" = "--run" ] || exit 0

tests="$dir/Tests.log"
sudo env "PATH=$PATH" "DOTNET_ROOT=${DOTNET_ROOT:-}" "NUGET_PACKAGES=$NUGET_PACKAGES" dotnet test "$dir/Tests" --no-build -l "console;verbosity=normal" > "$tests" 2>&1 \
    || { echo "error: the tests failed:" >&2; cat "$tests" >&2; exit 1; }
# A skipped test counts in the total and not in the passed: as root on this kernel none may be skipped.
if ! grep -Eq '^ +Passed: 3$' "$tests" || grep -Eq '^ +Skipped: ' "$tests"; then
    echo "error: not all three tests ran and passed:" >&2
    cat "$tests" >&2
    exit 1
fi
echo "ok: ran Tests"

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

# The hosted firewall reads appsettings.json from the directory it runs in, so it runs in its output directory: what the package logs, what the application's
# handler logs of an event, the metrics and the health as the application writes them, and on being stopped the detaching. It is stopped with SIGTERM, as a
# service manager stops a service, which the host takes as it takes Ctrl-C (and the timeout of uutils coreutils does not stop a .NET process with SIGINT).
service() {
    local name="$1" from="$2" out="$dir/$1.log"
    shift 2
    ( cd "$from" && sudo env "PATH=$PATH" "DOTNET_ROOT=${DOTNET_ROOT:-}" timeout --signal=TERM --kill-after=10 12 "$@" ) > "$out" 2>&1 || true
    local pattern
    for pattern in \
        'Attached Filter of ReportingFirewall to interface lo \(XDP\)' \
        'Dropped a datagram from 127\.0\.0\.1:[0-9]+ to port 9999' \
        'firewall\.packets\.dropped = [1-9]' \
        'nbpf\.events\.lost = 0' \
        'Health of firewall: Healthy' \
        'Detached Filter of ReportingFirewall from interface lo \(XDP\)' \
        'Unloaded ReportingFirewall'; do
        if ! grep -Eq "$pattern" "$out"; then
            echo "error: $name did not print a line matching '$pattern':" >&2
            cat "$out" >&2
            exit 1
        fi
    done
    if ip -details link show lo | grep -q 'prog/xdp'; then
        echo "error: $name left an XDP program on lo" >&2
        exit 1
    fi
    echo "ok: ran $name"
    # The start of what it said, and its stop, in the run's log: what the how-to page's output is an excerpt of.
    head -n 40 "$out"
    tail -n 12 "$out"
}

service Service "$dir/Host.Service" dotnet bin/Debug/net10.0/Host.dll
service Service.native "$dir/Service.native" ./Host
