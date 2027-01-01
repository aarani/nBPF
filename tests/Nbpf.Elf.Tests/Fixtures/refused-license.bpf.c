// Fixture for what the loader says of a refused program: a rule has advice for it, and no C# wrote it. bpf_trace_printk is only for GPL programs, and this
// object's license is "Proprietary". The tests find the line the refusal has to name by its marker.
//
// XDP programs may call bpf_trace_printk on every supported kernel. The format is on the stack, which needs no global data.
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit refused-license.bpf.o by hand.
// Built with -mcpu=v2 so that it loads on 5.4, and its line info names the source relative to the checkout.

static long (*bpf_trace_printk)(const char *format, unsigned int size, ...) = (void *)6;

__attribute__((section("xdp"), used)) int refused(void *ctx)
{
    char format[] = "hello\n";
    bpf_trace_printk(format, sizeof(format)); // the verifier refuses this
    return 2;
}

char LICENSE[] __attribute__((section("license"), used)) = "Proprietary";
