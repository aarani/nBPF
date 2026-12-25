// The libbpf side of the differential oracle (DESIGN.md 8.2): relocates objects with libbpf and writes out what each program's
// instructions are afterwards. Nothing is loaded into the verifier: bpf_object__prepare() applies every relocation (CO-RE against the
// BTF given, maps, global data, externs, subprogram calls) and creates the maps, which needs CAP_BPF.
//
//   libbpf-relocate <target BTF> <object>...      writes to stdout
//
// eng/interop-libbpf-oracle.sh builds and runs it, and Nbpf.Core.Tests' LibbpfOracleTests reads what it writes, so the format is shared
// with that file: a "btf" line, then for each object an "object" line followed by either an "error" line or its programs, each a
// "program <name> <section>" line followed by one line per instruction.
#include <bpf/btf.h>
#include <bpf/libbpf.h>
#include <linux/bpf.h>
#include <stdarg.h>
#include <stdio.h>
#include <string.h>

// What libbpf leaves where it took an instruction away: a CO-RE relocation the target cannot satisfy, and a call of a weak kfunc the
// kernel does not have. Both are calls of a helper that does not exist, and the numbers only name the reason in libbpf's messages.
#define POISON_CORE 195896080
#define POISON_KFUNC_FIRST 2002000000
#define POISON_KFUNC_LAST 2002999999

static char reason[1024];

static int print(enum libbpf_print_level level, const char *format, va_list args)
{
	char line[1024];

	if (level != LIBBPF_WARN)
		return 0;
	vsnprintf(line, sizeof(line), format, args);
	fputs(line, stderr);
	// The first warning of an object is the closest to why it failed.
	if (!reason[0]) {
		snprintf(reason, sizeof(reason), "%s", line);
		reason[strcspn(reason, "\n")] = '\0';
	}
	return 0;
}

// The map of a global-data section by the section's name. libbpf calls some of them after the object too ("sample.bss"), and cuts that
// to what the kernel takes, but finds any of them by the section's name, which the object's BTF has.
static const char *section_name(struct bpf_object *obj, const struct bpf_map *map)
{
	const struct btf *btf = bpf_object__btf(obj);
	__u32 id;

	for (id = 1; btf && id < btf__type_cnt(btf); id++) {
		const struct btf_type *type = btf__type_by_id(btf, id);
		const char *name = btf__name_by_offset(btf, type->name_off);

		if (btf_is_datasec(type) && name[0] == '.' && bpf_object__find_map_by_name(obj, name) == map)
			return name;
	}
	// A section without variables (string literals) is not in the BTF, and libbpf calls its map by the section already.
	return bpf_map__name(map);
}

// The name of the map behind a file descriptor, which is this process's own and means nothing to another.
static const char *map_name(struct bpf_object *obj, int fd)
{
	struct bpf_map *map;

	bpf_object__for_each_map(map, obj)
		if (bpf_map__fd(map) == fd)
			return bpf_map__is_internal(map) ? section_name(obj, map) : bpf_map__name(map);
	return NULL;
}

static void dump_program(struct bpf_object *obj, const struct bpf_program *prog)
{
	const struct bpf_insn *insns = bpf_program__insns(prog);
	size_t i, count = bpf_program__insn_cnt(prog);

	printf("program %s %s\n", bpf_program__name(prog), bpf_program__section_name(prog));
	for (i = 0; i < count; i++) {
		const struct bpf_insn *insn = &insns[i];
		const char *map = NULL;

		if (insn->code == (BPF_LD | BPF_IMM | BPF_DW) && (insn->src_reg == BPF_PSEUDO_MAP_FD || insn->src_reg == BPF_PSEUDO_MAP_VALUE))
			map = map_name(obj, insn->imm);

		printf("%02x r%u r%u %d ", insn->code, insn->dst_reg, insn->src_reg, insn->off);
		if (map)
			printf("map:%s\n", map);
		else if (insn->code == (BPF_JMP | BPF_CALL) && insn->src_reg == 0 &&
			 (insn->imm == POISON_CORE || (insn->imm >= POISON_KFUNC_FIRST && insn->imm <= POISON_KFUNC_LAST)))
			printf("poisoned\n");
		else
			printf("%d\n", insn->imm);
	}
}

static void relocate(const char *btf, const char *path)
{
	LIBBPF_OPTS(bpf_object_open_opts, opts, .btf_custom_path = btf);
	struct bpf_object *obj;
	struct bpf_program *prog;
	struct bpf_map *map;
	int err;

	printf("object %s\n", path);
	reason[0] = '\0';
	obj = bpf_object__open_file(path, &opts);
	if (!obj) {
		printf("error open: %s\n", reason);
		return;
	}
	// A map pinned by name would be pinned under /sys/fs/bpf by the preparing, and taken from there by the next object.
	bpf_object__for_each_map(map, obj)
		bpf_map__set_pin_path(map, NULL);

	err = bpf_object__prepare(obj);
	if (err) {
		printf("error prepare (%d): %s\n", err, reason);
	} else {
		bpf_object__for_each_program(prog, obj)
			// libbpf leaves out what it will not load, such as a struct_ops program that no structure names.
			if (bpf_program__autoload(prog))
				dump_program(obj, prog);
	}
	bpf_object__close(obj);
}

int main(int argc, char **argv)
{
	int i;

	if (argc < 3) {
		fprintf(stderr, "usage: %s <target BTF> <object>...\n", argv[0]);
		return 2;
	}
	libbpf_set_print(print);
	printf("btf %s\n", argv[1]);
	for (i = 2; i < argc; i++)
		relocate(argv[1], argv[i]);
	return fflush(stdout) == 0 ? 0 : 1;
}
