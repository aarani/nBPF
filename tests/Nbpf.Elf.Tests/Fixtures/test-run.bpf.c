// Fixture for Nbpf.Testing's test runs on the oldest supported kernel: programs that read and change what BPF_PROG_TEST_RUN gives them, so a test
// can see the packet, the context and the verdict come back. See tests/Nbpf.Core.Tests/TestRunTests.cs.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit test-run.bpf.o by hand.
// Built with -mcpu=v2 so that it loads on 5.4.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

#define XDP_ABORTED 0
#define XDP_PASS 2
#define XDP_TX 3
#define TC_ACT_UNSPEC (-1)
#define TC_ACT_OK 0
#define TC_ACT_SHOT 2
#define BPF_OK 0
#define BPF_DROP 2
#define BPF_F_PSEUDO_HDR 0x10
#define BPF_F_MARK_MANGLED_0 0x20

#define ETH_HLEN 14
#define ETH_P_IP 0x0800
#define IPPROTO_UDP 17

struct xdp_md
{
    u32 data;
    u32 data_end;
    u32 data_meta;
    u32 ingress_ifindex;
    u32 rx_queue_index;
    u32 egress_ifindex;
};

struct bpf_flow_keys
{
    u16 nhoff;
    u16 thoff;
    u16 addr_proto;
    u8 is_frag;
    u8 is_first_frag;
    u8 is_encap;
    u8 ip_proto;
    u16 n_proto;
    u16 sport;
    u16 dport;
    u32 ipv4_src;
    u32 ipv4_dst;
    u32 ipv6_dst_rest[6];
    u32 flags;
};

// The members of the kernel's struct __sk_buff up to the flow keys, at their offsets.
struct __sk_buff
{
    u32 len;
    u32 pkt_type;
    u32 mark;
    u32 queue_mapping;
    u32 protocol;
    u32 vlan_present;
    u32 vlan_tci;
    u32 vlan_proto;
    u32 priority;
    u32 ingress_ifindex;
    u32 ifindex;
    u32 tc_index;
    u32 cb[5];
    u32 hash;
    u32 tc_classid;
    u32 data;
    u32 data_end;
    u32 napi_id;
    u32 family;
    u32 remote_ip4;
    u32 local_ip4;
    u32 remote_ip6[4];
    u32 local_ip6[4];
    u32 remote_port;
    u32 local_port;
    u32 data_meta;
    struct bpf_flow_keys *flow_keys __attribute__((aligned(8)));
};

struct ethhdr
{
    u8 h_dest[6];
    u8 h_source[6];
    u16 h_proto;
};

