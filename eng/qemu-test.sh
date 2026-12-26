#!/usr/bin/env bash
# Boots a kernel in QEMU and runs the Linux tests (tests/Nbpf.Core.Tests) inside it,
# for kernels Apple's `container` can't run (see eng/build-kernel.sh). Built for a
# Linux CI runner; plain QEMU, no VM tooling on top.
#
#   eng/qemu-test.sh <bzImage> [extra dotnet test args...]
#
# The guest has no disk image. Its root filesystem is this host's own, shared
# read-only over 9p, so it sees the same dotnet SDK and the same paths. The checkout
# is a second, writable 9p share mounted over its own path, where the tests write
# their results. eng/qemu-init.sh is the guest's PID 1: it mounts what a root
# filesystem needs, runs the tests, records the exit code and powers off.
#
# A stock distribution kernel (eng/rhel8-kernel.sh) has no 9p, and has its drivers as modules. With
# QEMU_INITRD set, the guest boots that initramfs, which loads virtiofs and mounts the root
# (eng/qemu-initramfs-init.sh); the root and the checkout are then virtiofs shares, served by virtiofsd
# (which needs sudo, to share every file of this host). Everything else is the same, and the guest's console and
# kernel log are also kept, in artifacts/qemu/console.log and dmesg.log.
#
# Build the tests on the host first (dotnet build <test project> -c Release):
# the guest runs them with --no-build and never touches NuGet.
#
#   TEST_PROJECT (default tests/Nbpf.Core.Tests): the project to run, built first
#   QEMU_MEMORY (default 4G), QEMU_TIMEOUT seconds (default 1800)
#   QEMU_INITRD: the initramfs of a kernel that needs one, which also selects virtiofs for the shares
#   QEMU_MODULES: a directory of kernel modules (<release>/...), which the guest sees as its /lib/modules
set -euo pipefail

kernel="${1:?usage: eng/qemu-test.sh <bzImage> [dotnet test args...]}"
shift
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
kernel="$(cd "$(dirname "$kernel")" && pwd)/$(basename "$kernel")"

state="$root/artifacts/qemu"
mkdir -p "$state"
rm -f "$state/exit" "$state/output.log" "$state/console.log" "$state/dmesg.log"

# What the guest runs, and the environment it runs with: the host's PATH and
# DOTNET_ROOT, so the same SDK is found through the shared root filesystem.
{
    printf 'export PATH=%q\n' "$PATH"
    printf 'export DOTNET_ROOT=%q\n' "${DOTNET_ROOT:-$(dirname "$(readlink -f "$(command -v dotnet)")")}"
    # Where eng/gen-helper-probes.sh asks the guest to write the helper probe file.
    if [ -n "${NBPF_DUMP_HELPER_PROBES:-}" ]; then printf 'export NBPF_DUMP_HELPER_PROBES=%q\n' "$NBPF_DUMP_HELPER_PROBES"; fi
    for name in NBPF_IGNORE_KERNEL_RELEASE NBPF_LOG_TESTS_TO_KMSG; do
        if [ -n "${!name:-}" ]; then printf 'export %s=%q\n' "$name" "${!name}"; fi
    done
} > "$state/env"
{
    printf 'cd %q\n' "$root"
    printf 'dotnet test %q -c Release --no-build -l %q' "${TEST_PROJECT:-tests/Nbpf.Core.Tests}" "console;verbosity=normal"
    printf ' %q' "$@"
    printf '\n'
} > "$state/cmd"

accel=(-machine accel=tcg)
if [ -w /dev/kvm ]; then
    accel=(-enable-kvm -cpu host)
else
    echo "warning: /dev/kvm is not writable; falling back to (slow) emulation" >&2
fi

