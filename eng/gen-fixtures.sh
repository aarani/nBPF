#!/usr/bin/env bash
# Regenerates the checked-in test fixtures from their C sources.
#
# Fixtures are committed so the test suites run anywhere, including hosts without clang.
# Rerun this only when a sample.bpf.c changes, and commit the result.
#
#   tests/Nbpf.Btf.Tests/Fixtures/sample.btf          just the .BTF section
#   tests/Nbpf.Btf.Tests/Fixtures/elf-sample.btf      .BTF of the ELF sample (companion of the pair below)
#   tests/Nbpf.Btf.Tests/Fixtures/elf-sample.btf.ext  .BTF.ext of the ELF sample (string offsets point into elf-sample.btf)
#   tests/Nbpf.Elf.Tests/Fixtures/sample.bpf.o        the whole relocatable object
#   tests/Nbpf.Elf.Tests/Fixtures/xdp-drop.bpf.o      XDP program for the XDP tests
#   tests/Nbpf.Elf.Tests/Fixtures/tracepoint-count.bpf.o  tracepoint program for the attach tests
#   tests/Nbpf.Elf.Tests/Fixtures/kprobe-count.bpf.o      kprobe programs for the attach tests
#   tests/Nbpf.Elf.Tests/Fixtures/cgroup-drop.bpf.o       cgroup_skb programs for the attach tests
#   tests/Nbpf.Elf.Tests/Fixtures/cgroup-hooks.bpf.o      the other cgroup programs (sock, sock_addr, dev, sysctl)
#   tests/Nbpf.Elf.Tests/Fixtures/tc-drop.bpf.o           tc programs for the attach tests
#   tests/Nbpf.Elf.Tests/Fixtures/fentry-count.bpf.o      fentry/fexit programs for the attach tests
#   tests/Nbpf.Elf.Tests/Fixtures/uprobe-count.bpf.o      uprobe programs for the attach tests
#   tests/Nbpf.Elf.Tests/Fixtures/multi-probe.bpf.o       kprobe.multi and uprobe.multi programs
#   tests/Nbpf.Elf.Tests/Fixtures/multi-cookie.bpf.o      the same with attach cookies
#   tests/Nbpf.Elf.Tests/Fixtures/usdt.bpf.o              USDT programs, against the system's usdt.bpf.h (libbpf 1.6 or older)
#   tests/Nbpf.Elf.Tests/Fixtures/usdt-1.7.bpf.o          the same against the usdt.bpf.h of libbpf 1.7
#   tests/Nbpf.Elf.Tests/Fixtures/usdt-target.so          the user-space library with USDT probes they attach to
#   tests/Nbpf.Elf.Tests/Fixtures/xdp-frags.bpf.o         a multi-buffer XDP program
#   tests/Nbpf.Elf.Tests/Fixtures/cgroup-newer.bpf.o      cgroup programs of the hooks newer than 5.4
#   tests/Nbpf.Elf.Tests/Fixtures/cgroup-sockopt.bpf.o    cgroup_sockopt programs
#   tests/Nbpf.Elf.Tests/Fixtures/test-run*.bpf.o         programs Nbpf.Testing's test runs are tested with, by the kernel each object needs
#   tests/Nbpf.Elf.Tests/Fixtures/cgroup-unix.bpf.o       cgroup programs of the unix socket hooks
#   tests/Nbpf.Elf.Tests/Fixtures/pinning.bpf.o           a map pinned by name, for the pinning tests
#   tests/Nbpf.Elf.Tests/Fixtures/refused*.bpf.o          programs every kernel refuses, for what the loader says of a refusal: one no rule has advice for, and two that rules do
#   tests/Nbpf.Elf.Tests/Fixtures/struct-ops.bpf.o        a TCP congestion control, for the struct_ops tests
#   tests/Nbpf.Elf.Tests/Fixtures/iter-walk.bpf.o         cgroup and task iterators, for the iterator options tests
#   tests/Nbpf.Elf.Tests/Fixtures/replace-target.bpf.o    XDP and tc programs with global functions to replace and trace
#   tests/Nbpf.Elf.Tests/Fixtures/on-program.bpf.o        freplace, fentry and fexit programs on those functions
#   tests/Nbpf.Elf.Tests/Fixtures/extern.bpf.o            __kconfig, __ksym and kfunc externs
#   tests/Nbpf.Elf.Tests/Fixtures/module-conntrack.bpf.o  kfuncs, fentry, fexit and CO-RE in a module (nf_conntrack)
#   tests/Nbpf.Elf.Tests/Fixtures/module-testmod.bpf.o, module-struct-ops.bpf.o  the same, and struct_ops, in the tests' module (eng/kernel/testmod)
#   tests/Nbpf.Elf.Tests/Fixtures/net-attach.bpf.o, lwt*.bpf.o  programs attached to sockmaps, sockets, the flow dissector and routes
#   tests/Nbpf.Elf.Tests/Fixtures/subprog-calls.bpf.o     subprograms and globals, for the BTF tests
#   tests/Nbpf.Elf.Tests/Fixtures/global-sections.bpf.o   globals in sections of their own, and string literals
#   tests/Nbpf.Elf.Tests/Fixtures/maps*.bpf.o, arena.bpf.o   the map types, by the kernel each object needs
#   tests/Nbpf.Elf.Tests/Fixtures/core-sample.bpf.o   object carrying CO-RE relocations
#   tests/Nbpf.Btf.Tests/Fixtures/core-sample.btf     .BTF of the CO-RE sample
#   tests/Nbpf.Btf.Tests/Fixtures/core-sample.btf.ext .BTF.ext of the CO-RE sample
#   tests/Nbpf.Elf.Tests/Fixtures/core-kernels.bpf.o   CO-RE object for the cross-kernel tests
#   tests/Nbpf.Btf.Tests/Fixtures/core-kernels.btf     .BTF of the cross-kernel object
#   tests/Nbpf.Btf.Tests/Fixtures/core-kernels.btf.ext .BTF.ext of the cross-kernel object
#   tests/Nbpf.Elf.Tests/Fixtures/core-relos.bpf.o     the other CO-RE relocation kinds and instruction forms, for the differential oracle
#
# The minimized 5.4/6.8 kernel BTF those cross-kernel tests resolve against is derived
# from core-kernels.bpf.o, so after changing core-kernels.bpf.c also rerun
# eng/gen-kernel-btf.sh.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

