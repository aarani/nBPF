// Oracle for tests/Nbpf.Compiler.Fixtures/PacketParse.cs: the same parse, built by clang, as an XDP and a traffic control
// program. The C# compiler's output, from the generated headers, is compared against this on the same frames (docs/testing/compiler-tests.md),
// so keep the two equivalent. Names match the C# on purpose: map `parsed`, programs `Parse` and `ParseTc`.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers, so the headers here are written out, and the
// bit-fields are taken apart with shifts. Regenerate PacketParse.bpf.o with eng/gen-oracles.sh.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_ARRAY 2
#define XDP_DROP 1
#define XDP_PASS 2
#define XDP_ABORTED 0
#define TC_ACT_OK 0
#define TC_ACT_SHOT 2
#define TC_ACT_UNSPEC -1

struct xdp_md
{
    u32 data;
    u32 data_end;
};

struct __sk_buff
{
    u32 pad[19]; // len .. tc_classid
    u32 data;
    u32 data_end;
};

struct ethhdr
{
    u8 h_dest[6];
    u8 h_source[6];
    u16 h_proto;
} __attribute__((packed));

struct vlan_hdr
{
    u16 h_vlan_TCI;
    u16 h_vlan_encapsulated_proto;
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

struct ipv6hdr
{
    u8 version_priority;
    u8 flow_lbl[3];
    u16 payload_len;
    u8 nexthdr;
    u8 hop_limit;
    u32 saddr[4];
    u32 daddr[4];
};

struct tcphdr
{
    u16 source;
    u16 dest;
    u32 seq;
    u32 ack_seq;
    u8 doff_res;
    u8 flags; // fin, syn, rst, psh, ack, urg, ece, cwr from the low bit
    u16 window;
    u16 check;
    u16 urg_ptr;
};

struct udphdr
{
    u16 source;
    u16 dest;
    u16 len;
    u16 check;
};

struct icmphdr
{
    u8 type;
    u8 code;
    u16 checksum;
    u32 un;
};

struct parsed_packet
{
    u32 source;
    u32 dest;
    u32 seq;
    u32 ack_seq;
    u16 proto;
    u16 outer_tag;
    u16 inner_tag;
    u16 source_port;
    u16 dest_port;
    u16 window;
    u16 length;
    u8 tags;
    u8 ip_version;
    u8 l4;
    u8 ttl;
    u8 tcp_flags;
    u8 doff;
    u8 icmp_type;
    u8 icmp_code;
    u8 reached;
    u8 pad;
};

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

struct
{
    int (*type)[BPF_MAP_TYPE_ARRAY];
    u32 *key;
    struct parsed_packet *value;
    int (*max_entries)[1];
} parsed __attribute__((section(".maps"), used));

#define swap16 __builtin_bswap16
#define swap32 __builtin_bswap32

static __attribute__((always_inline)) int parse(void *data, void *end, struct parsed_packet *r)
{
    struct ethhdr *eth = data;
    if ((void *)(eth + 1) > end)
        return 0;
    u16 proto = swap16(eth->h_proto);
    void *at = data + sizeof(*eth);
    for (int i = 0; i < 2 && (proto == 0x8100 || proto == 0x88a8); i++)
    {
        struct vlan_hdr *vlan = at;
        if ((void *)(vlan + 1) > end)
            return 0;
        if (i == 0)
            r->outer_tag = swap16(vlan->h_vlan_TCI);
        else
            r->inner_tag = swap16(vlan->h_vlan_TCI);
        r->tags++;
        proto = swap16(vlan->h_vlan_encapsulated_proto);
        at += sizeof(*vlan);
    }

    r->proto = proto;
    if (proto == 0x0800)
    {
        struct iphdr *ip = at;
        if ((void *)(ip + 1) > end)
            return 0;
        u32 ihl = ip->version_ihl & 0x0F;
        if (ihl < 5)
            return 0;
        r->ip_version = ip->version_ihl >> 4;
        r->l4 = ip->protocol;
        r->ttl = ip->ttl;
        r->length = swap16(ip->tot_len);
        r->source = swap32(ip->saddr);
        r->dest = swap32(ip->daddr);
        at += ihl * 4;
    }
    else if (proto == 0x86dd)
    {
        struct ipv6hdr *ip6 = at;
        if ((void *)(ip6 + 1) > end)
            return 0;
        r->ip_version = ip6->version_priority >> 4;
        r->l4 = ip6->nexthdr;
        r->ttl = ip6->hop_limit;
        r->length = swap16(ip6->payload_len);
        r->source = swap32(ip6->saddr[3]);
        r->dest = swap32(ip6->daddr[3]);
        at += sizeof(*ip6);
    }
    else
    {
        return 0;
    }

    if (r->l4 == 6)
    {
        struct tcphdr *tcp = at;
        if ((void *)(tcp + 1) > end)
            return 0;
        r->source_port = swap16(tcp->source);
        r->dest_port = swap16(tcp->dest);
        r->seq = swap32(tcp->seq);
        r->ack_seq = swap32(tcp->ack_seq);
        r->window = swap16(tcp->window);
        r->doff = tcp->doff_res >> 4;
        r->tcp_flags = tcp->flags & 0x3F;
    }
    else if (r->l4 == 17)
    {
        struct udphdr *udp = at;
        if ((void *)(udp + 1) > end)
            return 0;
        r->source_port = swap16(udp->source);
        r->dest_port = swap16(udp->dest);
        r->length = swap16(udp->len);
    }
    else if (r->l4 == 1 || r->l4 == 58)
    {
        struct icmphdr *icmp = at;
        if ((void *)(icmp + 1) > end)
            return 0;
        r->icmp_type = icmp->type;
        r->icmp_code = icmp->code;
    }
    else
    {
        return 0;
    }

    r->reached = 1;
    return 1;
}

__attribute__((section("xdp"), used)) int Parse(struct xdp_md *ctx)
{
    u32 key = 0;
    struct parsed_packet *r = bpf_map_lookup_elem(&parsed, &key);
    if (!r)
        return XDP_ABORTED;
    __builtin_memset(r, 0, sizeof(*r));
    return parse((void *)(long)ctx->data, (void *)(long)ctx->data_end, r) ? XDP_DROP : XDP_PASS;
}

__attribute__((section("tc"), used)) int ParseTc(struct __sk_buff *ctx)
{
    u32 key = 0;
    struct parsed_packet *r = bpf_map_lookup_elem(&parsed, &key);
    if (!r)
        return TC_ACT_UNSPEC;
    __builtin_memset(r, 0, sizeof(*r));
    return parse((void *)(long)ctx->data, (void *)(long)ctx->data_end, r) ? TC_ACT_SHOT : TC_ACT_OK;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
