// Oracle for tests/Nbpf.Compiler.Fixtures/XdpDrop.cs: the same program, built by clang.
// The C# compiler's output is compared against this one (docs/testing/compiler-tests.md), so keep the
// two equivalent. Names match the C# on purpose: map `drops`, .rodata variable
// `BlockedPort`, program `Filter` in section `xdp`.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate XdpDrop.bpf.o with eng/gen-oracles.sh; do not edit it by hand. Built for
// ISA v3, the compiler's default, which the 5.15 floor fully supports.
//
// Known difference: clang turns the unused-result __sync_fetch_and_add below into
// atomic_fetch_add, where Atomic.Add compiles to a plain atomic add. Both load on 5.15
// and count the same, so the comparison tolerates this one instruction.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

enum bpf_map_type
{
    BPF_MAP_TYPE_ARRAY = 2
};

enum xdp_action
{
    XDP_ABORTED = 0,
    XDP_DROP,
    XDP_PASS,
};

struct xdp_md
{
    u32 data;
    u32 data_end;
};

struct ethhdr
{
    u8 h_dest[6];
    u8 h_source[6];
    u16 h_proto; // network byte order
};

struct iphdr
{
    u8 version_ihl; // version in the high nibble, IHL (in 4-byte words) in the low
    u8 tos;
    u16 tot_len;
    u16 id;
    u16 frag_off;
    u8 ttl;
    u8 protocol;
    u16 check;
    u32 saddr;
    u32 daddr;
};

struct udphdr
{
    u16 source;
    u16 dest;
    u16 len;
    u16 check;
};

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

#define ETH_HLEN 14
#define ETH_P_IP 0x0800
#define IPPROTO_UDP 17

// static readonly ushort BlockedPort = 13132;  (.rodata, set by the host before load)
const volatile u16 BlockedPort = 13132;

// [MaxEntries(1)] static ArrayMap<uint, ulong> drops;
struct
{
    int (*type)[BPF_MAP_TYPE_ARRAY];
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} drops __attribute__((section(".maps"), used));

__attribute__((section("xdp"), used)) int Filter(struct xdp_md *ctx)
{
    void *data = (void *)(long)ctx->data;
    void *data_end = (void *)(long)ctx->data_end;

    struct ethhdr *eth = data;
    if ((void *)(eth + 1) > data_end)
        return XDP_PASS;
    if (eth->h_proto != __builtin_bswap16(ETH_P_IP))
        return XDP_PASS;

    struct iphdr *ip = data + ETH_HLEN;
    if ((void *)(ip + 1) > data_end)
        return XDP_PASS;
    if (ip->protocol != IPPROTO_UDP)
        return XDP_PASS;

    struct udphdr *udp = data + ETH_HLEN + (ip->version_ihl & 0x0F) * 4;
    if ((void *)(udp + 1) > data_end)
        return XDP_PASS;
    if (__builtin_bswap16(udp->dest) != BlockedPort)
        return XDP_PASS;

    u32 key = 0;
    u64 *n = bpf_map_lookup_elem(&drops, &key);
    if (n != 0)
        __sync_fetch_and_add(n, 1);
    return XDP_DROP;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