clang="${CLANG:-clang}"
objcopy="${LLVM_OBJCOPY:-llvm-objcopy}"

for tool in "$clang" "$objcopy"; do
    command -v "$tool" >/dev/null || {
        echo "error: $tool not found (set CLANG / LLVM_OBJCOPY to override)" >&2
        exit 1
    }
done

"$clang" --print-targets | grep -q '^ *bpf ' || {
    echo "error: $clang has no BPF target" >&2
    exit 1
}

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

# -g is mandatory: no debug info means no BTF section at all.
compile() {
    "$clang" -target bpf -O2 -g "${@:3}" -c "$1" -o "$2"
}

# The BTF fixture keeps only the .BTF section, so those tests need no ELF reader.
btf_src="$root/tests/Nbpf.Btf.Tests/Fixtures/sample.bpf.c"
compile "$btf_src" "$tmp/btf-sample.o"
"$objcopy" --dump-section .BTF="$root/tests/Nbpf.Btf.Tests/Fixtures/sample.btf" "$tmp/btf-sample.o"

# The ELF fixture is the whole object, relocations and all.
elf_src="$root/tests/Nbpf.Elf.Tests/Fixtures/sample.bpf.c"
compile "$elf_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/sample.bpf.o"

# The .BTF.ext fixture must come with the .BTF from the *same* object — all of its
# string offsets point into that section's string table.
"$objcopy" --dump-section .BTF="$root/tests/Nbpf.Btf.Tests/Fixtures/elf-sample.btf" \
           --dump-section .BTF.ext="$root/tests/Nbpf.Btf.Tests/Fixtures/elf-sample.btf.ext" \
           "$root/tests/Nbpf.Elf.Tests/Fixtures/sample.bpf.o"

# The externs fixture: kfuncs need ISA v3 kernels anyway.
compile "$root/tests/Nbpf.Elf.Tests/Fixtures/extern.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/extern.bpf.o" -mcpu=v3 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.

# The module BTF fixtures, likewise.
for name in module-conntrack module-testmod module-struct-ops; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v3 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.
done

# The CO-RE fixture: an object whose .BTF.ext actually carries core_relo records, for
# the resolver fixture tests and the end-to-end CO-RE load in the container tests.
core_src="$root/tests/Nbpf.Elf.Tests/Fixtures/core-sample.bpf.c"
compile "$core_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/core-sample.bpf.o"
"$objcopy" --dump-section .BTF="$root/tests/Nbpf.Btf.Tests/Fixtures/core-sample.btf" \
           --dump-section .BTF.ext="$root/tests/Nbpf.Btf.Tests/Fixtures/core-sample.btf.ext" \
           "$root/tests/Nbpf.Elf.Tests/Fixtures/core-sample.bpf.o"

# The XDP fixture, it needs to be compiled with -mcpu=v2 to avoid v3's atomic_fetch_add which needs
# 5.12+ kernel to load.
xdp_src="$root/tests/Nbpf.Elf.Tests/Fixtures/xdp-drop.bpf.c"
compile "$xdp_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/xdp-drop.bpf.o" -mcpu=v2

