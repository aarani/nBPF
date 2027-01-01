// Fixture for what the loader says of a refused program: a rule has advice for it, and no C# wrote it. What a map lookup returns is used without a check
// against null. The tests find the line the refusal has to name by its marker.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit refused-null.bpf.o by hand.
// Built with -mcpu=v2 so that it loads on 5.4, and its line info names the source relative to the checkout.

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;

// BPF_MAP_TYPE_HASH of one u64, as libbpf declares a map in BTF. Not an array: the verifier of 6.14 and later knows that an array's lookup of a constant key
// within its size finds something, and accepts the program.
struct {
    int (*type)[1];
    unsigned int *key;
    unsigned long long *value;
    int (*max_entries)[1];
} counts __attribute__((section(".maps"), used));

__attribute__((section("xdp"), used)) int refused(void *ctx)
{
    unsigned int key = 0;
    unsigned long long *count = bpf_map_lookup_elem(&counts, &key);
    *count += 1; // the verifier refuses this
    return 2;
}

char LICENSE[] __attribute__((section("license"), used)) = "GPL";
