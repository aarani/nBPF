// Oracle for tests/Nbpf.Compiler.Fixtures/FlowCounts.cs: the same two programs, built by clang. The C# compiler's output is compared against this one
// (docs/testing/compiler-tests.md), in a kernel and by size and time, so keep the two equivalent. Names match the C# on purpose: map `flows`, programs `Count` and `Forget`.
//
// Self-contained like the other oracles: no vmlinux.h, no kernel headers. Regenerate FlowCounts.bpf.o with eng/gen-oracles.sh; do not edit it by hand.

typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_HASH 1
#define BPF_NOEXIST 1
#define XDP_PASS 2

struct xdp_md
{
    u32 data;
    u32 data_end;
};

struct flow_key
{
    u32 source;
    u32 destination;
};

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_map_update_elem)(void *map, const void *key, const void *value, u64 flags) = (void *)2;
static long (*bpf_map_delete_elem)(void *map, const void *key) = (void *)3;

struct
{
    int (*type)[BPF_MAP_TYPE_HASH];
    struct flow_key *key;
    u64 *value;
    int (*max_entries)[64];
} flows __attribute__((section(".maps"), used));

__attribute__((section("xdp"), used)) int Count(struct xdp_md *ctx)
{
    void *data = (void *)(long)ctx->data;
    void *end = (void *)(long)ctx->data_end;

    // Two reads of four bytes in the C#: the second fails when the first eight bytes are not all there.
    if (data + 8 > end)
        return XDP_PASS;

    struct flow_key key;
    key.source = *(u32 *)data;
    key.destination = *(u32 *)(data + 4);

    u64 *count = bpf_map_lookup_elem(&flows, &key);
    if (!count)
    {
        u64 one = 1;
        bpf_map_update_elem(&flows, &key, &one, BPF_NOEXIST);
    }
    else
    {
        __sync_fetch_and_add(count, 1);
    }

    return XDP_PASS;
}

__attribute__((section("xdp"), used)) int Forget(struct xdp_md *ctx)
{
    void *data = (void *)(long)ctx->data;
    void *end = (void *)(long)ctx->data_end;

    if (data + 8 > end)
        return XDP_PASS;

    struct flow_key key;
    key.source = *(u32 *)data;
    key.destination = *(u32 *)(data + 4);
    bpf_map_delete_elem(&flows, &key);
    return XDP_PASS;
}
