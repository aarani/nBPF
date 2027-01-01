// A clang-built object that eng/interop-bpftool.sh links with each object of nBPF's compiler (bpftool gen object), libbpf's static linker: it has something in every
// section the two can share (maps, .rodata, .data, .bss, a subprogram in .text, programs, the license), a CO-RE relocation, and two kernel functions and two kernel
// variables that the compiler's fixtures use too, whose BTF the linker compares. Its other names are its own, so that no fixture has one of them.
//
// vmlinux.h is made from the pinned BTF (eng/vmlinux), which the compiler's fixtures take the kernel's types from too.
#define BPF_NO_KFUNC_PROTOTYPES
#include "vmlinux.h"
#include <bpf/bpf_helpers.h>
#include <bpf/bpf_core_read.h>

extern struct task_struct *bpf_task_from_pid(s32 pid) __ksym;
extern void bpf_task_release(struct task_struct *p) __ksym;
extern const struct rq runqueues __ksym;
extern const int bpf_prog_active __ksym;

struct {
    __uint(type, BPF_MAP_TYPE_HASH);
    __uint(max_entries, 8);
    __type(key, __u32);
    __type(value, __u64);
} partner_seen SEC(".maps");

const volatile __u32 partner_limit = 7;
__u32 partner_step = 1;
__u64 partner_runs;

static __noinline int partner_count(__u32 key)
{
    __u64 *count = bpf_map_lookup_elem(&partner_seen, &key);
    return count ? (int)*count : 0;
}

SEC("xdp")
int partner_program(struct xdp_md *ctx)
{
    struct task_struct *task = (void *)bpf_get_current_task();
    const struct rq *queue = bpf_per_cpu_ptr(&runqueues, 0);
    const int *active = bpf_this_cpu_ptr(&bpf_prog_active);
    bpf_printk("partner %d", BPF_CORE_READ(task, tgid));
    partner_runs += partner_step + (queue ? queue->cpu : 0) + *active;
    return partner_count(partner_limit) ? XDP_DROP : XDP_PASS;
}

SEC("syscall")
int partner_kfuncs(void *ctx)
{
    struct task_struct *task = bpf_task_from_pid(1);
    if (task)
        bpf_task_release(task);
    return 0;
}

char LICENSE[] SEC("license") = "GPL";
