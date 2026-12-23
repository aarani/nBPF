// Fixture for the lightweight tunnel attach tests: one program for each hook of a route, each counting in its own slot of "seen" (0 lwt_in,
// 1 lwt_out, 2 lwt_xmit) what it lets through.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit lwt.bpf.o by hand.
// Built with -mcpu=v2 so that it loads on 5.4.

typedef unsigned int u32;
typedef unsigned long long u64;

#define BPF_OK 0

struct __sk_buff; // never read

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[3];
} seen __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

static __attribute__((always_inline)) int count(u32 slot)
{
    u64 *value = bpf_map_lookup_elem(&seen, &slot);
    if (value)
        __sync_fetch_and_add(value, 1);
    return BPF_OK;
}

__attribute__((section("lwt_in"), used)) int route_in(struct __sk_buff *skb)
{
    return count(0);
}

__attribute__((section("lwt_out"), used)) int route_out(struct __sk_buff *skb)
{
    return count(1);
}

__attribute__((section("lwt_xmit"), used)) int route_xmit(struct __sk_buff *skb)
{
    return count(2);
}

char _license[] __attribute__((section("license"), used)) = "GPL";
