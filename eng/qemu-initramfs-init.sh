#!/bin/sh
# /init of the initramfs eng/rhel8-kernel.sh builds, for a kernel that has what mounts the root as modules:
# load them, mount the root share eng/qemu-test.sh serves over virtiofs, and hand over to
# eng/qemu-init.sh in it. The environment (NBPF_ROOT and the rest, from the kernel command line) goes with it.

export PATH=/bin

mount -t devtmpfs devtmpfs /dev
insmod /modules/fuse.ko
insmod /modules/virtiofs.ko
mount -t virtiofs -o ro root /newroot
mount -o move /dev /newroot/dev

# A failure here ends PID 1, which panics the kernel, and with panic=-1 and -no-reboot that ends the VM.
exec switch_root /newroot "$NBPF_ROOT/eng/qemu-init.sh"
