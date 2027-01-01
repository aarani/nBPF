// Oracle for tests/Nbpf.Compiler.Fixtures/PinnedMaps.cs: the same maps and program,
// built by clang, with libbpf's __uint(pinning, LIBBPF_PIN_BY_NAME). The C# compiler's
// map definitions are compared against these (docs/testing/compiler-tests.md), so keep the two
// equivalent: names match the C# on purpose.
//
// Self-contained like the other oracles: no vmlinux.h, no kernel headers.
// Regenerate PinnedMaps.bpf.o with eng/gen-oracles.sh; do not edit it by hand.

typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_HASH 1
#define BPF_MAP_TYPE_ARRAY 2
#define BPF_MAP_TYPE_QUEUE 22
#define BPF_F_NO_PREALLOC 1
#define LIBBPF_PIN_BY_NAME 1
#define XDP_PASS 2

struct
{
    int (*type)[BPF_MAP_TYPE_HASH];
    u32 *key;
    u64 *value;
    int (*max_entries)[4];
    int (*pinning)[LIBBPF_PIN_BY_NAME];
} shared_counts __attribute__((section(".maps"), used));

struct
{
    int (*type)[BPF_MAP_TYPE_HASH];
    u32 *key;
    u64 *value;
    int (*max_entries)[4];
    int (*map_flags)[BPF_F_NO_PREALLOC];
    int (*pinning)[LIBBPF_PIN_BY_NAME];
} sparse __attribute__((section(".maps"), used));

struct
{
    int (*type)[BPF_MAP_TYPE_QUEUE];
    u64 *value;
    int (*max_entries)[4];
    int (*pinning)[LIBBPF_PIN_BY_NAME];
} recent __attribute__((section(".maps"), used));

struct
{
    int (*type)[BPF_MAP_TYPE_ARRAY];
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} own_count __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_map_update_elem)(void *map, const void *key, const void *value, u64 flags) = (void *)2;

static long (*bpf_map_push_elem)(void *map, const void *value, u64 flags) = (void *)87;

__attribute__((section("xdp"), used))
int Count(void *ctx)
{
    u32 key = 0;
    u64 first = 1;
    bpf_map_update_elem(&sparse, &key, &first, 0);
    bpf_map_push_elem(&recent, &first, 0);

    u64 *shared = bpf_map_lookup_elem(&shared_counts, &key);
    if (!shared)
    {
        u64 one = 1;
        bpf_map_update_elem(&shared_counts, &key, &one, 0);
    }
    else
    {
        __sync_fetch_and_add(shared, 1);
    }

    u64 *mine = bpf_map_lookup_elem(&own_count, &key);
    if (mine)
        __sync_fetch_and_add(mine, 1);
    return XDP_PASS;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
