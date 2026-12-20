// SPDX-License-Identifier: GPL-2.0
// A libbpf-style XDP program, built the way programs normally are (vmlinux.h from the running kernel's BTF, libbpf's headers),
// to be loaded by nBPF's loader (tests/Nbpf.Core.Tests/InteropTests.cs). It drops UDP datagrams to one port, counts packets by IP
// protocol in a per-CPU array, keeps a total in .bss, takes the port from .rodata (which the host sets before load), and reports
// each drop through a ring buffer.
#include "vmlinux.h"
#include <bpf/bpf_helpers.h>
#include <bpf/bpf_endian.h>

const volatile __u16 blocked_port = 9;
__u64 total;

struct {
	__uint(type, BPF_MAP_TYPE_PERCPU_ARRAY);
	__uint(max_entries, 256);
	__type(key, __u32);
	__type(value, __u64);
} by_protocol SEC(".maps");

struct drop_event {
	__u32 source;
	__u16 port;
	__u16 reserved;
};

struct {
	__uint(type, BPF_MAP_TYPE_RINGBUF);
	__uint(max_entries, 4096);
} drops SEC(".maps");

SEC("xdp")
int firewall(struct xdp_md *ctx)
{
	void *data = (void *)(long)ctx->data;
	void *end = (void *)(long)ctx->data_end;

	struct ethhdr *eth = data;
	if ((void *)(eth + 1) > end)
		return XDP_PASS;
	if (eth->h_proto != bpf_htons(0x0800))
		return XDP_PASS;

	struct iphdr *ip = (void *)(eth + 1);
	if ((void *)(ip + 1) > end)
		return XDP_PASS;

	__sync_fetch_and_add(&total, 1);

	__u32 protocol = ip->protocol;
	__u64 *count = bpf_map_lookup_elem(&by_protocol, &protocol);
	if (count)
		*count += 1;

	if (protocol != 17)
		return XDP_PASS;

	struct udphdr *udp = (void *)ip + ip->ihl * 4;
	if ((void *)(udp + 1) > end)
		return XDP_PASS;
	if (udp->dest != bpf_htons(blocked_port))
		return XDP_PASS;

	struct drop_event *event = bpf_ringbuf_reserve(&drops, sizeof(*event), 0);
	if (event) {
		event->source = ip->saddr;
		event->port = bpf_ntohs(udp->dest);
		event->reserved = 0;
		bpf_ringbuf_submit(event, 0);
	}

	return XDP_DROP;
}

char LICENSE[] SEC("license") = "GPL";
