// Oracle for LoopOverPacket of tests/Nbpf.Compiler.Fixtures/Loops.cs: the same loop over twenty bytes of the packet, built by clang. The C# compiler's
// output is compared against this one (docs/testing/compiler-tests.md), in a kernel and by size and time, so keep the two equivalent. Names match the C# on purpose:
// map `total`, program `Run`.
//
// Self-contained like the other oracles: no vmlinux.h, no kernel headers. Regenerate LoopOverPacket.bpf.o with eng/gen-oracles.sh; do not edit it by hand.

typedef unsigned char u8;
typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_ARRAY 2
#define XDP_ABORTED 0
#define XDP_DROP 1

struct xdp_md
{
    u32 data;
    u32 data_end;
};

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

struct
{
    int (*type)[BPF_MAP_TYPE_ARRAY];
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} total __attribute__((section(".maps"), used));

__attribute__((section("xdp"), used)) int Run(struct xdp_md *ctx)
{
    u32 key = 0;
    u64 *slot = bpf_map_lookup_elem(&total, &key);
    if (!slot)
        return XDP_ABORTED;

    u8 *data = (u8 *)(long)ctx->data;
    u8 *end = (u8 *)(long)ctx->data_end;
    u64 sum = 0;
    for (u32 i = 0; i < 20; i++)
    {
        u8 *b = data + 14 + i;
        if (b + 1 > end)
            break;
        sum += *b;
    }

    *slot = sum;
    return XDP_DROP;
}
