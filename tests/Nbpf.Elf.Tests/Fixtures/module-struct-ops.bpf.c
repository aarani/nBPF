// Fixture for struct_ops in a module: an implementation of the tests' module's nbpf_testmod_ops (eng/kernel/testmod, the QEMU kernels from 6.12 on), and a tc
// program that runs it through the module's kfunc. Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned long long u64;

#define SEC(n) __attribute__((section(n), used))
#define __ksym __attribute__((section(".ksyms")))

// The members this object sets, in another order than the module's: a loader matches them by name.
struct nbpf_testmod_ops {
	char name[16];
	int increment;
	int (*value)(int input);
};

extern int nbpf_testmod_ops_value(int input) __ksym;

u64 result;

SEC("struct_ops/value")
int triple(u64 *ctx)
{
	return (int)ctx[0] * 3;
}

SEC("tc")
int run(void *skb)
{
	result = nbpf_testmod_ops_value(10);
	return 0;
}

SEC(".struct_ops.link")
struct nbpf_testmod_ops ops = {
	.name = "nbpf",
	.increment = 5,
	.value = (void *)triple,
};

char _license[] SEC("license") = "GPL";
