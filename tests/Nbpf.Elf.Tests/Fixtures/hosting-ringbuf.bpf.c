// Fixture for the ring buffer of the hosting package's tests: on_getpgid writes an event to a ring buffer of one page for each getpgid(pid) call that passes
// the pid in `magic`, and counts in `lost` the ones that did not fit, which is all that says how many a ring buffer lost. Ring buffers are from Linux 5.8.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit hosting-ringbuf.bpf.o by hand.

typedef unsigned int u32;
typedef unsigned long long u64;

struct syscall_enter
{
    u64 common;
    int nr;
    int pad;
    u64 args[6];
};

struct event
{
    u32 argument;
    u32 sequence;
};

struct
{
    int (*type)[27]; // BPF_MAP_TYPE_RINGBUF
    int (*max_entries)[4096];
} ring __attribute__((section(".maps"), used));

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[1];
} magic __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_ringbuf_output)(void *ringbuf, void *data, u64 size, u64 flags) = (void *)130;

u64 written;
u64 lost;

__attribute__((section("tracepoint/syscalls/sys_enter_getpgid"), used)) int on_getpgid(struct syscall_enter *ctx)
{
    u32 key = 0;

    u64 *wanted = bpf_map_lookup_elem(&magic, &key);
    if (!wanted || *wanted == 0 || ctx->args[0] != *wanted)
        return 0;

    __sync_fetch_and_add(&written, 1); // -mcpu=v2 has no atomic that returns what was there
    struct event event = { .argument = (u32)ctx->args[0], .sequence = (u32)written };
    if (bpf_ringbuf_output(&ring, &event, sizeof(event), 0))
        __sync_fetch_and_add(&lost, 1);
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
