// Fixture for the hosting package's tests (tests/Nbpf.Extensions.Hosting.Tests): one program of each way the host attaches (an interface, a cgroup, a
// tracepoint), a read-only global the host's options set, a global and a per-CPU map it exports as metrics, and a perf event array it reads events from.
//
// drop_udp drops IPv4 UDP datagrams to blocked_port and counts them in `dropped`. count_egress lets everything through. on_getpgid acts on the getpgid(pid)
// calls that pass the pid the test put in `magic`, as tracepoint-count.bpf.c does and for its reason: it counts them in `calls` and writes an event for each
// to `events`. Loads on 5.4.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit hosting.bpf.o by hand. Built with -mcpu=v2, so that the increments stay plain atomic adds.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

struct xdp_md
{
    u32 data;
    u32 data_end;
};

struct ethhdr
{
    unsigned char h_dest[6];
    unsigned char h_source[6];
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

struct udphdr
{
    u16 source;
    u16 dest;
    u16 len;
    u16 check;
};

struct syscall_enter
{
    u64 common;
    int nr;
    int pad;
    u64 args[6];
};

struct event
{
    u32 argument;
    u32 sequence;
};

struct
{
    int (*type)[6]; // BPF_MAP_TYPE_PERCPU_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[2];
} calls __attribute__((section(".maps"), used));

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} magic __attribute__((section(".maps"), used));

struct
{
    int (*type)[4]; // BPF_MAP_TYPE_PERF_EVENT_ARRAY
    u32 *key;
    u32 *value;
} events __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_perf_event_output)(void *ctx, void *map, u64 flags, void *data, u64 size) = (void *)25;

const volatile u16 blocked_port = 13135;
u64 dropped;
u64 written;

__attribute__((section("xdp"), used)) int drop_udp(struct xdp_md *ctx)
{
    void *data = (void *)(long)ctx->data;
    void *data_end = (void *)(long)ctx->data_end;

    struct ethhdr *eth = data;
    if ((void *)(eth + 1) > data_end || eth->h_proto != __builtin_bswap16(0x0800))
        return 2; // XDP_PASS
    struct iphdr *ip = (void *)(eth + 1);
    if ((void *)(ip + 1) > data_end || ip->version_ihl != 0x45 || ip->protocol != 17)
        return 2;
    struct udphdr *udp = (void *)(ip + 1);
    if ((void *)(udp + 1) > data_end || udp->dest != __builtin_bswap16(blocked_port))
        return 2;

    __sync_fetch_and_add(&dropped, 1);
    return 1; // XDP_DROP
}

__attribute__((section("cgroup_skb/egress"), used)) int count_egress(void *skb)
{
    return 1;
}

__attribute__((section("tracepoint/syscalls/sys_enter_getpgid"), used)) int on_getpgid(struct syscall_enter *ctx)
{
    u32 key = 0;

    u64 *wanted = bpf_map_lookup_elem(&magic, &key);
    if (!wanted || *wanted == 0 || ctx->args[0] != *wanted)
        return 0;

    u64 *count = bpf_map_lookup_elem(&calls, &key);
    if (count)
        *count += 1;

    __sync_fetch_and_add(&written, 1); // -mcpu=v2 has no atomic that returns what was there
    struct event event = { .argument = (u32)ctx->args[0], .sequence = (u32)written };
    bpf_perf_event_output(ctx, &events, 0xffffffffULL /* BPF_F_CURRENT_CPU */, &event, sizeof(event));
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
