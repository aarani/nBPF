// SPDX-License-Identifier: GPL-2.0
// A libbpf-style tracing object: a tracepoint, and a kprobe written with BPF_KPROBE, both counting into an array map, and a CO-RE read of a
// task_struct field checked against what the helper says. Built with libbpf's headers and the running kernel's vmlinux.h, loaded by nBPF's loader.
#include "vmlinux.h"
#include <bpf/bpf_helpers.h>
#include <bpf/bpf_tracing.h>
#include <bpf/bpf_core_read.h>

const volatile __u32 magic_pid = 0x6E425047;

struct {
	__uint(type, BPF_MAP_TYPE_ARRAY);
	__uint(max_entries, 4);
	__type(key, __u32);
	__type(value, __u64);
} counts SEC(".maps");

static __always_inline void bump(__u32 slot)
{
	__u64 *value = bpf_map_lookup_elem(&counts, &slot);
	if (value)
		__sync_fetch_and_add(value, 1);
}

SEC("tracepoint/syscalls/sys_enter_getpgid")
int on_getpgid(struct trace_event_raw_sys_enter *ctx)
{
	if ((__u32)ctx->args[0] != magic_pid)
		return 0;

	bump(0);

	struct task_struct *task = (struct task_struct *)bpf_get_current_task();
	if (BPF_CORE_READ(task, tgid) == (bpf_get_current_pid_tgid() >> 32))
		bump(1);

	return 0;
}

SEC("kprobe/do_sys_openat2")
int BPF_KPROBE(on_open, int dfd)
{
	if (dfd == -100)
		bump(2);

	return 0;
}

char LICENSE[] SEC("license") = "GPL";
