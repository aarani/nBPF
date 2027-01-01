#!/usr/bin/env bash
# Builds a Linux kernel with everything the nBPF test suite needs (tracepoint/kprobe
# programs, the BPF JIT, /sys/kernel/btf/vmlinux, AF_XDP, tc BPF), in one of two
# flavors (KERNEL_FLAVOR):
#
#   container (default)  arm64, for Apple's `container` (`container run -k`, see
#                        eng/container-runtime.sh). Apple's default (Kata) kernel has
#                        none of the above beyond BPF_SYSCALL.
#     config = eng/kernel/kata-<ver>.config  Apple's default kernel config, verbatim
#                                            (it boots: virtio, vsock, virtiofs built
#                                            in, no modules, no initramfs needed)
#
#   qemu                 x86_64 or arm64 (KERNEL_ARCH), for `dotnet nbpf`
#                        (src/Nbpf.Tool), which boots it in QEMU: the Live kernels
#                        workflow does, and CI publishes these kernels for the tool.
#     config, x86_64 = the kernel's x86_64 defconfig + its own KVM guest config
#                      + eng/kernel/qemu-x86.config    what the tool's guest needs
#     config, arm64  = eng/kernel/kata-<ver>.config    as the container flavor's
#                      + eng/kernel/qemu-arm64.config  what the tool's guest needs
#     and, either architecture, eng/kernel/qemu-net.config  the networking a test sets up with the
#                      guest's ip, tc, nft and iptables (before 5.17, qemu-net-pre-5.17.config too)
#
#   either + eng/kernel/nbpf.config          the BPF/tracing options on top
#          + eng/kernel/nbpf-since-<x.y>.config  the options that exist from x.y on
#          + eng/kernel/nbpf-<arch>-since-<x.y>.config  those one architecture has from
#                                            x.y on (fprobe: x86_64 5.18, arm64 6.14)
#          + eng/kernel/nbpf-pre-6.10.config for kernels before 6.10 only: module
#                                            support, which BPF_JIT and KPROBES
#                                            depend on there
#
# Every option in the fragments is checked against the final .config, so an option
# that `make olddefconfig` drops for an unmet dependency fails the build instead of
# producing a kernel that quietly lacks it.
#
# The x86_64 qemu flavor also builds, for 6.1 and newer, the module the module BTF tests load (eng/kernel/testmod), against the kernel it built.
#
# Output, in OUT_DIR (default artifacts/kernel/, git-ignored):
#   vmlinux-<ver>-nbpf   container: uncompressed arm64 Image (named like Apple's own)
#   bzImage-<ver>-nbpf   qemu, x86_64
#   Image-<ver>-nbpf     qemu, arm64: uncompressed Image
#   nbpf_testmod-<ver>-nbpf.ko   qemu, x86_64, 6.1 and newer: the tests' module
#   config-<ver>-nbpf    the final .config
#   SHA256SUMS
#
# Then: CONTAINER_KERNEL=artifacts/kernel/vmlinux-<ver>-nbpf eng/test-linux.sh
#   or: dotnet run --project src/Nbpf.Tool -- test <project> --kernel-dir artifacts/kernel --kernels <ver>
#
# The build runs in CI, on a native runner for the flavor's architecture
# (.github/workflows/container-kernel.yml, .github/workflows/live-kernels.yml); it
# needs a few GB of RAM. It runs in a Debian container via eng/container-runtime.sh
# and needs network access.
#
#   KERNEL_FLAVOR=container|qemu  see above (default container)
#   KERNEL_ARCH=x86_64|arm64  the qemu flavor's architecture (default x86_64)
#   KERNEL_VERSION=<x.y.z>  kernel to build (default below); each version needs a
#                           line, with its pinned sha256, in eng/kernel/versions.tsv
#   CONFIG_ONLY=1           stop after producing and checking the .config (cheap:
#                           no compile, a good first check after editing the fragment)
#   OUT_DIR=<dir>           where outputs go
#   DOWNLOAD_CACHE=<dir>    reuse (and fill) a directory of kernel tarballs
#   KERNEL_BUILD_CPUS / KERNEL_BUILD_MEMORY   VM size under Apple's `container`
#                           (default: all host CPUs, 4G)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source "$root/eng/container-runtime.sh"

kernel_version="${KERNEL_VERSION:-6.18.64}"
flavor="${KERNEL_FLAVOR:-container}"

# version -> sha256, builder image, base config and extra fragments, from
# eng/kernel/versions.tsv (which says what each column means and why old kernels
# need old toolchains).
tarball_sha256="" builder_image="" base_config="" extra_fragments=""
while read -r v sha image base frag _; do
    case "$v" in ''|'#'*) continue ;; esac
    if [ "$v" = "$kernel_version" ]; then
        tarball_sha256=$sha builder_image=$image base_config=$base
        [ "$frag" = "-" ] || extra_fragments="${frag//,/ }"  # space-separated, merged after nbpf.config
        break
    fi
