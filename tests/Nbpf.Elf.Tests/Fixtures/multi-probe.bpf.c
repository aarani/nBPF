// Fixture for the kprobe_multi and uprobe_multi attach tests: each program counts its calls made by the test's named thread. The kprobe
// programs probe the getpgid system call (the pattern matches its wrappers on any architecture), the uprobe programs the nbpf_multi_*
// functions of usdt-target.so.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers. Regenerate with eng/gen-fixtures.sh — do not edit
// multi-probe.bpf.o by hand. Built with -mcpu=v2 so that the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned int u32;
typedef unsigned long long u64;

static long (*bpf_get_current_comm)(void *buf, u32 size) = (void *)16;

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

u64 kernel_entries;
u64 kernel_returns;
u64 user_entries;
u64 user_returns;

#define COUNT(counter)                                      \
    do                                                      \
    {                                                       \
        if (from_target())                                  \
            __sync_fetch_and_add(&counter, 1);              \
    } while (0)

__attribute__((section("kprobe.multi/__*_sys_getpgid"), used)) int kernel_entry(void *ctx)
{
    COUNT(kernel_entries);
    return 0;
}

__attribute__((section("kretprobe.multi/__*_sys_getpgid"), used)) int kernel_return(void *ctx)
{
    COUNT(kernel_returns);
    return 0;
}

__attribute__((section("uprobe.multi"), used)) int user_entry(void *ctx)
{
    COUNT(user_entries);
    return 0;
}

__attribute__((section("uretprobe.multi"), used)) int user_return(void *ctx)
{
    COUNT(user_returns);
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
