// SPDX-License-Identifier: GPL-2.0-only
// Fixture for the tests of programs on programs: an XDP and a tc program that answer through a global function of their own, which freplace programs replace
// and fentry and fexit programs watch (on-program.bpf.c).
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers. A global function's context is told to the kernel by the name of its structure.
// The answers are volatile globals, so that the functions are not folded into their callers. Global functions are Linux 5.6.
//
// Regenerate with eng/gen-fixtures.sh — do not edit replace-target.bpf.o by hand. Built with -mcpu=v2 like the others.

typedef unsigned int u32;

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

volatile int packet_answer = 2; // XDP_PASS
volatile int skb_answer;        // TC_ACT_OK

__attribute__((noinline)) int packet_verdict(struct xdp_md *ctx)
{
    return packet_answer;
}

__attribute__((noinline)) int skb_verdict(struct __sk_buff *skb)
{
    return skb_answer;
}

__attribute__((section("xdp"), used)) int filter_entry(struct xdp_md *ctx)
{
    return packet_verdict(ctx);
}

__attribute__((section("tc"), used)) int classify_entry(struct __sk_buff *skb)
{
    return skb_verdict(skb);
}

char _license[] __attribute__((section("license"), used)) = "GPL";