# The tracepoint fixture, -mcpu=v2 for the same reason: it must load on 5.4.
tp_src="$root/tests/Nbpf.Elf.Tests/Fixtures/tracepoint-count.bpf.c"
compile "$tp_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/tracepoint-count.bpf.o" -mcpu=v2

# The kprobe fixture, likewise.
kp_src="$root/tests/Nbpf.Elf.Tests/Fixtures/kprobe-count.bpf.c"
compile "$kp_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/kprobe-count.bpf.o" -mcpu=v2

# The cgroup fixture, likewise.
cg_src="$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-drop.bpf.c"
compile "$cg_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-drop.bpf.o" -mcpu=v2
cg_hooks_src="$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-hooks.bpf.c"
compile "$cg_hooks_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-hooks.bpf.o" -mcpu=v2

# The tc fixture, likewise.
tc_src="$root/tests/Nbpf.Elf.Tests/Fixtures/tc-drop.bpf.c"
compile "$tc_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/tc-drop.bpf.o" -mcpu=v2

# The fentry/fexit fixture, likewise.
fentry_src="$root/tests/Nbpf.Elf.Tests/Fixtures/fentry-count.bpf.c"
compile "$fentry_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/fentry-count.bpf.o" -mcpu=v2

# The struct_ops fixture, likewise.
struct_ops_src="$root/tests/Nbpf.Elf.Tests/Fixtures/struct-ops.bpf.c"
compile "$struct_ops_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/struct-ops.bpf.o" -mcpu=v2

# The iterator fixture, likewise.
compile "$root/tests/Nbpf.Elf.Tests/Fixtures/iter-walk.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/iter-walk.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.

# The programs on programs, and the programs they are on, likewise.
for name in replace-target on-program; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.
done

# The uprobe fixture, likewise.
uprobe_src="$root/tests/Nbpf.Elf.Tests/Fixtures/uprobe-count.bpf.c"
compile "$uprobe_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/uprobe-count.bpf.o" -mcpu=v2

# The pinning fixture, likewise.
pin_src="$root/tests/Nbpf.Elf.Tests/Fixtures/pinning.bpf.c"
compile "$pin_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/pinning.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.

# The multi-probe and multi-buffer XDP fixtures, likewise.
for name in multi-probe multi-cookie xdp-frags; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v2
done

# The cgroup hooks newer than 5.4 and sockopt, and the unix socket ones (6.7) apart: a kernel without a hook does not load its program.
for name in cgroup-newer cgroup-sockopt cgroup-unix; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v2
done

# The programs the test runs of Nbpf.Testing are tested with, likewise, apart by the kernel each needs.
for name in test-run test-run-sk-lookup test-run-netfilter test-run-modify-return test-run-struct-ops; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.
done

# The network attach fixtures, likewise: sockmaps, sockets and the flow dissector; lightweight tunnels; and SRv6, which not every kernel takes.
for name in net-attach lwt lwt-seg6local; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.
done

# The USDT fixtures: a BPF object built against libbpf's usdt.bpf.h (needs libbpf-dev, 1.6 or older: this is the fixture of the older layout),
# and the user-space library it probes (x86_64 only, so it is rebuilt only on such a machine).
compile "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt.bpf.o" -mcpu=v2 -D__TARGET_ARCH_x86 \
    -I/usr/include/x86_64-linux-gnu -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.
# The same programs against the usdt.bpf.h of libbpf 1.7, which lays struct __bpf_usdt_spec out differently and reads indexed arguments. Only
# that header is libbpf 1.7's, fetched at its pinned hash (1.8's is the same file); what it includes is the system's.
usdt17_sha256=c88a507912c9ea1dcc793be4d63e627f51ffa877e3521969860dc0665d93fb73
mkdir -p "$tmp/libbpf-1.7/bpf"
curl --fail --silent --show-error --location --retry 3 --max-time 60 -o "$tmp/libbpf-1.7/bpf/usdt.bpf.h" \
    https://raw.githubusercontent.com/libbpf/libbpf/v1.7.0/src/usdt.bpf.h
echo "$usdt17_sha256  $tmp/libbpf-1.7/bpf/usdt.bpf.h" | sha256sum -c --quiet - || {
    echo "error: usdt.bpf.h is not the libbpf v1.7.0 header pinned in eng/gen-fixtures.sh" >&2
    exit 1
}
compile "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt-1.7.bpf.o" -mcpu=v2 -D__TARGET_ARCH_x86 \
    -I"$tmp/libbpf-1.7" -idirafter /usr/include/bpf -I/usr/include/x86_64-linux-gnu \
    -fdebug-prefix-map="$tmp/"= -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.
