/* What nbpf_testmod gives programs: its structures, which only its BTF has, and its functions. */
#ifndef NBPF_TESTMOD_H
#define NBPF_TESTMOD_H

struct nbpf_testmod_args {
	int a;
	long b;
};

/* A struct_ops (Linux 6.12 here): value() is run by the kfunc nbpf_testmod_ops_value, which adds increment to what it returns. */
struct nbpf_testmod_ops {
	int (*value)(int input);
	int increment;
	char name[16];
};

int nbpf_testmod_function(int value);
int nbpf_testmod_call(int value);
long nbpf_testmod_sum(const struct nbpf_testmod_args *args);
int nbpf_testmod_ops_value(int input);

#endif
