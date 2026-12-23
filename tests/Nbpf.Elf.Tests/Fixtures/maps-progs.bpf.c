// Fixture for the map type tests: programs on device map and CPU map entries (8-byte values, sections xdp/devmap and xdp/cpumap) and a socket map
// with 8-byte values, kernel 5.9.
// Self-contained like the other fixtures. Built with -mcpu=v2. Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]
#define __type(name, val) typeof(val) *name

#define BPF_MAP_TYPE_ARRAY 2
#define BPF_MAP_TYPE_DEVMAP 14
#define BPF_MAP_TYPE_SOCKMAP 15
#define BPF_MAP_TYPE_CPUMAP 16

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_redirect_map)(void *map, u64 key, u64 flags) = (void *)51;

struct xdp_md
{
    u32 data;
};

struct bpf_devmap_val
{
    u32 ifindex;
    union { int fd; u32 id; } bpf_prog;
};

struct bpf_cpumap_val
{
    u32 qsize;
    union { int fd; u32 id; } bpf_prog;
};

struct
{
    __uint(type, BPF_MAP_TYPE_DEVMAP);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, struct bpf_devmap_val);
} tx_ports SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_CPUMAP);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, struct bpf_cpumap_val);
} cpus SEC(".maps");

// Eight-byte values (5.8), which a lookup answers with the socket's cookie.
struct
{
    __uint(type, BPF_MAP_TYPE_SOCKMAP);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, u64);
} socks SEC(".maps");

// Frames the devmap program saw, and frames the cpumap program saw.
struct
{
    __uint(type, BPF_MAP_TYPE_ARRAY);
    __uint(max_entries, 2);
    __type(key, u32);
    __type(value, u64);
} seen SEC(".maps");

static __attribute__((always_inline)) void count(u32 index)
{
    u64 *value = bpf_map_lookup_elem(&seen, &index);
    if (value)
        __sync_fetch_and_add(value, 1);
}

SEC("xdp")
int to_devmap(struct xdp_md *ctx)
{
    return bpf_redirect_map(&tx_ports, 0, 0);
}

SEC("xdp")
int to_cpu(struct xdp_md *ctx)
{
    return bpf_redirect_map(&cpus, 0, 0);
}

SEC("xdp/devmap")
int on_the_way_out(struct xdp_md *ctx)
{
    count(0);
    return 2; // XDP_PASS: send it
}

SEC("xdp/cpumap")
int on_the_cpu(struct xdp_md *ctx)
{
    count(1);
    return 2; // XDP_PASS: up the stack
}

char _license[] SEC("license") = "GPL";
