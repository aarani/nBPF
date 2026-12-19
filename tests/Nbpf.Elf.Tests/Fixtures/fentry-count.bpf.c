// Fixture for the fentry/fexit tests: counts calls to the kernel's bpf_fentry_test1,
// on entry (hits[0]) and on return (hits[1]).
//
// bpf_fentry_test1(int a) { return a + 1; } lives in net/bpf/test_run.c for exactly
// this: BPF_PROG_TEST_RUN of an fentry/fexit program calls it once, with a = 1, so a
// test can trigger the traced function on demand and know the exact count. Its name is
// the same on every architecture, unlike the syscall wrappers the kprobe fixture needs.
//
// A tracing program's context is the traced function's arguments as an array of u64,
// with the return value after them for fexit. The kernel checks every access against
// the function's BTF prototype, which is why these programs are loaded for one
// specific function, found in the running kernel's BTF.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit fentry-count.bpf.o by hand.
// Built with -mcpu=v2 like the others, though fentry needs 5.5+ anyway.

typedef unsigned int u32;
typedef unsigned long long u64;

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[2];
} hits __attribute__((section(".maps"), used));

// Helpers are ordinary function pointers at fixed helper ids, exactly as
// bpf_helper_defs.h declares them.
static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

static __attribute__((always_inline)) void bump(u32 slot)
{
    u64 *count = bpf_map_lookup_elem(&hits, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
}

// ctx[0] is the int argument a.
__attribute__((section("fentry/bpf_fentry_test1"), used))
int count_entry(u64 *ctx)
{
    if ((int)ctx[0] == 1)
        bump(0);
    return 0;
}

// ctx[0] is a again, ctx[1] the return value a + 1.
__attribute__((section("fexit/bpf_fentry_test1"), used))
int count_exit(u64 *ctx)
{
    if ((int)ctx[0] == 1 && (int)ctx[1] == 2)
        bump(1);
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
