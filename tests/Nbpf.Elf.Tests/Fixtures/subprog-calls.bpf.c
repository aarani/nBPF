// Fixture for the BTF tests: what the loader has to get right to load an object with its BTF.
//   - calls between static functions of .text, which clang writes without a relocation, and a global
//     function, which a kernel from 5.6 verifies on its own once it has its BTF;
//   - several globals in one section, whose offsets clang leaves to the symbol table;
//   - a map that takes BTF types (hash) and one that refuses them (queue).
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers. Built with -mcpu=v2
// so that it loads on 5.4. Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __noinline __attribute__((noinline))
#define __uint(name, val) int(*name)[val]
#define __type(name, val) typeof(val) *name

#define BPF_MAP_TYPE_HASH 1
#define BPF_MAP_TYPE_QUEUE 22

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

struct xdp_md
{
    u32 data;
    u32 data_end;
};

struct stats
{
    u64 calls;
    u64 bytes;
};

struct
{
    __uint(type, BPF_MAP_TYPE_HASH);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, struct stats);
} counts SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_QUEUE);
    __uint(max_entries, 4);
    __type(value, u32);
} pending SEC(".maps");

const volatile u32 first = 1;
const volatile u32 second = 2;
static const volatile u64 third = 3;
volatile u32 step = 5; // .data
volatile u64 total;    // .bss

// The volatile locals keep clang from folding the calls away.
static __noinline int leaf(int a)
{
    volatile int v = a;
    return v * 3;
}

static __noinline int mid(int a)
{
    volatile int v = a;
    return leaf(v) + leaf(v + 1); // static to static: no relocation
}

__noinline int global_fn(int a)
{
    volatile int v = a;
    return mid(v) + 1;
}

// Returns (6 * length + 4) + 9 + second, and adds step + third to total.
SEC("xdp")
int subprog_calls(struct xdp_md *ctx)
{
    int length = (long)ctx->data_end - (long)ctx->data;
    u32 key = 0;
    struct stats *seen = bpf_map_lookup_elem(&counts, &key);
    if (seen)
        seen->calls += 1;

    total += step + third;
    return global_fn(length) + mid(first) + second;
}

char LICENSE[] SEC("license") = "GPL";
