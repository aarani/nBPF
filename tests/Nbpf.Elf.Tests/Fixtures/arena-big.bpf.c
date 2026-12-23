// Fixture for the arena tests (6.9): a 3 GB arena with an __arena global, which before 7.0 has to be at the arena's start and from 7.0 is at its end,
// more than 2 GB in. 786432 pages is 3 GB where a page is 4 KB; the kernel refuses an arena over 4 GB, so this loads with 4 KB pages only.
// Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]
#define __arena __attribute__((address_space(1)))

#define BPF_MAP_TYPE_ARENA 33
#define BPF_F_MMAPABLE (1U << 10)

struct
{
    __uint(type, BPF_MAP_TYPE_ARENA);
    __uint(map_flags, BPF_F_MMAPABLE);
    __uint(max_entries, 786432); // pages
} arena SEC(".maps");

__arena u64 counter = 5;

SEC("tc")
int bump(void *skb)
{
    counter += 1;
    return 0;
}

char _license[] SEC("license") = "GPL";
