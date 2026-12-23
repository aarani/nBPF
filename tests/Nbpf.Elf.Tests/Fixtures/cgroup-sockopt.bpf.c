// Fixture for the cgroup_sockopt tests (Linux 5.3; apart from cgroup-newer.bpf.c so that 5.4 loads it). Each program acts only on a socket
// option level of its own, which the kernel does not know, and counts what it acted on in hits[]:
//
//   slot  program         hook               acts on
//   0     own_getsockopt  cgroup/getsockopt  getsockopt(2) at level 0x6E42: answers 42
//   1     own_setsockopt  cgroup/setsockopt  setsockopt(2) at level 0x6E42: takes it, or refuses the value 13
//
// Self-contained like the other fixtures: the context struct is the uapi one. Regenerate with eng/gen-fixtures.sh — do not edit
// cgroup-sockopt.bpf.o by hand. Built with -mcpu=v2 so that the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned char u8;
typedef unsigned int u32;
typedef unsigned long long u64;

#define OWN_LEVEL 0x6E42
#define ANSWER 42
#define REFUSED 13

struct bpf_sockopt
{
    __extension__ union { void *sk; u64 sk_; };
    __extension__ union { void *optval; u64 optval_; };
    __extension__ union { void *optval_end; u64 optval_end_; };
    int level;
    int optname;
    volatile int optlen; // the kernel takes 4-byte writes only: keep them apart
    volatile int retval;
};

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[2];
} hits __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

static __attribute__((always_inline)) void bump(u32 slot)
{
    u64 *count = bpf_map_lookup_elem(&hits, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
}

__attribute__((section("cgroup/getsockopt"), used)) int own_getsockopt(struct bpf_sockopt *ctx)
{
    u8 *value = ctx->optval;
    if (ctx->level != OWN_LEVEL)
        return 1;
    if ((void *)(value + 4) > ctx->optval_end)
        return 0;
    *(int *)value = ANSWER;
    ctx->optlen = 4;
    ctx->retval = 0; // the kernel knows no such level and failed: this takes its place
    bump(0);
    return 1;
}

__attribute__((section("cgroup/setsockopt"), used)) int own_setsockopt(struct bpf_sockopt *ctx)
{
    u8 *value = ctx->optval;
    if (ctx->level != OWN_LEVEL)
        return 1;
    bump(1);
    if ((void *)(value + 4) > ctx->optval_end || *(int *)value == REFUSED)
        return 0; // EPERM
    ctx->optlen = -1; // handled here: the kernel does nothing more
    return 1;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
