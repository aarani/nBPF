// Fixture for the SRv6 End.BPF attach test: it counts the packets that reach its route. An object of its own, because a kernel without
// CONFIG_IPV6_SEG6_BPF does not load it.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit lwt-seg6local.bpf.o by hand.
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
    int (*max_entries)[1];
} seen __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

__attribute__((section("lwt_seg6local"), used)) int end_bpf(struct __sk_buff *skb)
{
    u32 slot = 0;
    u64 *value = bpf_map_lookup_elem(&seen, &slot);
    if (value)
        __sync_fetch_and_add(value, 1);
    return BPF_OK;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