struct iphdr
{
    u8 version_ihl;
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

static long (*bpf_skb_store_bytes)(struct __sk_buff *skb, u32 offset, const void *from, u32 len, u64 flags) = (void *)9;
static long (*bpf_l3_csum_replace)(struct __sk_buff *skb, u32 offset, u64 from, u64 to, u64 size) = (void *)10;
static long (*bpf_l4_csum_replace)(struct __sk_buff *skb, u32 offset, u64 from, u64 to, u64 flags) = (void *)11;
static long (*bpf_skb_load_bytes)(const void *skb, u32 offset, void *to, u32 len) = (void *)26;
static long (*bpf_get_smp_processor_id)(void) = (void *)8;
static long (*bpf_xdp_adjust_meta)(struct xdp_md *ctx, int delta) = (void *)54;

// What the XDP program puts in front of the packet: what was there before, and where the packet came in.
struct meta
{
    u32 received;
    u32 ingress_ifindex;
};

// Sends the packet back with the MAC addresses swapped and, if it is IPv4, its TTL one lower.
__attribute__((section("xdp"), used)) int reflect(struct xdp_md *ctx)
{
    u32 received = 0;
    void *data = (void *)(long)ctx->data;
    u32 *given = (void *)(long)ctx->data_meta;
    if ((void *)(given + 1) <= data) {
        received = *given;
        if (bpf_xdp_adjust_meta(ctx, sizeof(*given)))
            return XDP_ABORTED;
    }
    if (bpf_xdp_adjust_meta(ctx, -(int)sizeof(struct meta)))
        return XDP_ABORTED;

    data = (void *)(long)ctx->data;
    void *data_end = (void *)(long)ctx->data_end;
    struct meta *meta = (void *)(long)ctx->data_meta;
    if ((void *)(meta + 1) > data)
        return XDP_ABORTED;
    meta->received = received;
    meta->ingress_ifindex = ctx->ingress_ifindex;

    struct ethhdr *eth = data;
    if ((void *)(eth + 1) > data_end)
        return XDP_ABORTED;
    for (int i = 0; i < 6; i++) {
        u8 byte = eth->h_dest[i];
        eth->h_dest[i] = eth->h_source[i];
        eth->h_source[i] = byte;
    }

    struct iphdr *ip = (void *)(eth + 1);
    if (eth->h_proto != __builtin_bswap16(ETH_P_IP) || (void *)(ip + 1) > data_end)
        return XDP_PASS;
    // The incremental checksum of a TTL one lower (RFC 1141).
    u32 check = ip->check;
    check += __builtin_bswap16(0x0100);
    ip->check = check + (check >= 0xFFFF);
    ip->ttl--;
    return XDP_TX;
}

// UDP to 10.0.0.2 goes to 10.0.0.99 instead, with both checksums fixed; the context records what was in it and the mark goes one up.
__attribute__((section("tc"), used)) int redirect_address(struct __sk_buff *skb)
{
    if (skb->mark == 0xdead)
        return TC_ACT_SHOT;
    if (skb->priority == 7)
        return TC_ACT_UNSPEC;
    skb->cb[0] = skb->priority;
    skb->cb[1] = skb->len;
    skb->mark = skb->mark + 1;

    u16 proto;
    struct iphdr ip;
    if (bpf_skb_load_bytes(skb, 12, &proto, sizeof(proto)) || proto != __builtin_bswap16(ETH_P_IP))
        return TC_ACT_OK;
    if (bpf_skb_load_bytes(skb, ETH_HLEN, &ip, sizeof(ip)))
        return TC_ACT_OK;
    if (ip.protocol != IPPROTO_UDP || ip.daddr != __builtin_bswap32(0x0a000002))
        return TC_ACT_OK;

    u32 to = __builtin_bswap32(0x0a000063);
    u32 udp_check = ETH_HLEN + (ip.version_ihl & 0x0F) * 4 + 6;
    bpf_l4_csum_replace(skb, udp_check, ip.daddr, to, BPF_F_PSEUDO_HDR | BPF_F_MARK_MANGLED_0 | sizeof(to));
    bpf_l3_csum_replace(skb, ETH_HLEN + 10, ip.daddr, to, sizeof(to));
    bpf_skb_store_bytes(skb, ETH_HLEN + 16, &to, sizeof(to), 0);
    return TC_ACT_OK;
}

// How much of the packet it can read directly, in cb[0], and how long the packet is, in cb[1]: longer when part of it is in fragments.
__attribute__((section("tc"), used)) int linear_length(struct __sk_buff *skb)
{
    skb->cb[0] = skb->data_end - skb->data;
    skb->cb[1] = skb->len;
    return TC_ACT_OK;
}

// Keeps IPv4 packets whole and drops the rest: a socket filter sees the packet from its network header.
__attribute__((section("socket"), used)) int keep_ipv4(struct __sk_buff *skb)
{
    u8 first;
    if (bpf_skb_load_bytes(skb, 0, &first, 1))
        return 0;
    return first >> 4 == 4 ? skb->len : 0;
}

// An IPv4 flow dissector. It reads the packet through data and data_end: in a test run there is no socket buffer, so bpf_skb_load_bytes fails.
__attribute__((section("flow_dissector"), used)) int dissect_ipv4(struct __sk_buff *skb)
{
    struct bpf_flow_keys *keys = skb->flow_keys;
    void *data = (void *)(long)skb->data;
    void *data_end = (void *)(long)skb->data_end;
    // The kernel asks about what follows the Ethernet header.
    if (keys->n_proto != __builtin_bswap16(ETH_P_IP) || keys->nhoff != ETH_HLEN)
        return BPF_DROP;

    struct iphdr *ip = data + ETH_HLEN;
    if ((void *)(ip + 1) > data_end)
        return BPF_DROP;
    u32 header_length = (ip->version_ihl & 0x0F) * 4;
    u16 *ports = (void *)ip + header_length;
    if ((void *)(ports + 2) > data_end)
        return BPF_DROP;

    keys->addr_proto = ETH_P_IP;
    keys->ipv4_src = ip->saddr;
    keys->ipv4_dst = ip->daddr;
    keys->ip_proto = ip->protocol;
    keys->thoff = ETH_HLEN + header_length;
    keys->sport = ports[0];
    keys->dport = ports[1];
    // The flags the test run was given, where the test can see them.
    keys->is_frag = keys->flags;
    return BPF_OK;
}

// The sum of its two arguments; asked with 42, the CPU it runs on, plus 100.
__attribute__((section("raw_tp"), used)) int sum(u64 *args)
{
    if (args[0] == 42)
        return bpf_get_smp_processor_id() + 100;
    return args[0] + args[1];
}

char _license[] __attribute__((section("license"), used)) = "GPL";
