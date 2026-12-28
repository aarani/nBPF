// Fixture for Nbpf.Testing's test run of sk_lookup programs (Linux 5.13): it refuses some lookups by what each field of the context says, so a
// test sees that each one arrives. See tests/Nbpf.Core.Tests/TestRunTests.cs.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit test-run-sk-lookup.bpf.o by hand.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SK_DROP 0
#define SK_PASS 1
#define AF_INET 2
#define AF_INET6 10
#define IPPROTO_UDP 17

// The members of the kernel's struct bpf_sk_lookup, at their offsets; remote_port is read as the four bytes every kernel allows, its port being
// in the first two, in network byte order.
struct bpf_sk_lookup
{
    u64 cookie;
    u32 family;
    u32 protocol;
    u32 remote_ip4;
    u32 remote_ip6[4];
    u32 remote_port;
    u32 local_ip4;
    u32 local_ip6[4];
    u32 local_port;
};

__attribute__((section("sk_lookup"), used)) int firewall(struct bpf_sk_lookup *ctx)
{
    if (ctx->local_port == 81 || ctx->protocol == IPPROTO_UDP)
        return SK_DROP;
    // 10.0.0.1:4444 is refused.
    if (ctx->family == AF_INET && ctx->remote_ip4 == __builtin_bswap32(0x0a000001) && ctx->remote_port == __builtin_bswap16(4444))
        return SK_DROP;
    // So are lookups of fd00::bad.
    if (ctx->family == AF_INET6 && ctx->local_ip6[3] == __builtin_bswap32(0xbad))
        return SK_DROP;
    return SK_PASS;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
