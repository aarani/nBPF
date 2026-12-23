// Fixture for the USDT attach tests, written against libbpf's own usdt.bpf.h, so that what the loader fills in is what libbpf's BPF side
// reads: bpf_usdt_arg_cnt, bpf_usdt_arg and bpf_usdt_cookie, through __bpf_usdt_specs and, on a kernel without BPF cookies,
// __bpf_usdt_ip_to_spec_id. The probes are those of usdt-target.so (usdt-target.c). The indexed argument of nbpf:args is one that the
// header of libbpf 1.6 and older does not read and that of 1.7 does: its error is recorded like the others'.
//
// Built twice: usdt.bpf.o against the system's libbpf (1.6 or older) and uapi headers, and usdt-1.7.bpf.o against the usdt.bpf.h of libbpf
// 1.7, whose struct __bpf_usdt_spec is laid out differently. Regenerate with eng/gen-fixtures.sh — do not edit either by hand.
#include <stdbool.h>
#include <linux/types.h>
#include <linux/bpf.h>
#include <linux/ptrace.h>
#include <bpf/bpf_helpers.h>
#include <bpf/usdt.bpf.h>

__u64 hits;
__u64 cookie;
__s64 count;
__s64 arguments[8];
__s64 errors[8];
__s64 sum;
__u64 guarded;

#define READ(i)                                       \
    do                                                \
    {                                                 \
        long value = 0;                               \
        errors[i] = bpf_usdt_arg(ctx, i, &value);     \
        arguments[i] = value;                         \
    } while (0)

SEC("usdt")
int read_args(struct pt_regs *ctx)
{
    __sync_fetch_and_add(&hits, 1);
    cookie = bpf_usdt_cookie(ctx);
    count = bpf_usdt_arg_cnt(ctx);
    READ(0);
    READ(1);
    READ(2);
    READ(3);
    READ(4);
    READ(5);
    READ(6);
    READ(7);
    return 0;
}

SEC("usdt")
int sum_twice(struct pt_regs *ctx)
{
    long value = 0;
    if (bpf_usdt_arg(ctx, 0, &value))
        return 0;
    __sync_fetch_and_add(&sum, value);
    __sync_fetch_and_add(&hits, 1);
    return 0;
}

SEC("usdt")
int count_guarded(struct pt_regs *ctx)
{
    __sync_fetch_and_add(&guarded, 1);
    return 0;
}

char _license[] SEC("license") = "GPL";