done < "$root/eng/kernel/versions.tsv"
if [ -z "$tarball_sha256" ]; then
    echo "error: no pinned sha256/base config for kernel $kernel_version; add it to eng/kernel/versions.tsv" >&2
    exit 1
fi

case "$flavor" in
    container) kernel_arch=arm64 ;;
    qemu) kernel_arch="${KERNEL_ARCH:-x86_64}" ;;
    *)
        echo "error: KERNEL_FLAVOR must be container or qemu, not '$flavor'" >&2
        exit 1
        ;;
esac

# Options that exist only from some release on are in eng/kernel/nbpf-since-<version>.config,
# merged for that version and every newer one.
# An option whose first release depends on the architecture is in
# eng/kernel/nbpf-<arch>-since-<version>.config instead, merged for that architecture only.
for since_fragment in "$root"/eng/kernel/nbpf-since-*.config "$root"/eng/kernel/nbpf-"$kernel_arch"-since-*.config; do
    [ -e "$since_fragment" ] || continue  # no fragment of this architecture: the pattern itself
    since="${since_fragment##*-since-}"
    since="${since%.config}"
    if [ "$(printf '%s\n' "$since" "$kernel_version" | sort -V | head -n1)" = "$since" ]; then
        extra_fragments="$extra_fragments ${since_fragment##*/}"
    fi
done

testmod=""
case "$flavor/$kernel_arch" in
    container/arm64)
        arch=aarch64 image=arch/arm64/boot/Image make_target=Image out_name=vmlinux
        ;;
    qemu/x86_64)
        # The kernel's own defaults plus its KVM guest config (`make kvmconfig`
        # before 5.10, `make kvm_guest.config` after) instead of a checked-in base.
        base_config=@x86-defconfig-kvm
        # How DWARF is asked for changed in 5.18 (see the two qemu-x86-dwarf-*.config fragments).
        if [ "$(printf '%s\n' 5.18 "$kernel_version" | sort -V | head -n1)" = 5.18 ]; then
            dwarf=qemu-x86-dwarf-choice.config
        else
            dwarf=qemu-x86-dwarf-plain.config
        fi
        extra_fragments="$extra_fragments qemu-x86.config $dwarf"
        # The tests' module (eng/kernel/testmod) is built for the kernels that take what it registers.
        if [ "$(printf '%s\n' 6.1 "$kernel_version" | sort -V | head -n1)" = 6.1 ]; then testmod=1; fi
        arch=x86_64 image=arch/x86/boot/bzImage make_target=bzImage out_name=bzImage
        ;;
    qemu/arm64)
        # The base config of versions.tsv, which has debug info and boots on a virtual machine.
        extra_fragments="$extra_fragments qemu-arm64.config"
        arch=aarch64 image=arch/arm64/boot/Image make_target=Image out_name=Image
        ;;
    *)
        echo "error: KERNEL_ARCH must be x86_64 or arm64, not '$kernel_arch'" >&2
        exit 1
        ;;
esac

# The networking the tool's guest sets up with its commands; nf_tables' counter was an option of its own before 5.17.
if [ "$flavor" = qemu ]; then
    extra_fragments="$extra_fragments qemu-net.config"
    if [ "$(printf '%s\n' 5.17 "$kernel_version" | sort -V | head -n1)" != 5.17 ]; then
        extra_fragments="$extra_fragments qemu-net-pre-5.17.config"
    fi
fi

out_dir="${OUT_DIR:-$root/artifacts/kernel}"
mkdir -p "$out_dir"
mounts=(-v "$root":/src:ro -v "$(cd "$out_dir" && pwd)":/out)
if [ -n "${DOWNLOAD_CACHE:-}" ]; then
    mkdir -p "$DOWNLOAD_CACHE"
    mounts+=(-v "$(cd "$DOWNLOAD_CACHE" && pwd)":/cache)
fi

resources=()
if [ "$CONTAINER_RUNTIME" = container ]; then
    # Apple's `container` gives each VM 1 GiB by default; linking a vmlinux with full
    # debug info (needed for BTF) takes more.
    resources=(-c "${KERNEL_BUILD_CPUS:-$(sysctl -n hw.ncpu)}" -m "${KERNEL_BUILD_MEMORY:-4G}")
fi

