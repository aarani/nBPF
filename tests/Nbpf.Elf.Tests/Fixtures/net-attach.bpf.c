// Fixture for the tests of the loader's attachments on sockmaps, sockets, cgroups and the flow dissector. Each program counts in its own slot of
// "seen" what the test can see it by: 0 cgroup/skb, 1 and 2 the two sk_msg programs (one takes the other's place on the map), 3 the verdict of the
// bare sk_skb section, whose part of the sockmap is named where it is attached.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit net-attach.bpf.o by hand.
// Built with -mcpu=v2 so that it loads on 5.4.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SK_PASS 1
#define BPF_OK 0

// Only the field read here.
struct __sk_buff
{
    u32 len;
};

struct sk_msg_md;

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[4];
} seen __attribute__((section(".maps"), used));

struct
{
    int (*type)[15]; // BPF_MAP_TYPE_SOCKMAP
    u32 *key;
    u32 *value;
    int (*max_entries)[2];
} sockets __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

static __attribute__((always_inline)) void count(u32 slot)
{
    u64 *value = bpf_map_lookup_elem(&seen, &slot);
    if (value)
        __sync_fetch_and_add(value, 1);
}

__attribute__((section("cgroup/skb"), used)) int either_direction(struct __sk_buff *skb)
{
    count(0);
    return 1;
}

__attribute__((section("sk_msg"), used)) int first_message(struct sk_msg_md *msg)
{
    count(1);
    return SK_PASS;
}

__attribute__((section("sk_msg"), used)) int second_message(struct sk_msg_md *msg)
{
    count(2);
    return SK_PASS;
}

__attribute__((section("sk_skb"), used)) int whole_message(struct __sk_buff *skb)
{
    return skb->len;
}

__attribute__((section("sk_skb"), used)) int pass_message(struct __sk_buff *skb)
{
    count(3);
    return SK_PASS;
}

// As a reuseport selector, what a socket filter returns is the index of the socket in the group.
__attribute__((section("socket"), used)) int second_socket(struct __sk_buff *skb)
{
    return 1;
}

__attribute__((section("flow_dissector"), used)) int dissect(struct __sk_buff *skb)
{
    return BPF_OK;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
