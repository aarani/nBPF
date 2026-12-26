// Fixture for module BTF on the tests' module (eng/kernel/testmod, built for the QEMU kernels from 6.1 on): calls of its kfuncs, a __ksym variable of it and
// the address of one of its functions, fentry and fexit on a function, with and without libbpf's "module:function", tp_btf on its tracepoint, and CO-RE
// relocations against a structure only its BTF has. Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SEC(n) __attribute__((section(n), used))
#define __ksym __attribute__((section(".ksyms")))

struct nbpf_testmod_args {
	int a;
	long b;
};

// Relocated against the module's BTF: its local layout here is not the module's.
struct nbpf_testmod_args___core {
	long b;
} __attribute__((preserve_access_index));

extern int nbpf_testmod_call(int value) __ksym;
extern long nbpf_testmod_sum(const struct nbpf_testmod_args *args) __ksym;
extern const int nbpf_testmod_percpu __ksym;
extern const void nbpf_testmod_function __ksym;

static void *(*bpf_this_cpu_ptr)(const void *percpu_ptr) = (void *)154;

u64 called;          // what nbpf_testmod_call returned
u64 summed;          // what nbpf_testmod_sum returned
u64 percpu;          // nbpf_testmod_percpu on this CPU
u64 address;         // where nbpf_testmod_function is
u64 entered;         // its argument, as the fentry program saw it
u64 returned;        // what it returned, as the fexit program saw it
u64 traced;          // the tracepoint's argument
u64 relocated[3];

SEC("tc")
int call(void *skb)
{
	struct nbpf_testmod_args args = {.a = 2, .b = 40};

	called = nbpf_testmod_call(21);
	summed = nbpf_testmod_sum(&args);
	const int *value = bpf_this_cpu_ptr(&nbpf_testmod_percpu);
	percpu = *value;
	address = (u64)&nbpf_testmod_function;
	return 0;
}

SEC("fentry/nbpf_testmod:nbpf_testmod_function")
int entry(u64 *ctx)
{
	entered = (u32)ctx[0];
	return 0;
}

SEC("fexit/nbpf_testmod_function")
int leave(u64 *ctx)
{
	returned = (u32)ctx[1];
	return 0;
}

SEC("tp_btf/nbpf_testmod_called")
int tracepoint(u64 *ctx)
{
	traced = (u32)ctx[0];
	return 0;
}

SEC("tc")
int relocations(void *skb)
{
	struct nbpf_testmod_args___core *args = 0;

	relocated[0] = __builtin_preserve_type_info(*(struct nbpf_testmod_args___core *)0, 0); // BPF_TYPE_EXISTS
	relocated[1] = __builtin_preserve_type_info(*(struct nbpf_testmod_args___core *)0, 1); // BPF_TYPE_SIZE
	relocated[2] = __builtin_preserve_field_info(args->b, 0);                             // BPF_FIELD_BYTE_OFFSET
	return 0;
}

char _license[] SEC("license") = "GPL";
