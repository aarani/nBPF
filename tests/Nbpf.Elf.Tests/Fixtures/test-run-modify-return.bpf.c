// Fixture for Nbpf.Testing's test run of fmod_ret programs: on the function the kernel's test run calls for them, which its body no longer runs
// when this is attached. Alone in its object, so that nothing else needs what it does. See tests/Nbpf.Core.Tests/TestRunTests.cs.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers.
// Regenerate with eng/gen-fixtures.sh — do not edit test-run-modify-return.bpf.o by hand.

typedef unsigned long long u64;

__attribute__((section("fmod_ret/bpf_modify_return_test"), used)) int replace_return(u64 *ctx)
{
    return 10;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
