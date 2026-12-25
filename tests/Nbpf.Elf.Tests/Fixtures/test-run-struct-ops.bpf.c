// Fixture for Nbpf.Testing's test run of a struct_ops program: test_1 of the kernel's bpf_dummy_ops (Linux 5.16), the struct_ops the kernel has
// for testing, and the only one it test-runs. It returns what was in the state and leaves 90 there. See tests/Nbpf.Core.Tests/TestRunTests.cs.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit test-run-struct-ops.bpf.o by hand.

typedef unsigned long long u64;

struct bpf_dummy_ops_state
{
    int val;
};

// The one member set here; a loader matches members by name.
struct bpf_dummy_ops
{
    int (*test_1)(struct bpf_dummy_ops_state *state);
};

__attribute__((section("struct_ops/test_1"), used)) int swap_state(u64 *ctx)
{
    struct bpf_dummy_ops_state *state = (void *)ctx[0];
    if (!state)
        return -1;
    int previous = state->val;
    state->val = 90;
    return previous;
}

__attribute__((section(".struct_ops"), used))
struct bpf_dummy_ops nbpf_dummy = {
    .test_1 = (void *)swap_state,
};

char _license[] __attribute__((section("license"), used)) = "GPL";
