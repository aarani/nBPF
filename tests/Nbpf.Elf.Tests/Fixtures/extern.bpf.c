// Fixture for the externs: __kconfig values, typed and untyped __ksym symbols (and a weak one the kernel lacks), and kfunc calls, one of them weak and
// missing. Self-contained like the other fixtures; CONFIG_ values are __weak, since a kernel need not let its configuration be read.
// Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;
// libbpf holds a kfunc's declaration to the kernel's, where a structure is not a forward declaration: its members do not matter.
struct task_struct { int pid; };

#define SEC(n) __attribute__((section(n), used))
#define __kconfig __attribute__((section(".kconfig")))
#define __ksym __attribute__((section(".ksyms")))
#define __weak __attribute__((weak))

extern unsigned int LINUX_KERNEL_VERSION __kconfig;
extern _Bool CONFIG_BPF __kconfig __weak;
extern int CONFIG_HZ __kconfig __weak;
extern unsigned int CONFIG_NO_SUCH_OPTION __kconfig __weak;
extern const int bpf_prog_active __ksym;
extern const void bpf_fentry_test1 __ksym;
extern const void no_such_symbol __ksym __weak;
extern void bpf_rcu_read_lock(void) __ksym;
extern void bpf_rcu_read_unlock(void) __ksym;
extern struct task_struct *bpf_task_from_pid(int pid) __ksym;
extern void bpf_task_release(struct task_struct *p) __ksym;
extern void bpf_no_such_kfunc(void) __ksym __weak;

static void *(*bpf_get_current_pid_tgid)(void) = (void *)14;
static long (*bpf_per_cpu_ptr)(const void *p, u32 cpu) = (void *)153;

u64 seen[8];

SEC("fentry/bpf_fentry_test1")
int externs(u64 *ctx)
{
	seen[0] = LINUX_KERNEL_VERSION;
	seen[1] = CONFIG_BPF + CONFIG_HZ * 2 + CONFIG_NO_SUCH_OPTION;
	seen[2] = (u64)&bpf_fentry_test1;
	seen[3] = (u64)&no_such_symbol;
	const int *active = (const int *)bpf_per_cpu_ptr(&bpf_prog_active, 0);
	if (active)
		seen[4] = 1;
	bpf_rcu_read_lock();
	struct task_struct *task = bpf_task_from_pid((u64)bpf_get_current_pid_tgid() >> 32);
	if (task) {
		seen[5] = 1;
		bpf_task_release(task);
	}
	bpf_rcu_read_unlock();
	if (&bpf_no_such_kfunc)
		bpf_no_such_kfunc();
	seen[6] = 1;
	return 0;
}

char _license[] SEC("license") = "GPL";
