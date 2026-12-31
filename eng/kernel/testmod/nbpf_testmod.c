// SPDX-License-Identifier: GPL-2.0-only
/*
 * The module the module BTF tests load (tests/Nbpf.Core.Tests/TestModuleTests.cs), built by eng/build-kernel.sh for the QEMU kernels from 6.1 on: a kfunc that
 * calls a function to trace, which hits a tracepoint; a kfunc taking a structure; a per-CPU variable; from 6.6, leave for fmod_ret programs to decide what the
 * function returns; and, from 6.12, a struct_ops. As the kernel's bpf_testmod, cut down to what those tests ask.
 */
#include <linux/bpf.h>
#include <linux/bpf_verifier.h>
#include <linux/btf.h>
#include <linux/btf_ids.h>
#include <linux/init.h>
#include <linux/module.h>
#include <linux/mutex.h>
#include <linux/percpu.h>
#include <linux/rcupdate.h>
#include <linux/string.h>
#include <linux/version.h>

#include "nbpf_testmod.h"

#define CREATE_TRACE_POINTS
#include "nbpf_testmod_trace.h"

#ifndef __bpf_kfunc
#define __bpf_kfunc __used noinline
#endif
#ifndef BTF_KFUNCS_START
#define BTF_KFUNCS_START BTF_SET8_START
#define BTF_KFUNCS_END BTF_SET8_END
#endif

DEFINE_PER_CPU(int, nbpf_testmod_percpu) = 7;

noinline int nbpf_testmod_function(int value)
{
	trace_nbpf_testmod_called(value);
	return value * 2;
}

__bpf_kfunc int nbpf_testmod_call(int value)
{
	return nbpf_testmod_function(value);
}

__bpf_kfunc long nbpf_testmod_sum(const struct nbpf_testmod_args *args)
{
	return args->a + args->b;
}

#if LINUX_VERSION_CODE >= KERNEL_VERSION(6, 12, 0)

/* The struct_ops registered, one at a time. */
static struct nbpf_testmod_ops __rcu *registered;
static DEFINE_MUTEX(registration);

__bpf_kfunc int nbpf_testmod_ops_value(int input)
{
	const struct nbpf_testmod_ops *ops;
	int result = -ENOENT;

	rcu_read_lock();
	ops = rcu_dereference(registered);
	if (ops && ops->value)
		result = ops->value(input) + ops->increment;
	rcu_read_unlock();
	return result;
}

static int nbpf_testmod_ops_reg(void *kdata, struct bpf_link *link)
{
	int err = 0;

	mutex_lock(&registration);
	if (rcu_access_pointer(registered))
		err = -EEXIST;
	else
		rcu_assign_pointer(registered, (struct nbpf_testmod_ops *)kdata);
	mutex_unlock(&registration);
	return err;
}

static void nbpf_testmod_ops_unreg(void *kdata, struct bpf_link *link)
{
	mutex_lock(&registration);
	if (rcu_access_pointer(registered) == kdata)
		RCU_INIT_POINTER(registered, NULL);
	mutex_unlock(&registration);
	synchronize_rcu();
}

static int nbpf_testmod_ops_update(void *kdata, void *old_kdata, struct bpf_link *link)
{
	int err = 0;

	mutex_lock(&registration);
	if (rcu_access_pointer(registered) != old_kdata)
		err = -ENOENT;
	else
		rcu_assign_pointer(registered, (struct nbpf_testmod_ops *)kdata);
	mutex_unlock(&registration);
	synchronize_rcu();
	return err;
}

static int nbpf_testmod_ops_validate(void *kdata)
{
	return ((struct nbpf_testmod_ops *)kdata)->value ? 0 : -EINVAL;
}

static int nbpf_testmod_ops_init(struct btf *btf)
{
	return 0;
}

