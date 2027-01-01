#!/usr/bin/env bash
# `dotnet nbpf` the way a user runs it, on the machine this is: Linux, macOS or Windows (Git's bash). It installs the tool from the packages eng/pack.sh made and
#   1. runs examples/Tutorial (on Windows, its code with this checkout's packages), its programs verified and its tests run, on every supported kernel;
#   2. runs it again on the target alone with --offline, so that everything has to come from the cache;
#      and examples/TestingPlatform, test projects of Microsoft.Testing.Platform, on the target,
#      and examples/Network, tests on a veth pair set up with the guest's ip, tc, nft and iptables, on every supported kernel (on 5.4 and 5.10 from its built assembly);
#   3. builds a project with NbpfVerify=true: the tutorial's programs pass, and a program the verifier refuses fails the build at its C# line.
# The Live kernels workflow runs it on each system's runner. QEMU has to be installed.
#
#   eng/tool-demo.sh <directory that holds packages/ and version.txt, as eng/pack.sh writes them under artifacts/>
set -euo pipefail
cd "$(dirname "$0")/.."

# .NET reads Windows paths, which Git's bash gives in its own form.
native() { if command -v cygpath > /dev/null; then cygpath -m "$1"; else echo "$1"; fi; }

input="$(cd "${1:?usage: eng/tool-demo.sh <directory>}" && pwd)"
version="$(tr -d '\r\n' < "$input/version.txt")"
dir=artifacts/tool-demo
rm -rf "$dir"
mkdir -p "$dir"

cat > "$dir/nuget.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$(native "$input/packages")" />
  </packageSources>
</configuration>
XML
dotnet tool install Nbpf.Tool --version "$version" --tool-path "$dir/tools" --configfile "$dir/nuget.config"
export PATH="$PWD/$dir/tools:$PATH"

# A project file of the tutorial with this checkout's packages in place of the published ones it names.
with_these_packages() { sed -E "s/(Include=\"Nbpf\.[A-Za-z.]+\" Version=\")[^\"]+/\1$version/" "$1" > "$2"; }
# What is under artifacts/ is built as the tutorial is, not as the repository is.
cp examples/Directory.Build.props "$dir/Directory.Build.props"
# The packages of this checkout are cached apart from the user's.
packages_of_this_checkout="$(native "$PWD/$dir/.packages")"

# The tutorial as it is committed builds from the packages on nuget.org. Not on Windows yet: up to 0.1.0-preview.6 the compiler's targets could not compile there
# (a directory's trailing backslash escaped the quote that closed it on the command line), so there it is built from this checkout's packages.
tutorial=examples/Tutorial
platform=examples/TestingPlatform
network=examples/Network
# Git's bash on Windows has cygpath; what uname says there differs between the x86_64 and the arm64 build of it.
if command -v cygpath > /dev/null; then
    # Beside each other as in examples/, since the test projects reference the tutorial's programs by a relative path.
    tutorial="$dir/Tutorial"
    platform="$dir/TestingPlatform"
    network="$dir/Network"
    export NUGET_PACKAGES="$packages_of_this_checkout"
    # The tests also need a test framework, which only nuget.org has.
    cat > "$dir/nuget.tests.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$(native "$input/packages")" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Nbpf.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
    for project in examples/Tutorial/*/ examples/TestingPlatform/*/ examples/Network/; do
        copy="$dir/${project#examples/}"
        copy="${copy%/}/"
        mkdir -p "$copy"
        cp "$project"*.cs "$copy"
        with_these_packages "$project"*.csproj "$copy$(basename "$project"*.csproj)"
    done
    cp "$dir/nuget.tests.config" "$tutorial/nuget.config"
    cp "$dir/nuget.tests.config" "$platform/nuget.config"
    cp "$dir/nuget.tests.config" "$network/nuget.config"
fi

echo "=== every supported kernel"
dotnet nbpf test "$tutorial" --results "$dir/results-all"

