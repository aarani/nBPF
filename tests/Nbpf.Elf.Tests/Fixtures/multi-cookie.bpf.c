// Fixture for the attach cookie tests of the multi-probe attachments: each hit adds its cookie (bpf_get_attach_cookie, Linux 5.15) to a sum.
// Apart from multi-probe.bpf.c because a kernel without the helper loads neither program.
//
// Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh — do not edit multi-cookie.bpf.o by hand.

typedef unsigned int u32;
typedef unsigned long long u64;

static u64 (*bpf_get_current_pid_tgid)(void) = (void *)14;
static u64 (*bpf_get_attach_cookie)(void *ctx) = (void *)174;

u32 target_pid;
u64 kernel_cookies;
u64 user_cookies;

__attribute__((section("kprobe.multi"), used)) int kernel_cookie(void *ctx)
{
    if (bpf_get_current_pid_tgid() >> 32 == target_pid)
        __sync_fetch_and_add(&kernel_cookies, bpf_get_attach_cookie(ctx));
    return 0;
}

__attribute__((section("uprobe.multi"), used)) int user_cookie(void *ctx)
{
    if (bpf_get_current_pid_tgid() >> 32 == target_pid)
        __sync_fetch_and_add(&user_cookies, bpf_get_attach_cookie(ctx));
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
