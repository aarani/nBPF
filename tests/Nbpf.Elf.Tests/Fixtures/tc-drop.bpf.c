// Fixture for the tc attach tests: tc (SCHED_CLS) programs that drop IPv4 UDP to one
// port (PORT_TO_BLOCK) and count what they drop; everything else passes. One program
// per direction: drop_egress counts in hits[0], drop_ingress in hits[1].
//
// A tc program sees the packet from its Ethernet header on, in both directions (lo has
// one too, with zeroed addresses), and returns a TC_ACT_* verdict: TC_ACT_OK (0) to let
// it through, TC_ACT_SHOT (2) to drop it. Under TCX those same values mean TCX_PASS and
// TCX_DROP, so the program works attached either way. Headers are read with
// bpf_skb_load_bytes, which every kernel since 4.5 offers tc programs.
//
// The port differs from the other attach fixtures' (13131 XDP, 13133 cgroup): the test
// classes run in parallel, and all of them send on loopback.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit tc-drop.bpf.o by hand.
// Built with -mcpu=v2 so the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

#define PORT_TO_BLOCK 13134
#define ETH_HLEN 14
#define ETH_P_IP 0x0800
#define IPPROTO_UDP 17
#define TC_ACT_OK 0
#define TC_ACT_SHOT 2

struct __sk_buff; // only ever passed through to helpers

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[2];
} hits __attribute__((section(".maps"), used));

// Helpers are ordinary function pointers at fixed helper ids, exactly as
// bpf_helper_defs.h declares them.
static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_skb_load_bytes)(const struct __sk_buff *skb, u32 offset, void *to, u32 len) = (void *)26;

// The first bytes of an IPv4 header: version/IHL, then up to the protocol field.
struct ipv4_start
{
    u8 version_ihl;
    u8 tos;
    u16 tot_len;
    u16 id;
    u16 frag_off;
    u8 ttl;
    u8 protocol;
};

static __attribute__((always_inline)) int filter(struct __sk_buff *skb, u32 slot)
{
    u16 proto;
    if (bpf_skb_load_bytes(skb, 12, &proto, sizeof(proto)) || proto != __builtin_bswap16(ETH_P_IP))
        return TC_ACT_OK;

    struct ipv4_start ip;
    if (bpf_skb_load_bytes(skb, ETH_HLEN, &ip, sizeof(ip)))
        return TC_ACT_OK;
    if ((ip.version_ihl >> 4) != 4 || ip.protocol != IPPROTO_UDP)
        return TC_ACT_OK;

    // The UDP destination port: 2 bytes into the UDP header, after IHL * 4 bytes of IP.
    u16 dest;
    if (bpf_skb_load_bytes(skb, ETH_HLEN + (ip.version_ihl & 0x0F) * 4 + 2, &dest, sizeof(dest)))
        return TC_ACT_OK;
    if (dest != __builtin_bswap16(PORT_TO_BLOCK))
        return TC_ACT_OK;

    u64 *count = bpf_map_lookup_elem(&hits, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
    return TC_ACT_SHOT;
}

__attribute__((section("tc/egress"), used))
int drop_egress(struct __sk_buff *skb)
{
    return filter(skb, 0);
}

__attribute__((section("tc/ingress"), used))
int drop_ingress(struct __sk_buff *skb)
{
    return filter(skb, 1);
}

char _license[] __attribute__((section("license"), used)) = "GPL";
