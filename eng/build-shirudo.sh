#!/usr/bin/env bash
# Builds Shirudo's shirudo-build (https://github.com/shirudo-dev/shirudo), at the commit pinned here, into artifacts/shirudo/shirudo-build, for the test that
# has it sign what a build of nBPF's writes (NbpfSign=shirudo):
#
#   eng/build-shirudo.sh
#   NBPF_SHIRUDO_BUILD=$PWD/artifacts/shirudo/shirudo-build dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~Shirudos_builder
#
# shirudo-build keeps the key in locked memory, so what runs it needs an unlimited locked-memory limit.
#
# Needs Ubuntu 26.04 or another system with OpenSSL 3.5, git, curl, dpkg-deb, the .NET SDK and: build-essential pkg-config clang llvm libssl-dev libelf-dev
# zlib1g-dev libcurl4-openssl-dev libtss2-dev libluajit-5.1-dev zstd. The BPF programs the builder embeds are compiled against a vmlinux.h, made from the
# BTF of Ubuntu's mainline build of Linux 7.4.
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"

commit=0cb42984a342fedba269573a6c70eefe39fda0b8
kernel=https://kernel.ubuntu.com/mainline/v7.4/amd64/linux-image-unsigned-7.4.0-070400-generic_7.4.0-070400.202612202132_amd64.deb
kernel_sha=a1a2830f406fec766c0bd1dc5c90926b35a8b2cd4b3b695df97513d6b8313c0e
output="$root/artifacts/shirudo"

if [ -x "$output/shirudo-build" ]; then
    echo "$output/shirudo-build is built already"
    exit 0
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

curl -fsSL --retry 3 -o "$work/kernel.deb" "$kernel"
echo "$kernel_sha  $work/kernel.deb" | sha256sum -c --quiet -
dpkg-deb -x "$work/kernel.deb" "$work/kernel"
dotnet run eng/extract-vmlinux-btf.cs -- "$work"/kernel/boot/vmlinuz-* "$work/vmlinux.btf"

# The commit's own content is what names it, so nothing else can arrive under it.
git init -q "$work/shirudo"
git -C "$work/shirudo" fetch -q --depth 1 https://github.com/shirudo-dev/shirudo.git "$commit"
git -C "$work/shirudo" checkout -q FETCH_HEAD

make -C "$work/shirudo" -j"$(nproc)" shirudo-build SHIRUDO_CLANG_PATH="$(command -v clang)" CLANG="$(command -v clang)" BPF_VMLINUX_BTF="$work/vmlinux.btf"
mkdir -p "$output"
install -m 0755 "$work/shirudo/tools/shirudo-build/shirudo-build" "$output/shirudo-build"
echo "built $output/shirudo-build from shirudo $commit"
