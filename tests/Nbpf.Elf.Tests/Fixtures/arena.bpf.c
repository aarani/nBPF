// Fixture for the arena tests (6.9): an __arena global the host reads and a program bumps, and pages a program allocates, whose address it leaves in a
// global for the host. Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]
#define __ksym __attribute__((section(".ksyms")))
#define __arena __attribute__((address_space(1)))

#define BPF_MAP_TYPE_ARENA 33
#define BPF_F_MMAPABLE (1U << 10)

struct
{
    __uint(type, BPF_MAP_TYPE_ARENA);
    __uint(map_flags, BPF_F_MMAPABLE);
    __uint(max_entries, 16); // pages
} arena SEC(".maps");

extern void __arena *bpf_arena_alloc_pages(void *map, void __arena *addr, u32 page_cnt, int node_id, u64 flags) __ksym;

__arena u64 counter = 5;

u64 page_address; // where the allocated page is, for the host

SEC("tc")
int bump(void *skb)
{
    counter += 1;
    return 0;
}

// Allocating can sleep, so this is a sleepable program. The kernel has a function for tests that such a program may hook, which a test run calls.
SEC("fentry.s/bpf_fentry_test1")
int allocate(void *ctx)
{
    if (page_address)
        return 0;
    u64 __arena *page = bpf_arena_alloc_pages(&arena, 0, 1, -1, 0);
    if (page)
    {
        page[0] = 0x6e627066;
        page_address = (u64)page;
    }
    return 0;
}

char _license[] SEC("license") = "GPL";
