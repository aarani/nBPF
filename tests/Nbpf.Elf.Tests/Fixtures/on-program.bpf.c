// SPDX-License-Identifier: GPL-2.0-only
// Fixture for the tests of programs on programs, as clang writes them: freplace programs for the global functions of replace-target.bpf.c, and fentry and fexit
// programs that count the runs of one of them. Which loaded program each is for is said when the object is loaded (BpfLoadOptions.AttachTargets); the section
// names the function.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers. An fentry or fexit program's context is the function's arguments as an array of u64,
// and after them what it returned. freplace is Linux 5.6, fentry and fexit on a program 5.5.
//
// Regenerate with eng/gen-fixtures.sh — do not edit on-program.bpf.o by hand. Built with -mcpu=v2 like the others.

typedef unsigned int u32;
typedef unsigned long long u64;

struct xdp_md
{
    u32 data;
    u32 data_end;
    u32 data_meta;
    u32 ingress_ifindex;
    u32 rx_queue_index;
    u32 egress_ifindex;
};

struct __sk_buff
{
    u32 len;
};

u64 replaced, entries, exits, last_return;

__attribute__((section("freplace/packet_verdict"), used)) int replace_packet(struct xdp_md *ctx)
{
    __sync_fetch_and_add(&replaced, 1);
    return 1; // XDP_DROP
}

__attribute__((section("freplace/skb_verdict"), used)) int replace_skb(struct __sk_buff *skb)
{
    __sync_fetch_and_add(&replaced, 1);
    return 2; // TC_ACT_SHOT
}

__attribute__((section("fentry/packet_verdict"), used)) int count_entry(u64 *ctx)
{
    __sync_fetch_and_add(&entries, 1);
    return 0;
}

__attribute__((section("fexit/packet_verdict"), used)) int count_exit(u64 *ctx)
{
    __sync_fetch_and_add(&exits, 1);
    last_return = ctx[1]; // the function has one argument, so what it returned is the second word
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
