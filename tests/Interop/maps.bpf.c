// SPDX-License-Identifier: GPL-2.0
// Maps of several types, declared the libbpf way (BTF-defined, in .maps), for nBPF's loader to create. One XDP program uses each of them.
#include "vmlinux.h"
#include <bpf/bpf_helpers.h>
#include <bpf/bpf_endian.h>

struct lpm_key {
	__u32 prefixlen;
	__u32 address;
};

struct {
	__uint(type, BPF_MAP_TYPE_LPM_TRIE);
	__uint(max_entries, 16);
	__uint(map_flags, BPF_F_NO_PREALLOC);
	__type(key, struct lpm_key);
	__type(value, __u32);
} routes SEC(".maps");

struct {
	__uint(type, BPF_MAP_TYPE_QUEUE);
	__uint(max_entries, 4);
	__type(value, __u32);
} work SEC(".maps");

struct {
	__uint(type, BPF_MAP_TYPE_LRU_HASH);
	__uint(max_entries, 4);
	__type(key, __u32);
	__type(value, __u32);
} recent SEC(".maps");

struct {
	__uint(type, BPF_MAP_TYPE_PERCPU_HASH);
	__uint(max_entries, 8);
	__type(key, __u32);
	__type(value, __u64);
} per_cpu SEC(".maps");

struct {
	__uint(type, BPF_MAP_TYPE_ARRAY);
	__uint(max_entries, 1);
	__type(key, __u32);
	__type(value, __u32);
} answer SEC(".maps");

SEC("xdp")
int zoo(struct xdp_md *ctx)
{
	__u32 key = 0;
	__u32 seven = 7;

	// The route of 10.1.2.3 (the bytes as they are in a packet): the longest prefix the host put in the trie.
	struct lpm_key route_key = { .prefixlen = 32, .address = bpf_htonl(0x0A010203) };
	__u32 *route = bpf_map_lookup_elem(&routes, &route_key);
	__u32 *slot = bpf_map_lookup_elem(&answer, &key);
	if (slot)
		*slot = route ? *route : 0xFFFF;

	bpf_map_push_elem(&work, &seven, 0);
	bpf_map_update_elem(&recent, &seven, &seven, BPF_ANY);

	__u64 one = 1;
	__u64 *count = bpf_map_lookup_elem(&per_cpu, &seven);
	if (count)
		*count += 1;
	else
		bpf_map_update_elem(&per_cpu, &seven, &one, BPF_ANY);

	return XDP_DROP;
}

char LICENSE[] SEC("license") = "GPL";
