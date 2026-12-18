// Fixture for the kprobe attach tests: probes the getpgid() syscall's entry and return
// and counts calls that pass a magic pid, as tracepoint-count.bpf.c does for the
// syscalls/sys_enter_getpgid tracepoint. hits[0] counts entries whose pid argument is
// the magic one (exact: nothing else passes it). hits[1] counts returns of -ESRCH, which
// is what getpgid(magic) returns (at least the test's calls; rarely anything else).
//
// The probe point is the syscall's wrapper, __x64_sys_getpgid or __arm64_sys_getpgid
// (4.17+ x86-64, 4.19+ arm64). The wrapper's only argument is a pointer to the
// caller's saved registers, so the program reads that pointer from its own context,
// then the real argument through it with bpf_probe_read_kernel. 5.4 lacks that helper
// (5.5), and the loader's fallback rewrites it to bpf_probe_read. Register offsets in
// struct pt_regs differ per architecture, so there is one program per architecture,
// each in the section that names its wrapper: AttachKprobe() from the section works
// on either, and the test picks the one for the machine it runs on.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit kprobe-count.bpf.o by hand.
// Built with -mcpu=v2 so the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned int u32;
typedef unsigned long long u64;

#define MAGIC_PID 0x6E425046 // "nBPF": above any pid_max, so getpgid fails with ESRCH
#define ESRCH 3

// struct pt_regs, as u64 slots. x86-64: r15 r14 r13 r12 bp bx r11 r10 r9 r8 ax cx dx
// si di ..., so ax (the return value) is slot 10 and di (the first argument) slot 14.
// arm64: regs[0] is both the first argument and the return value.
#define X64_AX 10
#define X64_DI 14
#define ARM64_X0 0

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
static long (*bpf_probe_read_kernel)(void *dst, u32 size, const void *src) = (void *)113;

static __attribute__((always_inline)) void bump(u32 slot)
{
    u64 *count = bpf_map_lookup_elem(&hits, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
}

// The wrapper's argument: the caller's saved pt_regs. Read their first-argument slot.
static __attribute__((always_inline)) int count_entry(u64 user_regs, u32 arg_slot)
{
    u64 pid = 0;
    if (bpf_probe_read_kernel(&pid, sizeof(pid), (void *)(user_regs + arg_slot * 8)))
        return 0;
    if ((u32)pid == MAGIC_PID)
        bump(0);
    return 0;
}

static __attribute__((always_inline)) int count_return(long ret)
{
    if (ret == -ESRCH)
        bump(1);
    return 0;
}

__attribute__((section("kprobe/__x64_sys_getpgid"), used))
int getpgid_entry_x64(u64 *regs)
{
    return count_entry(regs[X64_DI], X64_DI);
}

__attribute__((section("kretprobe/__x64_sys_getpgid"), used))
int getpgid_return_x64(u64 *regs)
{
    return count_return((long)regs[X64_AX]);
}

__attribute__((section("kprobe/__arm64_sys_getpgid"), used))
int getpgid_entry_arm64(u64 *regs)
{
    return count_entry(regs[ARM64_X0], ARM64_X0);
}

__attribute__((section("kretprobe/__arm64_sys_getpgid"), used))
int getpgid_return_arm64(u64 *regs)
{
    return count_return((long)regs[ARM64_X0]);
}

char _license[] __attribute__((section("license"), used)) = "GPL";
