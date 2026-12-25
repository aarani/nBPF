// Fixture for Nbpf.Testing's test run of netfilter programs (Linux 6.4): it drops IPv6 at prerouting, and elsewhere what is longer than 100 bytes.
// See tests/Nbpf.Core.Tests/TestRunTests.cs.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit test-run-netfilter.bpf.o by hand.

typedef unsigned char u8;
typedef unsigned int u32;

#define NF_DROP 0
#define NF_ACCEPT 1
#define NF_INET_PRE_ROUTING 0
#define NFPROTO_IPV6 10

// Only the fields read here; CO-RE finds them in the running kernel.
struct nf_hook_state
{
    u8 hook;
    u8 pf;
} __attribute__((preserve_access_index));

struct sk_buff
{
    u32 len;
} __attribute__((preserve_access_index));

struct bpf_nf_ctx
{
    const struct nf_hook_state *state;
    struct sk_buff *skb;
};

__attribute__((section("netfilter"), used)) int filter(struct bpf_nf_ctx *ctx)
{
    if (ctx->state->hook == NF_INET_PRE_ROUTING && ctx->state->pf == NFPROTO_IPV6)
        return NF_DROP;
    return ctx->skb->len > 100 ? NF_DROP : NF_ACCEPT;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
