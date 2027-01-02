#!/bin/sh
# PID 1 of the guest `dotnet nbpf` boots. The root filesystem is the initramfs the tool wrote: the files of a .NET runtime image and of what is to be run. Nothing is
# mounted yet and nothing else runs. Mount what a program and its tests need, then hand over to the guest half of the tool, which runs the job, sends the results to
# the host and powers the machine off.
export PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin

mount -t proc proc /proc
mount -t sysfs sysfs /sys
mount -t devtmpfs devtmpfs /dev
mkdir -p /dev/pts /dev/shm
mount -t devpts devpts /dev/pts
mount -t tmpfs tmpfs /dev/shm
# tmpfs over /tmp and /run, unless what is to be run is under them, which a mount would hide. /tmp is everyone's either way: unpacking what is under it made
# it root's alone.
for directory in /tmp /run; do
    [ -n "$(ls -A "$directory" 2>/dev/null)" ] || mount -t tmpfs tmpfs "$directory"
done
chmod 1777 /tmp
# tracefs, for tracepoint ids (5.4 has the mount point and mounts nothing there itself); securityfs, which says which LSMs are active; cgroup v2, for cgroup
# programs; bpffs, for pinning.
mount -t tracefs nodev /sys/kernel/tracing
mount -t securityfs securityfs /sys/kernel/security
mount -t cgroup2 none /sys/fs/cgroup
mount -t bpf bpf /sys/fs/bpf

dotnet /nbpf/tool/dotnet-nbpf.dll guest /nbpf/job.json
# The agent powers the machine off. Reaching this line means it could not, and leaving PID 1 panics the kernel, which ends the machine too (panic=-1, -no-reboot).
echo "nbpf guest: the agent ended with status $?"
