// Oracle for tests/Nbpf.Compiler.Fixtures/Subprograms.cs: the same three calls, built by clang, with the functions kept out of line as the C# compiler
// keeps them, so that both pay for BPF-to-BPF calls. The C# compiler's output is compared against this one (docs/testing/compiler-tests.md), in a kernel and by size
// and time, so keep the two equivalent. Names match the C# on purpose: map `result`, program `KeepsValuesAcrossCalls`.
//
// Self-contained like the other oracles: no vmlinux.h, no kernel headers. Regenerate Subprograms.bpf.o with eng/gen-oracles.sh; do not edit it by hand.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_ARRAY 2
#define XDP_ABORTED 0
#define XDP_DROP 1
#define XDP_PASS 2

struct xdp_md
{
    u32 data;
    u32 data_end;
};

// OddFields: no padding, so the fields sit at odd offsets.
struct odd_fields
{
    u8 a;
    u16 b;
    u32 c;
    u64 d;
} __attribute__((packed));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

struct
{
    int (*type)[BPF_MAP_TYPE_ARRAY];
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} result __attribute__((section(".maps"), used));

static __attribute__((noinline)) u32 mix(u32 a, u32 b)
{
    return (a * 31) ^ (b + 7);
}

static __attribute__((noinline)) u32 again(u32 a, u32 b)
{
    return mix(a, b);
}

__attribute__((section("xdp"), used)) int KeepsValuesAcrossCalls(struct xdp_md *ctx)
{
    void *data = (void *)(long)ctx->data;
    void *end = (void *)(long)ctx->data_end;

    struct odd_fields *o = data;
    if ((void *)(o + 1) > end)
        return XDP_PASS;

    u32 key = 0;
    u64 *slot = bpf_map_lookup_elem(&result, &key);
    if (!slot)
        return XDP_ABORTED;

    u32 x = o->c, y = o->b, z = o->a;
    u32 m1 = mix(x, y);
    u32 m2 = mix(m1, z);
    u32 m3 = again(m2, x);

    *slot = (((u64)m1 << 32) | m2) ^ ((u64)m3 * 7 + y + z);
    return XDP_DROP;
}
