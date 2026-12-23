// Fixture for the struct_ops loader tests: a TCP congestion control as clang writes one, in both sections libbpf reads, .struct_ops and
// .struct_ops.link. Both variables name the same programs, each of which counts its calls in "calls": init in slot 0, ssthresh in slot 1.
//
// The structure is a partial declaration of the kernel's tcp_congestion_ops, the members this object sets and no more, in another order than
// the kernel's: a loader matches them by name. A struct_ops program's context is the member's arguments as an array of u64.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit struct-ops.bpf.o by hand. Built with -mcpu=v2 like the others.

typedef unsigned int u32;
typedef unsigned long long u64;

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[2];
} calls __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

static __attribute__((always_inline)) void bump(u32 slot)
{
    u64 *count = bpf_map_lookup_elem(&calls, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
}

struct sock;

struct tcp_congestion_ops
{
    char name[16];
    void (*init)(struct sock *sk);
    u32 (*ssthresh)(struct sock *sk);
    void (*cong_avoid)(struct sock *sk, u32 ack, u32 acked);
    u32 (*undo_cwnd)(struct sock *sk);
};

__attribute__((section("struct_ops/clang_init"), used))
void clang_init(u64 *ctx)
{
    bump(0);
}

__attribute__((section("struct_ops"), used))
u32 clang_ssthresh(u64 *ctx)
{
    bump(1);
    return 2;
}

__attribute__((section("struct_ops"), used))
void clang_cong_avoid(u64 *ctx)
{
}

__attribute__((section("struct_ops"), used))
u32 clang_undo(u64 *ctx)
{
    return 2;
}

// Named by no structure, so there is nothing to load it for.
__attribute__((section("struct_ops"), used))
void clang_unused(u64 *ctx)
{
}

__attribute__((section(".struct_ops"), used))
struct tcp_congestion_ops by_map = {
    .name = "nbpf_clang",
    .init = (void *)clang_init,
    .ssthresh = (void *)clang_ssthresh,
    .cong_avoid = (void *)clang_cong_avoid,
    .undo_cwnd = (void *)clang_undo,
};

__attribute__((section(".struct_ops.link"), used))
struct tcp_congestion_ops by_link = {
    .name = "nbpf_clang_link",
    .init = (void *)clang_init,
    .ssthresh = (void *)clang_ssthresh,
    .cong_avoid = (void *)clang_cong_avoid,
    .undo_cwnd = (void *)clang_undo,
};

char _license[] __attribute__((section("license"), used)) = "GPL";
