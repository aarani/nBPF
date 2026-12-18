// Fixture for the cgroup attach tests: cgroup_skb programs that drop IPv4 UDP to one
// port (PORT_TO_BLOCK) and count what they drop; everything else is allowed. One
// program per direction: drop_egress counts in hits[0], drop_ingress in hits[1].
//
// A cgroup_skb program sees the packet from its IP header on (the kernel positions
// skb->data there for both directions), and returns 1 to let it through or 0 to drop
// it. It reads the headers with bpf_skb_load_bytes, which every kernel since 4.10
// offers cgroup_skb programs; direct packet access for them only arrived in 5.2.
//
// The port differs from xdp-drop's on purpose. The cgroup tests briefly move the test
// process into a test cgroup, and any socket created meanwhile, by any test, belongs
// to that cgroup for good. On a shared port, a concurrent XDP test's traffic could be
// dropped here.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit cgroup-drop.bpf.o by hand.
// Built with -mcpu=v2 so the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

#define PORT_TO_BLOCK 13133
#define IPPROTO_UDP 17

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
    struct ipv4_start ip;
    if (bpf_skb_load_bytes(skb, 0, &ip, sizeof(ip)))
        return 1;
    if ((ip.version_ihl >> 4) != 4 || ip.protocol != IPPROTO_UDP)
        return 1;

    // The UDP destination port: 2 bytes into the UDP header, after IHL * 4 bytes of IP.
    u16 dest;
    if (bpf_skb_load_bytes(skb, (ip.version_ihl & 0x0F) * 4 + 2, &dest, sizeof(dest)))
        return 1;
    if (dest != __builtin_bswap16(PORT_TO_BLOCK))
        return 1;

    u64 *count = bpf_map_lookup_elem(&hits, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
    return 0;
}

__attribute__((section("cgroup_skb/egress"), used))
int drop_egress(struct __sk_buff *skb)
{
    return filter(skb, 0);
}

__attribute__((section("cgroup_skb/ingress"), used))
int drop_ingress(struct __sk_buff *skb)
{
    return filter(skb, 1);
}

char _license[] __attribute__((section("license"), used)) = "GPL";
