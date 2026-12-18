// Fixture for the tracepoint attach tests: counts getpgid(pid) calls that pass one
// particular pid. The test writes a magic number into `magic`, attaches, calls
// getpgid(magic) a known number of times and expects exactly that many hits. No
// process has that pid, so each call fails harmlessly with ESRCH, and nothing else on
// the machine passes it, so nothing else is counted.
//
// The filter is the syscall's argument rather than the caller's thread id on purpose:
// tests run in containers, whose PID namespace gives the test a different id from the
// root-namespace one bpf_get_current_pid_tgid() reports. The namespace-aware helper
// arrived in 5.7, and this object has to load on 5.4.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit tracepoint-count.bpf.o by hand.
// Built with -mcpu=v2, like xdp-drop, so the increment stays a plain atomic add that
// 5.4 accepts. No ring buffer either (5.8+).

typedef unsigned int u32;
typedef unsigned long long u64;

// What a syscalls/sys_enter_* tracepoint hands its program: the common trace_entry
// header (8 bytes), the syscall number, then the six arguments.
struct syscall_enter
{
    u64 common;
    int nr;
    int pad;
    u64 args[6];
};

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} magic __attribute__((section(".maps"), used));

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} hits __attribute__((section(".maps"), used));

// Helpers are ordinary function pointers at fixed helper ids, exactly as
// bpf_helper_defs.h declares them.
static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

__attribute__((section("tracepoint/syscalls/sys_enter_getpgid"), used))
int count_getpgid(struct syscall_enter *ctx)
{
    u32 key = 0;

    u64 *wanted = bpf_map_lookup_elem(&magic, &key);
    if (!wanted || *wanted == 0 || ctx->args[0] != *wanted)
        return 0;

    u64 *count = bpf_map_lookup_elem(&hits, &key);
    if (count)
        __sync_fetch_and_add(count, 1);
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