/* The members that are data are taken here; the kernel refuses a value with one it was not told of. */
static int nbpf_testmod_ops_init_member(const struct btf_type *t, const struct btf_member *member, void *kdata, const void *udata)
{
	const struct nbpf_testmod_ops *from = udata;
	struct nbpf_testmod_ops *to = kdata;

	switch (__btf_member_bit_offset(t, member) / 8) {
	case offsetof(struct nbpf_testmod_ops, increment):
		to->increment = from->increment;
		return 1;
	case offsetof(struct nbpf_testmod_ops, name):
		if (strscpy(to->name, from->name, sizeof(to->name)) < 0)
			return -EINVAL;
		return 1;
	}
	return 0;
}

static bool nbpf_testmod_ops_is_valid_access(int off, int size, enum bpf_access_type type, const struct bpf_prog *prog,
					     struct bpf_insn_access_aux *info)
{
	return bpf_tracing_btf_ctx_access(off, size, type, prog, info);
}

static const struct bpf_verifier_ops nbpf_testmod_verifier_ops = {
	.is_valid_access = nbpf_testmod_ops_is_valid_access,
};

static int nbpf_testmod_ops__value(int input)
{
	return 0;
}

static struct nbpf_testmod_ops nbpf_testmod_cfi_stubs = {
	.value = nbpf_testmod_ops__value,
};

static struct bpf_struct_ops nbpf_testmod_struct_ops = {
	.verifier_ops = &nbpf_testmod_verifier_ops,
	.init = nbpf_testmod_ops_init,
	.init_member = nbpf_testmod_ops_init_member,
	.reg = nbpf_testmod_ops_reg,
	.unreg = nbpf_testmod_ops_unreg,
	.update = nbpf_testmod_ops_update,
	.validate = nbpf_testmod_ops_validate,
	.cfi_stubs = &nbpf_testmod_cfi_stubs,
	.name = "nbpf_testmod_ops",
	.owner = THIS_MODULE,
};

#endif /* 6.12 */

BTF_KFUNCS_START(nbpf_testmod_kfunc_ids)
BTF_ID_FLAGS(func, nbpf_testmod_call)
BTF_ID_FLAGS(func, nbpf_testmod_sum)
#if LINUX_VERSION_CODE >= KERNEL_VERSION(6, 12, 0)
BTF_ID_FLAGS(func, nbpf_testmod_ops_value)
#endif
BTF_KFUNCS_END(nbpf_testmod_kfunc_ids)

static const struct btf_kfunc_id_set nbpf_testmod_kfunc_set = {
	.owner = THIS_MODULE,
	.set = &nbpf_testmod_kfunc_ids,
};

#if LINUX_VERSION_CODE >= KERNEL_VERSION(6, 6, 0)
/* What fmod_ret programs may decide the result of. */
BTF_KFUNCS_START(nbpf_testmod_fmodret_ids)
BTF_ID_FLAGS(func, nbpf_testmod_function)
BTF_KFUNCS_END(nbpf_testmod_fmodret_ids)

static const struct btf_kfunc_id_set nbpf_testmod_fmodret_set = {
	.owner = THIS_MODULE,
	.set = &nbpf_testmod_fmodret_ids,
};
#endif

static int __init nbpf_testmod_init(void)
{
	int err;

	err = register_btf_kfunc_id_set(BPF_PROG_TYPE_SCHED_CLS, &nbpf_testmod_kfunc_set);
	if (err)
		return err;
#if LINUX_VERSION_CODE >= KERNEL_VERSION(6, 6, 0)
	err = register_btf_fmodret_id_set(&nbpf_testmod_fmodret_set);
	if (err)
		return err;
#endif
#if LINUX_VERSION_CODE >= KERNEL_VERSION(6, 12, 0)
	err = register_bpf_struct_ops(&nbpf_testmod_struct_ops, nbpf_testmod_ops);
#endif
	return err;
}

/* No module_exit: what is registered with BPF cannot be taken back, so the module stays. */
module_init(nbpf_testmod_init);

MODULE_DESCRIPTION("nBPF's module BTF tests");
MODULE_LICENSE("GPL");
