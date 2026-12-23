// Fixture for the tests of the cgroup hooks Linux 5.4 does not have (getsockname and getpeername 5.8, sock_release 5.9).
// Each program acts only on a port of its own, and counts what it acted on in hits[]:
//
//   slot  program             hook                 acts on
//   0     show_sockname4      cgroup/getsockname4  getsockname(2) of a socket on port 13149: shown as 13150
//   1     show_peername4      cgroup/getpeername4  getpeername(2) of a connection to port 13151: shown as 13152
//   2     count_release       cgroup/sock_release  the release of a socket marked 0x6E42 (SO_MARK)
//
// show_sockname6 and show_peername6 do what their IPv4 twins do, for ::1.
//
// Self-contained like the other fixtures: the context structs are the leading fields of the uapi ones. Regenerate with eng/gen-fixtures.sh —
// do not edit cgroup-newer.bpf.o by hand. Built with -mcpu=v2 so that the increments stay plain atomic adds.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SOCKNAME_REAL 13149
#define SOCKNAME_SHOWN 13150
#define PEERNAME_REAL 13151
#define PEERNAME_SHOWN 13152
#define RELEASED_MARK 0x6E42

#define bpf_htons(x) ((u32)__builtin_bswap16(x))

struct bpf_sock_addr
{
    u32 user_family;
    u32 user_ip4;
    u32 user_ip6[4];
    u32 user_port;
};

struct bpf_sock
{
    u32 bound_dev_if;
    u32 family;
    u32 type;
    u32 protocol;
    u32 mark;
    u32 priority;
};

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[3];
} hits __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

static __attribute__((always_inline)) void bump(u32 slot)
{
    u64 *count = bpf_map_lookup_elem(&hits, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
}

static __attribute__((always_inline)) void show(struct bpf_sock_addr *ctx, u32 slot, u32 real, u32 shown)
{
    if (ctx->user_port == bpf_htons(real))
    {
        ctx->user_port = bpf_htons(shown);
        bump(slot);
    }
}

__attribute__((section("cgroup/getsockname4"), used)) int show_sockname4(struct bpf_sock_addr *ctx)
{
    show(ctx, 0, SOCKNAME_REAL, SOCKNAME_SHOWN);
    return 1;
}

__attribute__((section("cgroup/getsockname6"), used)) int show_sockname6(struct bpf_sock_addr *ctx)
{
    show(ctx, 0, SOCKNAME_REAL, SOCKNAME_SHOWN);
    return 1;
}

__attribute__((section("cgroup/getpeername4"), used)) int show_peername4(struct bpf_sock_addr *ctx)
{
    show(ctx, 1, PEERNAME_REAL, PEERNAME_SHOWN);
    return 1;
}

__attribute__((section("cgroup/getpeername6"), used)) int show_peername6(struct bpf_sock_addr *ctx)
{
    show(ctx, 1, PEERNAME_REAL, PEERNAME_SHOWN);
    return 1;
}

__attribute__((section("cgroup/sock_release"), used)) int count_release(struct bpf_sock *ctx)
{
    if (ctx->mark == RELEASED_MARK) // a release hook may not read the socket's port
        bump(2);
    return 1;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
