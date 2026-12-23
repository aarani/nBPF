// Fixture for the attach cookie tests of the multi-probe attachments: each hit adds its cookie (bpf_get_attach_cookie, Linux 5.15) to a sum.
// Apart from multi-probe.bpf.c because a kernel without the helper loads neither program.
//
// Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh — do not edit multi-cookie.bpf.o by hand.

typedef unsigned int u32;
typedef unsigned long long u64;

static long (*bpf_get_current_comm)(void *buf, u32 size) = (void *)16;
static u64 (*bpf_get_attach_cookie)(void *ctx) = (void *)174;

// The calls counted are those of the thread the test names (its comm): bpf_get_current_pid_tgid would give the root PID namespace's ids, which a
// test in a container does not see.
u64 target_comm_low;
u64 target_comm_high;

static __inline__ __attribute__((always_inline)) int from_target(void)
{
    u64 comm[2] = {0, 0};

    bpf_get_current_comm(comm, sizeof(comm));
    return comm[0] == target_comm_low && comm[1] == target_comm_high;
}

u64 kernel_cookies;
u64 user_cookies;

__attribute__((section("kprobe.multi"), used)) int kernel_cookie(void *ctx)
{
    if (from_target())
        __sync_fetch_and_add(&kernel_cookies, bpf_get_attach_cookie(ctx));
    return 0;
}

__attribute__((section("uprobe.multi"), used)) int user_cookie(void *ctx)
{
    if (from_target())
        __sync_fetch_and_add(&user_cookies, bpf_get_attach_cookie(ctx));
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
