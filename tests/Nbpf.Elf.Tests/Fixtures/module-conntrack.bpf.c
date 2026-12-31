// Fixture for module BTF, on conntrack, which is the module nf_conntrack on common distribution kernels: calls of its kfuncs (and a weak one that no
// module has), fentry and fexit on one of its functions, with and without libbpf's "module:function", and CO-RE relocations against a type that only
// its BTF has. Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned char u8;
typedef unsigned short u16;
typedef int s32;
typedef unsigned int u32;
typedef unsigned long long u64;

// Defined, not only declared: libbpf compares a kfunc's prototype with the extern's, and a forward declaration is not a structure to it.
struct __sk_buff {
	u32 len;
};

struct xdp_md {
	u32 data;
};

struct nf_conn___init {
	int unused;
};

#define SEC(n) __attribute__((section(n), used))
#define __ksym __attribute__((section(".ksyms")))
#define __weak __attribute__((weak))
#define bpf_htons(x) __builtin_bswap16(x)
#define bpf_htonl(x) __builtin_bswap32(x)

// As libbpf's bpf_core_read.h asks them.
#define core_type_exists(type) __builtin_preserve_type_info(*(type *)0, 0)
#define core_type_size(type) __builtin_preserve_type_info(*(type *)0, 1)
#define core_field_offset(field) __builtin_preserve_field_info(field, 0)
#define core_field_exists(field) __builtin_preserve_field_info(field, 2)

struct bpf_sock_tuple {
	struct {
		u32 saddr;
		u32 daddr;
		u16 sport;
		u16 dport;
	} ipv4;
};

// The options the lookup takes, as the module has them: only used for the stack, so not relocated.
struct bpf_ct_opts___local {
	s32 netns_id;
	s32 error;
	u8 l4proto;
	u8 dir;
	u16 ct_zone_id;
	u8 ct_zone_dir;
	u8 reserved[3];
};

// Relocated against the module's BTF: nothing else has struct bpf_ct_opts, and its local layout here is not the kernel's.
struct bpf_ct_opts___core {
	u8 dir;
} __attribute__((preserve_access_index));

struct nbpf_no_such_type {
	int x;
};

struct nf_conn {
	unsigned long status;
} __attribute__((preserve_access_index));

extern struct nf_conn *bpf_skb_ct_lookup(struct __sk_buff *skb, struct bpf_sock_tuple *tuple, u32 tuple__sz,
					 struct bpf_ct_opts___local *opts, u32 opts__sz) __ksym;
extern struct nf_conn___init *bpf_skb_ct_alloc(struct __sk_buff *skb, struct bpf_sock_tuple *tuple, u32 tuple__sz,
					       struct bpf_ct_opts___local *opts, u32 opts__sz) __ksym;
extern struct nf_conn *bpf_xdp_ct_lookup(struct xdp_md *ctx, struct bpf_sock_tuple *tuple, u32 tuple__sz,
					 struct bpf_ct_opts___local *opts, u32 opts__sz) __ksym;
extern void bpf_ct_set_timeout(struct nf_conn___init *ct, u32 timeout) __ksym;
extern struct nf_conn *bpf_ct_insert_entry(struct nf_conn___init *ct) __ksym;
extern void bpf_ct_release(struct nf_conn *ct) __ksym;
extern void bpf_nbpf_no_such_module_kfunc(void) __ksym __weak;

static long (*bpf_probe_read_kernel)(void *dst, u32 size, const void *src) = (void *)113;
static long (*bpf_get_current_comm)(void *name, u32 size) = (void *)16;

// The name of the thread the test calls from (ProbeThread): a process id would be the host's here, and the test may see a container's.
const volatile u64 expected_low;
const volatile u64 expected_high;

u64 found[2];  // whether the tc and the xdp programs found the entry
u64 status;    // nf_conn.status, as tc read it
u64 entries;   // calls of bpf_skb_ct_lookup the fentry program saw, by the expected thread
u64 returns;   // and the fexit program
u64 sizes;     // the sum of their tuple__sz argument
u64 relocated[5];

static __attribute__((always_inline)) void flow(struct bpf_sock_tuple *tuple, struct bpf_ct_opts___local *opts)
{
	tuple->ipv4.saddr = bpf_htonl(0x0a000001);
	tuple->ipv4.daddr = bpf_htonl(0x0a000003);
	tuple->ipv4.sport = bpf_htons(3000);
	tuple->ipv4.dport = bpf_htons(53);
	opts->netns_id = -1; // BPF_F_CURRENT_NETNS
	opts->l4proto = 17;  // IPPROTO_UDP
}

SEC("tc")
int track(struct __sk_buff *skb)
{
	struct bpf_sock_tuple tuple = {};
	struct bpf_ct_opts___local opts = {};
	flow(&tuple, &opts);

	struct nf_conn *ct = bpf_skb_ct_lookup(skb, &tuple, sizeof(tuple.ipv4), &opts, sizeof(opts));
	if (!ct) {
		struct nf_conn___init *made = bpf_skb_ct_alloc(skb, &tuple, sizeof(tuple.ipv4), &opts, sizeof(opts));
		if (!made)
			return 0;
		bpf_ct_set_timeout(made, 30000);
		ct = bpf_ct_insert_entry(made);
		if (ct)
			bpf_ct_release(ct);
		ct = bpf_skb_ct_lookup(skb, &tuple, sizeof(tuple.ipv4), &opts, sizeof(opts));
		if (!ct)
			return 0;
	}

	found[0] = 1;
	bpf_probe_read_kernel(&status, sizeof(status), &ct->status);
	bpf_ct_release(ct);
	if (&bpf_nbpf_no_such_module_kfunc)
		bpf_nbpf_no_such_module_kfunc();
	return 0;
}

SEC("xdp")
int look(struct xdp_md *ctx)
{
	struct bpf_sock_tuple tuple = {};
	struct bpf_ct_opts___local opts = {};
	flow(&tuple, &opts);

	struct nf_conn *ct = bpf_xdp_ct_lookup(ctx, &tuple, sizeof(tuple.ipv4), &opts, sizeof(opts));
	if (ct) {
		found[1] = 1;
		bpf_ct_release(ct);
	}
	return 2; // XDP_PASS
}

static __attribute__((always_inline)) int mine(void)
{
	u64 name[2] = {};
	bpf_get_current_comm(name, sizeof(name));
	return name[0] == expected_low && name[1] == expected_high;
}

SEC("fentry/nf_conntrack:bpf_skb_ct_lookup")
int entered(u64 *ctx)
{
	if (!mine())
		return 0;
	__sync_fetch_and_add(&entries, 1);
	__sync_fetch_and_add(&sizes, (u32)ctx[2]);
	return 0;
}

SEC("fexit/bpf_skb_ct_lookup")
int returned(u64 *ctx)
{
	if (mine())
		__sync_fetch_and_add(&returns, 1);
	return 0;
}

SEC("tc")
int relocations(struct __sk_buff *skb)
{
	struct bpf_ct_opts___core *opts = 0;

	relocated[0] = core_type_exists(struct bpf_ct_opts___core);
	relocated[1] = core_type_size(struct bpf_ct_opts___core);
	relocated[2] = core_field_offset(opts->dir);
	relocated[3] = core_field_exists(opts->dir);
	relocated[4] = core_type_exists(struct nbpf_no_such_type);
	return 0;
}

char _license[] SEC("license") = "GPL";
