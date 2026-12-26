#!/usr/bin/env bash
# Fetches the stock RHEL 8.10 kernel, as Rocky Linux 8 rebuilds it from the same source (its packages
# download with no login), and prepares what eng/qemu-test.sh needs to boot it. Nothing is rebuilt and no
# config changes: the kernel binary and its modules are the distribution's.
#
#   eng/rhel8-kernel.sh            writes, under artifacts/rhel8/:
#     vmlinuz, config              the kernel and the config it was built with
#     initramfs.cpio.gz            loads virtiofs, which the kernel has as a module, and mounts the root
#     modules/lib/modules/<ver>/   the modules, for the guest to load the rest from as it needs them
#
# Needs bsdtar, cpio, xz, depmod and a statically linked busybox (busybox-static on Ubuntu).
set -euo pipefail
cd "$(dirname "$0")/.."

# Pinned by name and content. kernel-core has the kernel and most modules the tests use; kernel-modules
# completes what `dnf install kernel` puts on a machine.
release=4.18.0-553.201.1.el8_10.x86_64
base=https://dl.rockylinux.org/pub/rocky/8/BaseOS/x86_64/os/Packages/k
packages=(
    "kernel-core-$release.rpm b3eb5a3ae7bdc3ac7f07bdf9a113a3e38b0d3e23d8d5a2b7c2e5348d4fb513de"
    "kernel-modules-$release.rpm d1a0e8728069d89b916157a88f947f5933d33d34640098663b85687249412063"
)

out=artifacts/rhel8
rm -rf "$out/unpacked" "$out/modules" "$out/initramfs"
mkdir -p "$out/rpm" "$out/unpacked"

for package in "${packages[@]}"; do
    read -r name sha256 <<< "$package"
    if ! echo "$sha256  $out/rpm/$name" | sha256sum -c --status 2>/dev/null; then
        curl -fsSL --retry 5 --retry-all-errors -o "$out/rpm/$name" "$base/$name"
        echo "$sha256  $out/rpm/$name" | sha256sum -c
    fi
    bsdtar -xf "$out/rpm/$name" -C "$out/unpacked"
done

unpacked="$out/unpacked/lib/modules/$release"
cp "$unpacked/vmlinuz" "$unpacked/config" "$out/"

# The modules as a modprobe in the guest wants them: under lib/modules/<release>, with the dependency and
# alias files the packages leave to the installation to write. The kernel asks for modules by alias (a veth
# link, a tc classifier), so depmod is what makes those work.
tree="$out/modules/lib/modules/$release"
mkdir -p "$tree"
cp -r "$unpacked/kernel" "$unpacked/modules.order" "$unpacked/modules.builtin" "$tree/"
depmod -b "$out/modules" "$release"

# The initramfs: busybox, the modules of the root share (decompressed: this kernel loads no .xz itself),
# and eng/qemu-initramfs-init.sh.
busybox="$(command -v busybox)"
if ldd "$busybox" > /dev/null 2>&1; then
    echo "error: $busybox is dynamically linked; the initramfs needs a static one (busybox-static)" >&2
    exit 1
fi

initramfs="$out/initramfs"
mkdir -p "$initramfs"/{bin,dev,newroot,modules}
cp "$busybox" "$initramfs/bin/busybox"
for applet in sh mount insmod switch_root; do ln -s busybox "$initramfs/bin/$applet"; done
install -m 755 eng/qemu-initramfs-init.sh "$initramfs/init"
# In the order they load in: each after what it depends on.
for module in fs/fuse/fuse fs/fuse/virtiofs; do
    xz -dc "$unpacked/kernel/$module.ko.xz" > "$initramfs/modules/$(basename "$module").ko"
done
(cd "$initramfs" && find . -print0 | cpio --null -o -H newc --owner=0:0 --quiet) | gzip > "$out/initramfs.cpio.gz"

rm -rf "$out/unpacked" "$initramfs"
echo "$release: $out/vmlinuz, $out/initramfs.cpio.gz, $out/modules"
