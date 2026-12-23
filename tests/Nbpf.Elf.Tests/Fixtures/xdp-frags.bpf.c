// Fixture for the multi-buffer XDP tests: a program that says, as its verdict, how long the packet is, fragments included
// (bpf_xdp_get_buff_len, Linux 5.18), and two that pass everything, one of an xdp.frags section and one of a plain xdp section, which the
// kernel refuses on a device whose frames need more than one buffer.
//
// Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh — do not edit xdp-frags.bpf.o by hand.

static unsigned long long (*bpf_xdp_get_buff_len)(void *ctx) = (void *)188;

__attribute__((section("xdp.frags"), used)) int buffer_length(void *ctx)
{
    return bpf_xdp_get_buff_len(ctx);
}

__attribute__((section("xdp.frags"), used)) int pass_frags(void *ctx)
{
    return 2; // XDP_PASS
}

__attribute__((section("xdp"), used)) int pass(void *ctx)
{
    return 2; // XDP_PASS
}

char _license[] __attribute__((section("license"), used)) = "GPL";
