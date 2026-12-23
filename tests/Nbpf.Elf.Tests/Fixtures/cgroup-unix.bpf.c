// Fixture for the tests of the cgroup hooks on unix sockets (Linux 6.7). deny_connect refuses every unix socket connect in the cgroup, which
// only the test is in; the others allow and count. hits[0] counts the connects refused, hits[1] the calls of the others.
//
// Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh — do not edit cgroup-unix.bpf.o by hand. Built with -mcpu=v2.

typedef unsigned int u32;
typedef unsigned long long u64;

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

__attribute__((section("cgroup/connect_unix"), used)) int deny_connect(void *ctx)
{
    bump(0);
    return 0;
}

__attribute__((section("cgroup/sendmsg_unix"), used)) int count_sendmsg(void *ctx)
{
    bump(1);
    return 1;
}

__attribute__((section("cgroup/recvmsg_unix"), used)) int count_recvmsg(void *ctx)
{
    bump(1);
    return 1;
}

__attribute__((section("cgroup/getpeername_unix"), used)) int count_getpeername(void *ctx)
{
    bump(1);
    return 1;
}

__attribute__((section("cgroup/getsockname_unix"), used)) int count_getsockname(void *ctx)
{
    bump(1);
    return 1;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