echo "=== the target alone, from the cache"
dotnet nbpf test "$tutorial" --kernels target --offline --results "$dir/results-target"

echo "=== Microsoft.Testing.Platform test projects, MSTest's and xunit v3's, on the target"
dotnet nbpf test "$platform" --kernels target --results "$dir/results-platform" | tee "$dir/platform.log"
# Each project's results come back for the kernel, as a vstest project's do, and are counted in its line of the summary.
for pattern in '^  tests MSTestTests: 2 passed, 0 failed, 0 skipped' '^  tests XunitTests: 2 passed, 0 failed, 0 skipped' '^5\.15\.[0-9]+ .*4 passed, 0 failed, 0 skipped'; do
    grep -Eq "$pattern" "$dir/platform.log" || { echo "error: no line of the report matches '$pattern'" >&2; exit 1; }
done

echo "=== tests on a real link, with ip, tc, nft and iptables, on every supported kernel"
dotnet nbpf test "$network" --results "$dir/results-network" | tee "$dir/network.log"
# The project's programs are built for 5.15, so on the older kernels the loader supports, the tool runs none of it. The built test assembly has no target, as a
# project of the loader alone has none: given that, it runs there, where the one test that attaches a program skips and the rest pass as everywhere.
loader="$(tr -d '\r' < eng/supported-kernels.tsv | awk '$1 !~ /^#/ && $2 == "loader" { printf "%s%s", separator, $1; separator = "," }')"
dotnet nbpf test "$network/bin/Release/net10.0/NetworkTests.dll" --kernels "$loader" --results "$dir/results-network-loader" | tee -a "$dir/network.log"
while read -r series what; do
    case "$series" in '' | '#'*) continue ;; esac
    expected="6 passed, 0 failed, 0 skipped"
    if [ "$what" = loader ]; then expected="5 passed, 0 failed, 1 skipped"; fi
    grep -Eq "^${series//./\\.}(\\.[0-9]+)? .*$expected" "$dir/network.log" || { echo "error: Linux $series did not report $expected" >&2; exit 1; }
done < <(tr -d '\r' < eng/supported-kernels.tsv)

# Projects of their own for the build's verify step, from the packages of this checkout.
export NUGET_PACKAGES="$packages_of_this_checkout"
project() { # <directory> <source files...>
    mkdir -p "$1"
    with_these_packages examples/Tutorial/Kernel/Kernel.csproj "$1/Kernel.csproj"
    cp "${@:2}" "$1/"
}
project "$dir/verify/Tutorial" examples/Tutorial/Kernel/*.cs
project "$dir/verify/Refused" examples/Mistakes/UncheckedPacket.cs
cp "$dir/nuget.config" "$dir/verify/nuget.config"

# On Linux NbpfVerify loads into the running kernel, which takes root; asking for kernels takes the route macOS and Windows take on their own.
route=()
if [ "$(uname -s)" = Linux ]; then route=(-p:NbpfVerifyKernels=target); fi

echo "=== NbpfVerify: programs the kernel takes"
dotnet build "$dir/verify/Tutorial" -nologo -v:m -p:NbpfVerify=true "${route[@]+"${route[@]}"}"

echo "=== NbpfVerify: a program the kernel refuses, which the compiler is told to let through"
if dotnet build "$dir/verify/Refused" -nologo -v:m -p:NbpfVerify=true -p:NbpfCheckPacketBounds=false "${route[@]+"${route[@]}"}" > "$dir/refused.log" 2>&1; then
    echo "error: the build of a program the verifier refuses passed:" >&2
    cat "$dir/refused.log" >&2
    exit 1
fi
cat "$dir/refused.log"
grep -Eq 'UncheckedPacket\.cs\([0-9]+,[0-9]+\): error NBPF7[0-9]{3}: .*\[Linux 5\.15\.' "$dir/refused.log" \
    || { echo "error: the refusal is not an error at the C# line that names the kernel" >&2; exit 1; }
echo "ok: dotnet nbpf"
