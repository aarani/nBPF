// Fixture for what the loader says of a refused program: one that every supported kernel refuses, and that the loader has no advice for. A
// cgroup_skb/ingress program returns 0 or 1, and this one returns 4. The tests find the line the refusal has to name by its marker.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit refused.bpf.o by hand.
// Built with -mcpu=v2 so that it loads on 5.4, and its line info names the source relative to the checkout.

struct __sk_buff;

__attribute__((section("cgroup_skb/ingress"), used)) int refused(struct __sk_buff *skb)
{
    return 4; // the verifier refuses this
}

char LICENSE[] __attribute__((section("license"), used)) = "GPL";