# Kernel arguments the kernel doesn't recognize as its own become environment
# variables of init, which is how the guest learns where the checkout is.
#
# The guest mounts /proc, /sys, /dev, tmpfs and the checkout over directories of the
# 9p root, and those mounts must stick. So the root share uses 9p's default cache
# mode: with cache=loose the client revalidates directory entries, and an entry that
# fails revalidation is dropped together with whatever is mounted on it. And it
# remaps inode numbers (multidevs=remap): host /proc, /sys, /dev and /run are other
# filesystems inside the same export, whose colliding ids would otherwise make
# entries look changed. The first 5.4 boot lost its /proc mount to exactly this.
append="console=ttyS0 panic=-1 ro NBPF_ROOT=$root"
memory="${QEMU_MEMORY:-4G}"
if [ -z "${QEMU_INITRD:-}" ]; then
    append+=" root=/dev/root rootfstype=9p rootflags=trans=virtio,version=9p2000.L,msize=262144"
    append+=" init=$root/eng/qemu-init.sh"
    boot=()
    shares=(
        -fsdev local,id=hostroot,path=/,security_model=none,readonly=on,multidevs=remap
        -device virtio-9p-pci,fsdev=hostroot,mount_tag=/dev/root
        -fsdev local,id=checkout,path="$root",security_model=none,multidevs=remap
        -device virtio-9p-pci,fsdev=checkout,mount_tag=nbpf)
    console=(cat)
else
    # NBPF_SHARE tells eng/qemu-init.sh how to mount the checkout, and NBPF_DMESG to save the kernel log, which
    # the larger buffer keeps all of, with nothing dropped of what a process writes to it (the names of the tests).
    append+=" NBPF_SHARE=virtiofs NBPF_DMESG=1 log_buf_len=16M printk.devkmsg=on"
    if [ -n "${QEMU_MODULES:-}" ]; then append+=" NBPF_MODULES=$(cd "$QEMU_MODULES" && pwd)"; fi
    boot=(-initrd "$QEMU_INITRD")

    # A virtiofsd for each share, which ends when QEMU disconnects from it. Its memory has to be shared with
    # QEMU. The sockets are in a directory of their own: a socket's path has to be short.
    sockets="$(mktemp -d)"
    # The brackets keep pkill from matching the sudo that runs it.
    trap 'sudo pkill -f "socket-path=$sockets[/]" || true; sudo rm -rf "$sockets"' EXIT
    shares=(-object "memory-backend-memfd,id=mem,size=$memory,share=on" -numa node,memdev=mem)
    for share in root:/ "nbpf:$root"; do
        tag="${share%%:*}"
        sudo "${VIRTIOFSD:-/usr/libexec/virtiofsd}" --socket-path="$sockets/$tag" --shared-dir="${share#*:}" \
            --sandbox=none --cache=auto &
        for _ in $(seq 100); do
            [ -S "$sockets/$tag" ] && break
            sleep 0.1
        done
        sudo chmod 666 "$sockets/$tag"
        shares+=(-chardev "socket,id=$tag,path=$sockets/$tag" -device "vhost-user-fs-pci,chardev=$tag,tag=$tag")
    done
    sudo chmod 755 "$sockets"
    console=(tee "$state/console.log")
fi

# QEMU gets a pipe of its own for its console: -nographic makes the descriptors it is given non-blocking and can leave
# them so, and `cat` (or `tee`) below then fails part way through a long log ("Resource temporarily unavailable"), which under
# `set -e` ends the script before it reads the tests' result.
status=0
timeout "${QEMU_TIMEOUT:-1800}" qemu-system-x86_64 "${accel[@]}" \
    -m "$memory" -smp "$(nproc)" \
    -nographic -no-reboot \
    -kernel "$kernel" "${boot[@]}" -append "$append" \
    "${shares[@]}" \
    < /dev/null 2>&1 | "${console[@]}" || status=$?

# The test output, which the guest writes to a file rather than the slow serial
# console (see eng/qemu-init.sh).
if [ -f "$state/output.log" ]; then
    echo "=== test output from the guest ($state/output.log) ==="
    cat "$state/output.log"
fi

if [ ! -f "$state/exit" ]; then
    echo "error: the guest never reported an exit code (QEMU exited with $status)" >&2
    exit 1
fi
exit "$(cat "$state/exit")"
