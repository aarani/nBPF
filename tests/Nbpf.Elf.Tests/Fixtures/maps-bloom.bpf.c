// Fixture for the map type tests: a bloom filter (5.16) a program asks and adds to.
// Self-contained like the other fixtures. Built with -mcpu=v2. Regenerate with eng/gen-fixtures.sh.

typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]
#define __type(name, val) typeof(val) *name
#define __ulong(name, val) enum { name##_value = val } name

#define BPF_MAP_TYPE_BLOOM_FILTER 30

static long (*bpf_map_push_elem)(void *map, const void *value, u64 flags) = (void *)87;
static long (*bpf_map_peek_elem)(void *map, void *value) = (void *)89;

struct
{
    __uint(type, BPF_MAP_TYPE_BLOOM_FILTER);
    __uint(max_entries, 128);
    __type(value, u64);
    __ulong(map_extra, 3);
} seen SEC(".maps");

u64 probe;    // the value the next run asks the filter about
u64 found;    // and what it answered: 1 when it may be there
u64 addition; // a value the next run adds

SEC("tc")
int bloom(void *skb)
{
    u64 value = probe;
    found = bpf_map_peek_elem(&seen, &value) == 0;
    if (addition)
    {
        value = addition;
        bpf_map_push_elem(&seen, &value, 0);
    }
    return 0;
}

char _license[] SEC("license") = "GPL";
