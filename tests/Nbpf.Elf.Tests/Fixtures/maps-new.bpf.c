// Fixture for the map type tests: a user ring buffer a program drains (6.1).
// Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]

#define BPF_MAP_TYPE_USER_RINGBUF 31

static long (*bpf_dynptr_read)(void *dst, u32 len, const void *src, u32 offset, u64 flags) = (void *)201;
static long (*bpf_user_ringbuf_drain)(void *map, void *callback, void *ctx, u64 flags) = (void *)209;

struct bpf_dynptr
{
    u64 opaque[2];
} __attribute__((aligned(8)));

struct
{
    __uint(type, BPF_MAP_TYPE_USER_RINGBUF);
    __uint(max_entries, 4096);
} orders SEC(".maps");

u64 sum;     // of the values drained
u64 drained; // records drained

static long take(struct bpf_dynptr *record, void *ctx)
{
    u64 value = 0;
    if (bpf_dynptr_read(&value, sizeof(value), record, 0, 0) == 0)
    {
        sum += value;
        drained++;
    }
    return 0;
}

SEC("tc")
int drain(void *skb)
{
    bpf_user_ringbuf_drain(&orders, take, 0, 0);
    return 0;
}

char _license[] SEC("license") = "GPL";
