// Fixture for the uprobe attach tests: probes libc's getpgid() and counts calls that
// pass a magic pid, entry in hits[0] and returns of -1 in hits[1]. The test attaches it
// to the libc its own process has mapped and calls getpgid(magic) through P/Invoke: no
// process has that pid, so the call fails (returns -1), and nothing else passes it, so
// the entry count is exact. Returns of -1 are any failed getpgid, a lower bound.
//
// A uprobe's context is the user process's registers at the probed instruction, so at
// a function's entry the first argument is in its register, and at a uretprobe the
// return value is. Register offsets in struct pt_regs differ per architecture (x86-64:
// di is slot 14, ax slot 10; arm64: x0 is slot 0 for both), so there is one program per
// architecture, and the test picks the one for its machine. The sections are plain
// "uprobe"/"uretprobe": libc's path differs between machines, so the test names it.
//
// The magic differs from the tracepoint and kprobe tests' ones: those classes call
// getpgid too, in parallel with this one.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit uprobe-count.bpf.o by hand.
// Built with -mcpu=v2 so the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned int u32;
typedef unsigned long long u64;

#define MAGIC_PID 0x6E425055 // "nBPU": above any pid_max, so getpgid fails with ESRCH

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

static __attribute__((always_inline)) void bump(u32 slot)
{
    u64 *count = bpf_map_lookup_elem(&hits, &slot);
    if (count)
        __sync_fetch_and_add(count, 1);
}

__attribute__((section("uprobe"), used))
int getpgid_entry_x64(u64 *regs)
{
    if ((u32)regs[X64_DI] == MAGIC_PID)
        bump(0);
    return 0;
}

__attribute__((section("uretprobe"), used))
int getpgid_return_x64(u64 *regs)
{
    if ((int)regs[X64_AX] == -1)
        bump(1);
    return 0;
}

__attribute__((section("uprobe"), used))
int getpgid_entry_arm64(u64 *regs)
{
    if ((u32)regs[ARM64_X0] == MAGIC_PID)
        bump(0);
    return 0;
}

__attribute__((section("uretprobe"), used))
int getpgid_return_arm64(u64 *regs)
{
    if ((int)regs[ARM64_X0] == -1)
        bump(1);
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