if [ "$(uname -m)" = x86_64 ]; then
    "$clang" -O2 -fPIC -shared -nostdlib -fvisibility=hidden -Wl,--build-id=none \
        -o "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt-target.so" "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt-target.c"
    "$objcopy" --strip-debug "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt-target.so"
fi

# The BTF fixture: nested static calls, a global function, several globals, -mcpu=v2 so that it loads on 5.4.
calls_src="$root/tests/Nbpf.Elf.Tests/Fixtures/subprog-calls.bpf.c"
# Its line info names the source relative to the checkout, so the object is the same wherever it is built.
compile "$calls_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/subprog-calls.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.

# The refused fixtures, -mcpu=v2 so that a kernel as old as 5.4 gets as far as refusing each for what it is there for.
for name in refused refused-license refused-null; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.
done

# The global-data sections fixture, -mcpu=v2 so that it loads on 5.4.
sections_src="$root/tests/Nbpf.Elf.Tests/Fixtures/global-sections.bpf.c"
compile "$sections_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/global-sections.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.

# The cross-kernel fixture: relocations whose answers differ between 5.4 and 6.8.
kernels_src="$root/tests/Nbpf.Elf.Tests/Fixtures/core-kernels.bpf.c"
compile "$kernels_src" "$root/tests/Nbpf.Elf.Tests/Fixtures/core-kernels.bpf.o"
"$objcopy" --dump-section .BTF="$root/tests/Nbpf.Btf.Tests/Fixtures/core-kernels.btf" \
           --dump-section .BTF.ext="$root/tests/Nbpf.Btf.Tests/Fixtures/core-kernels.btf.ext" \
           "$root/tests/Nbpf.Elf.Tests/Fixtures/core-kernels.bpf.o"

# The other CO-RE relocation kinds and forms: relocated by the differential oracle, never loaded.
compile "$root/tests/Nbpf.Elf.Tests/Fixtures/core-relos.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/core-relos.bpf.o" -mcpu=v2 -fdebug-prefix-map="$root/"= -fdebug-compilation-dir=.

# The map type fixtures, one object for each kernel an object needs: maps (5.4), maps-progs (5.9), maps-storage (5.10), maps-task-storage (5.11),
# maps-bloom (5.16), maps-new (6.1), arena and arena-big (6.9).
for name in maps maps-progs maps-storage maps-task-storage maps-bloom; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v2
done
for name in maps-new arena arena-big; do
    compile "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.c" "$root/tests/Nbpf.Elf.Tests/Fixtures/$name.bpf.o" -mcpu=v3
done

for f in "$root/tests/Nbpf.Btf.Tests/Fixtures/sample.btf" \
         "$root"/tests/Nbpf.Elf.Tests/Fixtures/{maps,maps-progs,maps-storage,maps-task-storage,maps-bloom,maps-new,arena,arena-big}.bpf.o \
         "$root/tests/Nbpf.Btf.Tests/Fixtures/elf-sample.btf" \
         "$root/tests/Nbpf.Btf.Tests/Fixtures/elf-sample.btf.ext" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/sample.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/core-sample.bpf.o" \
         "$root"/tests/Nbpf.Elf.Tests/Fixtures/{module-conntrack,module-testmod,module-struct-ops}.bpf.o \
         "$root/tests/Nbpf.Btf.Tests/Fixtures/core-sample.btf" \
         "$root/tests/Nbpf.Btf.Tests/Fixtures/core-sample.btf.ext" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/xdp-drop.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/tracepoint-count.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/kprobe-count.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-drop.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-hooks.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/tc-drop.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/fentry-count.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/struct-ops.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/iter-walk.bpf.o" \
         "$root"/tests/Nbpf.Elf.Tests/Fixtures/{replace-target,on-program}.bpf.o \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/uprobe-count.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/pinning.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/multi-probe.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/multi-cookie.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt-1.7.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/usdt-target.so" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/xdp-frags.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-newer.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-sockopt.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/cgroup-unix.bpf.o" \
         "$root"/tests/Nbpf.Elf.Tests/Fixtures/{net-attach,lwt,lwt-seg6local}.bpf.o \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/subprog-calls.bpf.o" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/global-sections.bpf.o" \
         "$root"/tests/Nbpf.Elf.Tests/Fixtures/{refused,refused-license,refused-null}.bpf.o \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/core-kernels.bpf.o" \
         "$root/tests/Nbpf.Btf.Tests/Fixtures/core-kernels.btf" \
         "$root/tests/Nbpf.Btf.Tests/Fixtures/core-kernels.btf.ext" \
         "$root/tests/Nbpf.Elf.Tests/Fixtures/core-relos.bpf.o"; do
    echo "wrote ${f#"$root/"} ($(wc -c < "$f" | tr -d ' ') bytes)"
done
