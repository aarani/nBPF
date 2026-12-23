// Fixture for the pinning tests: a map pinned by name (libbpf's __uint(pinning,
// LIBBPF_PIN_BY_NAME)), one that is not, and a global, all counted by one XDP program that
// passes every packet, so BPF_PROG_TEST_RUN says which map a load is using.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit pinning.bpf.o by hand. Built with
// -mcpu=v2 so the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_HASH 1
#define BPF_MAP_TYPE_ARRAY 2
#define LIBBPF_PIN_BY_NAME 1
#define XDP_PASS 2

struct
{
    int (*type)[BPF_MAP_TYPE_HASH];
    u32 *key;
    u64 *value;
    int (*max_entries)[4];
    int (*pinning)[LIBBPF_PIN_BY_NAME];
} pinned_counts __attribute__((section(".maps"), used));

struct
{
    int (*type)[BPF_MAP_TYPE_ARRAY];
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} private_counts __attribute__((section(".maps"), used));

u64 runs; // .bss

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_map_update_elem)(void *map, const void *key, const void *value, u64 flags) = (void *)2;

__attribute__((section("xdp"), used))
int count_packets(void *ctx)
{
    u32 key = 0;
    u64 one = 1;

    u64 *shared = bpf_map_lookup_elem(&pinned_counts, &key);
    if (shared)
        __sync_fetch_and_add(shared, 1);
    else
        bpf_map_update_elem(&pinned_counts, &key, &one, 0);

    u64 *mine = bpf_map_lookup_elem(&private_counts, &key);
    if (mine)
        __sync_fetch_and_add(mine, 1);

    __sync_fetch_and_add(&runs, 1);
    return XDP_PASS;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