exec "$CONTAINER_RUNTIME" run --rm -i ${resources[@]+"${resources[@]}"} "${mounts[@]}" \
    -e KV="$kernel_version" -e SHA="$tarball_sha256" -e BASE="$base_config" \
    -e EXTRA_FRAGMENTS="$extra_fragments" \
    -e ARCH_EXPECTED="$arch" -e IMAGE="$image" -e MAKE_TARGET="$make_target" \
    -e OUT_NAME="$out_name" \
    -e CONFIG_ONLY="${CONFIG_ONLY:-}" \
    -e TESTMOD="$testmod" \
    "$builder_image" bash -s <<'EOF'
set -euo pipefail

if [ "$(uname -m)" != "$ARCH_EXPECTED" ]; then
    echo "error: this flavor builds a $ARCH_EXPECTED kernel natively; the container is $(uname -m)" >&2
    exit 1
fi

# dwarves = pahole, which DEBUG_INFO_BTF needs both at configure and link time.
install_toolchain() {
    apt-get update -qq >/dev/null &&
    DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends \
        bc bison build-essential ca-certificates cpio curl dwarves flex kmod libelf-dev \
        libssl-dev python3 xz-utils >/dev/null
}
if ! install_toolchain; then
    # Old builder images (bullseye for 5.4) outlive their release's support, and
    # the release moves to archive.debian.org. In between, deb.debian.org kept
    # listing bullseye-security updates whose files were already gone (404). The
    # security suite can't simply be dropped: the image itself ships packages from
    # it, so the point-release -dev packages that must match them exactly wouldn't
    # install. So point every source, security included, at the archive. Its Release
    # files are past their Valid-Until, so don't check that. Only the one-line
    # sources.list format is edited; deb822 images (trixie and later) are current
    # and never get here.
    echo "apt install failed; retrying via archive.debian.org" >&2
    sed -i -e 's|deb.debian.org|archive.debian.org|g' \
           -e 's|security.debian.org|archive.debian.org|g' /etc/apt/sources.list
    echo 'Acquire::Check-Valid-Until "false";' > /etc/apt/apt.conf.d/99archive
    install_toolchain
fi

tarball="linux-$KV.tar.xz"
mkdir -p /build && cd /build
if [ -f "/cache/$tarball" ]; then
    cp "/cache/$tarball" .
else
    curl -fsSL --retry 3 -o "$tarball" "https://cdn.kernel.org/pub/linux/kernel/v${KV%%.*}.x/$tarball"
fi
echo "$SHA  $tarball" | sha256sum -c --quiet
if [ -d /cache ] && [ ! -f "/cache/$tarball" ]; then cp "$tarball" /cache/; fi
tar -xJf "$tarball"
cd "linux-$KV"

fragments=(/src/eng/kernel/nbpf.config)
for extra in $EXTRA_FRAGMENTS; do fragments+=("/src/eng/kernel/$extra"); done
if [ "$BASE" = @x86-defconfig-kvm ]; then
    make -s defconfig
    make -s kvm_guest.config 2>/dev/null || make -s kvmconfig
    base=.config
else
    base="/src/eng/kernel/$BASE"
fi
scripts/kconfig/merge_config.sh -m "$base" "${fragments[@]}" >/dev/null
make -s olddefconfig

missing=0
while IFS= read -r line; do
    if ! grep -qxF -- "$line" .config; then
        name="${line%%=*}"
        echo "error: $line did not survive olddefconfig; final .config has: $(grep -E "^(# )?$name[= ]" .config || echo '(absent)')" >&2
        missing=1
    fi
done < <(grep -hE '^CONFIG_' "${fragments[@]}")
[ "$missing" = 0 ] || exit 1

suffix="$KV-nbpf"
cp .config "/out/config-$suffix"
if [ -n "$CONFIG_ONLY" ]; then
    echo "config OK: /out/config-$suffix"
    exit 0
fi

make -s -j"$(nproc)" "$MAKE_TARGET"
cp "$IMAGE" "/out/$OUT_NAME-$suffix"
outputs=("$OUT_NAME-$suffix" "config-$suffix")
if [ -n "$TESTMOD" ]; then
    # `make modules` first, for Module.symvers, which a module built outside the tree is linked against.
    make -s -j"$(nproc)" modules
    cp -r /src/eng/kernel/testmod /build/testmod
    make -s -j"$(nproc)" M=/build/testmod modules
    # Without its BTF, made from the kernel's, the loader would find nothing in it, and the build only warns.
    objdump -h /build/testmod/nbpf_testmod.ko | grep -qF ' .BTF ' || { echo "error: nbpf_testmod.ko has no BTF" >&2; exit 1; }
    cp /build/testmod/nbpf_testmod.ko "/out/nbpf_testmod-$suffix.ko"
    outputs+=("nbpf_testmod-$suffix.ko")
fi
cd /out
sha256sum "${outputs[@]}" > SHA256SUMS
cat SHA256SUMS
EOF
