#!/usr/bin/env bash
# One run of a test project on the stock RHEL 8 kernel eng/rhel8-kernel.sh fetched, with the tests' release-number
# gates and checks off (the kernel says 4.18 and has much of a newer BPF subsystem; the gates that probe the kernel stay). Its
# TRX file, test output, console log and kernel log are kept as artifacts/rhel8/results/<name>.*. Each test's start
# and end are written to the kernel log, which says what was running when the kernel said something.
#
#   eng/rhel8-test.sh <name> <test project built with -c Release, or its built DLL> [extra dotnet test args...]
#
# Exits 0 whatever the tests said, and also when the guest did not get to the end: eng/rhel8-report.cs tells those
# apart from what was left behind.
set -euo pipefail
cd "$(dirname "$0")/.."

name="${1:?usage: eng/rhel8-test.sh <name> <test project> [dotnet test args...]}"
project="${2:?usage: eng/rhel8-test.sh <name> <test project> [dotnet test args...]}"
shift 2

results=artifacts/rhel8/results
mkdir -p "$results"

# A test that hangs would take the whole run with it: after 10 minutes without a test ending, the run is aborted and
# the log says which one it was.
status=0
NBPF_IGNORE_KERNEL_RELEASE=1 NBPF_LOG_TESTS_TO_KMSG=1 TEST_PROJECT="$project" QEMU_TIMEOUT="${QEMU_TIMEOUT:-2700}" \
    QEMU_INITRD=artifacts/rhel8/initramfs.cpio.gz QEMU_MODULES=artifacts/rhel8/modules/lib/modules \
    ./eng/qemu-test.sh artifacts/rhel8/vmlinuz \
    -l "trx;LogFileName=$name.trx" --results-directory "$PWD/$results" \
    --blame-hang-timeout 10m --blame-hang-dump-type none "$@" || status=$?

for log in output console dmesg; do
    if [ -f "artifacts/qemu/$log.log" ]; then cp "artifacts/qemu/$log.log" "$results/$name.$log.log"; fi
done
echo "eng/qemu-test.sh exited with $status"
