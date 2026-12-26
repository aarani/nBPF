#!/bin/sh
# PID 1 of the eng/qemu-test.sh guest. The root filesystem is the host's, read-only
# over 9p, or over virtiofs where an initramfs mounted it (eng/qemu-initramfs-init.sh);
# nothing else is mounted yet but perhaps /dev, and nothing else runs. Mount what the tests need,
# run the command eng/qemu-test.sh left in artifacts/qemu/, record its exit code
# there, and power off. The kernel hands us NBPF_ROOT (the checkout's path) through
# its command line.

export PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin

mount -t proc proc /proc
mount -t sysfs sysfs /sys
# The kernel may already have mounted devtmpfs (CONFIG_DEVTMPFS_MOUNT).
grep -q '^devtmpfs /dev ' /proc/mounts || mount -t devtmpfs devtmpfs /dev
mkdir -p /dev/pts /dev/shm
mount -t devpts devpts /dev/pts
mount -t tmpfs tmpfs /dev/shm
mount -t tmpfs tmpfs /tmp
mount -t tmpfs tmpfs /run

# tracefs, for the tracepoint ids the tracepoint attach tests read. 5.4 has the
# /sys/kernel/tracing mount point; nothing mounts it for us.
mount -t tracefs nodev /sys/kernel/tracing

# securityfs, which says which LSMs are active: LSM programs run only where "bpf" is one.
mount -t securityfs securityfs /sys/kernel/security

# cgroup v2, for the cgroup attach tests: they make a child cgroup to attach to.
mount -t cgroup2 none /sys/fs/cgroup

# bpffs, for the pinning tests.
mount -t bpf bpf /sys/fs/bpf

# The writable checkout, over the read-only copy the root share shows at that path.
if [ "${NBPF_SHARE:-9p}" = virtiofs ]; then
    mount -t virtiofs nbpf "$NBPF_ROOT"
else
    mount -t 9p -o trans=virtio,version=9p2000.L,msize=262144 nbpf "$NBPF_ROOT"
fi

# The modules of a kernel that has its drivers as modules, where the kernel's own modprobe looks for them:
# it loads each as something first asks for it (a veth link, a tc classifier).
if [ -n "${NBPF_MODULES:-}" ]; then
    mount --bind "$NBPF_MODULES" /lib/modules
fi

# Mounts over 9p directories can silently vanish (see eng/qemu-test.sh); without
# /proc nothing else works, so say so plainly instead of failing obscurely later.
if [ ! -e /proc/self/mounts ] || [ ! -w "$NBPF_ROOT/artifacts" ]; then
    echo "nbpf guest: error: the /proc or checkout mount did not stick" >&2
fi

# Loopback: `dotnet test` talks to its testhost process over a localhost TCP socket,
# and with lo down it waits out its connection timeout and fails without running a
# test. Nothing else in the guest is networked.
ip link set lo up

state="$NBPF_ROOT/artifacts/qemu"
echo "nbpf guest: kernel $(uname -r)"

. "$state/env"
export HOME=/tmp/home DOTNET_CLI_HOME=/tmp/home TMPDIR=/tmp
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
mkdir -p "$HOME"

# IMA measures what is executed from tmpfs (TMPDIR, where the tests write their scripts), so that an LSM program has a digest of one to ask for. A kernel
# may take only one policy, for as long as it runs, which is why only this throwaway VM is given one. The variable tells the test to insist on it.
if [ -e /sys/kernel/security/ima/policy ]; then
    echo 'measure func=BPRM_CHECK fsmagic=0x01021994' > /sys/kernel/security/ima/policy
    export NBPF_IMA_MEASURES_TMPFS=1
fi

# The output goes to a file in the checkout, which eng/qemu-test.sh prints after QEMU
# exits (or times out: the share is written through, so a hung run still shows what
# it got to). Not to the serial console: it drains slowly, and output still
# buffered when the VM powers off is lost. That's how a passing 5.4 run once showed
# nothing past dotnet test's first line.
echo "nbpf guest: running the tests; output follows once the VM exits"
sh "$state/cmd" > "$state/output.log" 2>&1
echo $? > "$state/exit"
if [ -n "${NBPF_DMESG:-}" ]; then dmesg > "$state/dmesg.log"; fi
sync

# Power off; if sysrq is unavailable, exiting PID 1 panics the kernel, and with
# panic=-1 and QEMU's -no-reboot that ends the VM too.
echo o > /proc/sysrq-trigger
sleep 10
