// Fixture for the CO-RE relocation kinds and instruction forms the other CO-RE fixtures do not have, for the differential oracle
// (docs/testing/testing-strategy.md). It is relocated, never loaded. Self-contained like the others: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit core-relos.bpf.o by hand.
//
//   direct loads           __state is narrowed (unsigned long here, unsigned int in the kernel), pid cannot be (a signed long here),
//                          and comm is read one element at a time
//   an array and a pointer comm[1] and real_parent, loaded through a BTF pointer
//   TYPE_ID_LOCAL/TARGET   and ENUMVAL_VALUE, which clang writes as two-slot ld_imm64
//   TYPE_MATCHES           the strict type comparison
//   subprograms            handle_exec calls read_left and read_right, and read_left calls read_leaf, so that the order they are
//                          appended in shows

typedef unsigned int u32;
typedef unsigned long long u64;

#define __noinline __attribute__((noinline))

struct list_head {
    struct list_head *next;
    struct list_head *prev;
} __attribute__((preserve_access_index));

struct task_struct {
    unsigned long __state;
    long pid;
    int tgid;
    char comm[16];
    struct task_struct *real_parent;
    struct list_head tasks;
} __attribute__((preserve_access_index));

// Local values that are not the kernel's: ENUMVAL relocations find them by name.
enum bpf_map_type {
    BPF_MAP_TYPE_HASH = 100,
    BPF_MAP_TYPE_RINGBUF = 101,
};

static struct task_struct *(*bpf_get_current_task_btf)(void) = (void *)158;

u64 results[16];

static __noinline int read_leaf(struct task_struct *task)
{
    return task->tgid;
}

static __noinline int read_left(struct task_struct *task)
{
    return read_leaf(task) + task->comm[1];
}

static __noinline int read_right(struct task_struct *task)
{
    return __builtin_preserve_field_info(task->tgid, 3) + __builtin_preserve_field_info(task->comm, 1);
}

__attribute__((section("raw_tp/sys_enter"), used))
int handle_exec(void *ctx)
{
    struct task_struct *task = bpf_get_current_task_btf();

    results[0] = task->__state;
    results[1] = task->pid;
    results[2] = read_left(task) + read_right(task);
    results[3] = (u64)task->real_parent->tasks.next;

    results[4] = __builtin_btf_type_id(*(struct list_head *)0, 0);
    results[5] = __builtin_btf_type_id(*(struct list_head *)0, 1);
    results[6] = __builtin_preserve_type_info(*(struct list_head *)0, 2);

    results[7] = __builtin_preserve_enum_value(*(enum bpf_map_type *)BPF_MAP_TYPE_HASH, 1);
    if (__builtin_preserve_enum_value(*(enum bpf_map_type *)BPF_MAP_TYPE_RINGBUF, 0))
        results[8] = __builtin_preserve_enum_value(*(enum bpf_map_type *)BPF_MAP_TYPE_RINGBUF, 1);

    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
