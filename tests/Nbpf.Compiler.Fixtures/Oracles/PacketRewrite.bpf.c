// Oracle for tests/Nbpf.Compiler.Fixtures/PacketRewrite.cs: the same writes into a packet and the same reads back, built by clang. The C# compiler's
// output is compared against this one (docs/testing/compiler-tests.md), in a kernel and by size and time, so keep the two equivalent. Names match the C# on purpose:
// map `after`, program `Rewrite`.
//
// Self-contained like the other oracles: no vmlinux.h, no kernel headers, so the bit-fields are taken apart with masks.
// Regenerate PacketRewrite.bpf.o with eng/gen-oracles.sh; do not edit it by hand.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_ARRAY 2
#define XDP_ABORTED 0
#define XDP_PASS 2

struct xdp_md
{
    u32 data;
    u32 data_end;
};

struct rewritten
{
    u32 source;
    u16 total_length;
    u16 dest_port;
    u8 first_dest_byte;
    u8 first_source_byte;
    u8 ttl;
    u8 version_ihl;
    u8 flags;
    u8 done;
    u16 pad;
};

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

struct
{
    int (*type)[BPF_MAP_TYPE_ARRAY];
    u32 *key;
    struct rewritten *value;
    int (*max_entries)[1];
} after __attribute__((section(".maps"), used));

__attribute__((section("xdp"), used)) int Rewrite(struct xdp_md *ctx)
{
    u8 *data = (u8 *)(long)ctx->data;
    u8 *end = (u8 *)(long)ctx->data_end;

    // Ethernet, an IPv4 header without options and a TCP header: 14 + 20 + 20 bytes.
    if (data + 54 > end)
        return XDP_PASS;

    // The first bytes of the two addresses change places.
    u8 first = data[0];
    data[0] = data[6];
    data[6] = first;

    data[22] = data[22] - 1;                 // ttl
    *(u16 *)(data + 16) = __builtin_bswap16(0x1234);     // tot_len
    *(u32 *)(data + 26) = __builtin_bswap32(0xC0A80001); // saddr
    data[14] = (data[14] & 0xF0) | 6;        // ihl, the low half of the first byte

    *(u16 *)(data + 36) = __builtin_bswap16(8080); // the TCP destination port
    data[47] = data[47] | 0x01;              // fin
    data[47] = data[47] & ~0x10;             // ack

    u32 key = 0;
    struct rewritten *r = bpf_map_lookup_elem(&after, &key);
    if (!r)
        return XDP_ABORTED;
    r->first_dest_byte = data[0];
    r->first_source_byte = data[6];
    r->ttl = data[22];
    r->total_length = __builtin_bswap16(*(u16 *)(data + 16));
    r->source = __builtin_bswap32(*(u32 *)(data + 26));
    r->version_ihl = data[14];
    r->dest_port = __builtin_bswap16(*(u16 *)(data + 36));
    r->flags = data[47];
    r->done = 1;
    return XDP_PASS;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
