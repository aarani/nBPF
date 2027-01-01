// Oracle for tests/Nbpf.Compiler.Fixtures/TcClassifier.cs: the same classifier, built by clang. The C# compiler's output is compared against this one
// (docs/testing/compiler-tests.md), in a kernel and by size and time, so keep the two equivalent. Names match the C# on purpose: map `seen`, program `Classify`.
//
// Self-contained like the other oracles: no vmlinux.h, no kernel headers. Regenerate TcClassifier.bpf.o with eng/gen-oracles.sh; do not edit it by hand.

typedef unsigned char u8;
typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_MAP_TYPE_ARRAY 2
#define TC_ACT_OK 0
#define TC_ACT_SHOT 2

struct __sk_buff
{
    u32 pad[19]; // len .. tc_classid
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
} seen __attribute__((section(".maps"), used));

__attribute__((section("tc"), used)) int Classify(struct __sk_buff *ctx)
{
    u32 key = 0;
    u64 *count = bpf_map_lookup_elem(&seen, &key);
    if (!count)
        return TC_ACT_OK;

    u8 *data = (u8 *)(long)ctx->data;
    u8 *end = (u8 *)(long)ctx->data_end;
    if (data + 1 > end)
        return TC_ACT_OK;

    *count += 1;
    return *data == 0xFF ? TC_ACT_SHOT : TC_ACT_OK;
}
