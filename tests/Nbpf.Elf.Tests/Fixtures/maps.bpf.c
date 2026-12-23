// Fixture for the map type tests, what loads on 5.4: maps of maps and a program array with static initializers, a perf event array, stack traces, a
// cgroup array, the redirect maps, socket maps, and socket and legacy cgroup storage.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers. Built with -mcpu=v2 so that it loads on 5.4.
// Regenerate with eng/gen-fixtures.sh.

typedef unsigned int u32;
typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]
#define __type(name, val) typeof(val) *name
#define __array(name, val) typeof(val) *name[]

#define BPF_MAP_TYPE_HASH 1
#define BPF_MAP_TYPE_ARRAY 2
#define BPF_MAP_TYPE_PROG_ARRAY 3
#define BPF_MAP_TYPE_PERF_EVENT_ARRAY 4
#define BPF_MAP_TYPE_STACK_TRACE 7
#define BPF_MAP_TYPE_CGROUP_ARRAY 8
#define BPF_MAP_TYPE_ARRAY_OF_MAPS 12
#define BPF_MAP_TYPE_HASH_OF_MAPS 13
#define BPF_MAP_TYPE_DEVMAP 14
#define BPF_MAP_TYPE_SOCKMAP 15
#define BPF_MAP_TYPE_CPUMAP 16
#define BPF_MAP_TYPE_XSKMAP 17
#define BPF_MAP_TYPE_SOCKHASH 18
#define BPF_MAP_TYPE_CGROUP_STORAGE 19
#define BPF_MAP_TYPE_PERCPU_CGROUP_STORAGE 21
#define BPF_MAP_TYPE_SK_STORAGE 24
#define BPF_MAP_TYPE_DEVMAP_HASH 25

#define BPF_F_NO_PREALLOC 1
#define BPF_F_CURRENT_CPU 0xffffffffULL
#define BPF_F_STACK_BUILD_ID 32
#define BPF_F_USER_STACK 256

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static u64 (*bpf_get_current_pid_tgid)(void) = (void *)14;
static long (*bpf_tail_call)(void *ctx, void *map, u32 index) = (void *)12;
static u64 (*bpf_perf_event_read)(void *map, u64 flags) = (void *)22;
static long (*bpf_perf_event_output)(void *ctx, void *map, u64 flags, void *data, u64 size) = (void *)25;
static long (*bpf_get_stackid)(void *ctx, void *map, u64 flags) = (void *)27;
static long (*bpf_skb_under_cgroup)(void *skb, void *map, u32 index) = (void *)33;
static long (*bpf_current_task_under_cgroup)(void *map, u32 index) = (void *)37;
static long (*bpf_redirect_map)(void *map, u64 key, u64 flags) = (void *)51;
static void *(*bpf_get_local_storage)(void *map, u64 flags) = (void *)81;
static void *(*bpf_sk_fullsock)(void *sk) = (void *)95;
static void *(*bpf_sk_storage_get)(void *map, void *sk, void *value, u64 flags) = (void *)107;

struct bpf_sock;

// struct __sk_buff as far as its socket, which is at offset 168.
struct __sk_buff
{
    u32 len;
    u32 pad[41];
    struct bpf_sock *sk;
};

struct xdp_md
{
    u32 data;
    u32 data_end;
    u32 data_meta;
    u32 ingress_ifindex;
    u32 rx_queue_index;
};

struct bpf_cgroup_storage_key
{
    u64 cgroup_inode_id;
    u32 attach_type;
};

// Maps of maps: two inner arrays, both in the array of maps from the start, and one of them in the hash of maps.
struct inner
{
    __uint(type, BPF_MAP_TYPE_ARRAY);
    __uint(max_entries, 2);
    __type(key, u32);
    __type(value, u64);
} inner_a SEC(".maps"), inner_b SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_ARRAY_OF_MAPS);
    __uint(max_entries, 4);
    __type(key, u32);
    __array(values, struct inner);
} outer_array SEC(".maps") = {
    .values = {&inner_a, &inner_b},
};

struct
{
    __uint(type, BPF_MAP_TYPE_HASH_OF_MAPS);
    __uint(max_entries, 4);
    __type(key, u32);
    __array(values, struct inner);
} outer_hash SEC(".maps") = {
    .values = {[1] = &inner_b},
};

int tail_target(struct __sk_buff *skb);

struct
{
    __uint(type, BPF_MAP_TYPE_PROG_ARRAY);
    __uint(max_entries, 4);
    __type(key, u32);
    __array(values, int(struct __sk_buff *));
} jumps SEC(".maps") = {
    .values = {[2] = &tail_target},
};

struct
{
    __uint(type, BPF_MAP_TYPE_PERF_EVENT_ARRAY);
    __uint(key_size, 4);
    __uint(value_size, 4);
} events SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_PERF_EVENT_ARRAY);
    __uint(key_size, 4);
    __uint(value_size, 4);
} counters SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_STACK_TRACE);
    __uint(max_entries, 128);
    __uint(key_size, 4);
    __uint(value_size, 32 * 8);
} stacks SEC(".maps");

// User stacks, as build ids and offsets rather than addresses.
struct
{
    __uint(type, BPF_MAP_TYPE_STACK_TRACE);
    __uint(map_flags, BPF_F_STACK_BUILD_ID);
    __uint(max_entries, 128);
    __uint(key_size, 4);
    __uint(value_size, 32 * 32); // struct bpf_stack_build_id each
} user_stacks SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_CGROUP_ARRAY);
    __uint(max_entries, 2);
    __uint(key_size, 4);
    __uint(value_size, 4);
} cgroups SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_DEVMAP);
    __uint(max_entries, 8);
    __type(key, u32);
    __type(value, u32);
} tx_ports SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_DEVMAP_HASH);
    __uint(max_entries, 8);
    __type(key, u32);
    __type(value, u32);
} tx_hash SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_CPUMAP);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, u32);
} cpus SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_XSKMAP);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, u32);
} xsks SEC(".maps");

// Four-byte values: before 5.8 the socket maps take no others.
struct
{
    __uint(type, BPF_MAP_TYPE_SOCKMAP);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, u32);
} socks SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_SOCKHASH);
    __uint(max_entries, 4);
    __type(key, u64);
    __type(value, u32);
} sock_hash SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_SK_STORAGE);
    __uint(map_flags, BPF_F_NO_PREALLOC);
    __type(key, int);
    __type(value, u64);
} sk_bytes SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_CGROUP_STORAGE);
    __type(key, struct bpf_cgroup_storage_key);
    __type(value, u64);
} cg_packets SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_PERCPU_CGROUP_STORAGE);
    __type(key, struct bpf_cgroup_storage_key);
    __type(value, u64);
} cg_percpu SEC(".maps");

// What the programs found, for the host: the stack id, the counter read, and whether the task and the socket were under the cgroup.
struct
{
    __uint(type, BPF_MAP_TYPE_ARRAY);
    __uint(max_entries, 4);
    __type(key, u32);
    __type(value, u64);
} results SEC(".maps");

// The system call the tracepoint program looks at, and the first argument that says it is the test's: a number no process has as its id, not the test's
// own id, which a PID namespace (a container) makes differ from the one bpf_get_current_pid_tgid() reports.
long target_syscall;
unsigned long target_argument;

static __attribute__((always_inline)) void result(u32 index, u64 value)
{
    u64 *slot = bpf_map_lookup_elem(&results, &index);
    if (slot)
        *slot = value;
}

static __attribute__((always_inline)) void count_in(void *outer, u32 key)
{
    void *inner = bpf_map_lookup_elem(outer, &key);
    if (!inner)
        return;
    u32 zero = 0;
    u64 *value = bpf_map_lookup_elem(inner, &zero);
    if (value)
        __sync_fetch_and_add(value, 1);
}

SEC("tc")
int count_in_inner(struct __sk_buff *skb)
{
    count_in(&outer_array, 0);
    count_in(&outer_array, 1);
    count_in(&outer_array, 3);
    count_in(&outer_hash, 1);
    return 0;
}

SEC("tc")
int tail_target(struct __sk_buff *skb)
{
    return 7;
}

SEC("tc")
int tail_caller(struct __sk_buff *skb)
{
    bpf_tail_call(skb, &jumps, 2);
    return 1;
}

SEC("tc")
int emit(struct __sk_buff *skb)
{
    struct { u32 len; u32 magic; } event = {skb->len, 0x6e627066};
    // The first 14 bytes of the packet go after the event.
    bpf_perf_event_output(skb, &events, BPF_F_CURRENT_CPU | (14ULL << 32), &event, sizeof(event));
    return 0;
}

SEC("tc")
int skb_cgroup(struct __sk_buff *skb)
{
    return bpf_skb_under_cgroup(skb, &cgroups, 0);
}

// struct trace_event_raw_sys_enter: the common fields, the call's number, then its arguments.
struct sys_enter
{
    u64 common;
    long id;
    unsigned long args[6];
};

// Not a syscalls/sys_enter_* tracepoint, whose programs are given the user's registers, from which there is no kernel stack before 6.x.
SEC("tracepoint/raw_syscalls/sys_enter")
int trace(struct sys_enter *ctx)
{
    if (ctx->id != target_syscall || ctx->args[0] != target_argument)
        return 0;
    result(0, bpf_get_stackid(ctx, &stacks, 0));
    result(1, bpf_current_task_under_cgroup(&cgroups, 0));
    result(2, bpf_perf_event_read(&counters, BPF_F_CURRENT_CPU));
    result(3, bpf_get_stackid(ctx, &user_stacks, BPF_F_USER_STACK));
    return 0;
}

SEC("xdp")
int to_devmap(struct xdp_md *ctx)
{
    return bpf_redirect_map(&tx_ports, 1, 0);
}

SEC("xdp")
int to_devmap_hash(struct xdp_md *ctx)
{
    return bpf_redirect_map(&tx_hash, 1000, 0);
}

SEC("xdp")
int to_cpu(struct xdp_md *ctx)
{
    return bpf_redirect_map(&cpus, 0, 0);
}

SEC("xdp")
int to_xsk(struct xdp_md *ctx)
{
    return bpf_redirect_map(&xsks, ctx->rx_queue_index, 2 /* XDP_PASS */);
}

SEC("xdp")
int pass(struct xdp_md *ctx)
{
    return 2;
}

SEC("cgroup_skb/egress")
int cgroup_egress(struct __sk_buff *skb)
{
    u64 *packets = bpf_get_local_storage(&cg_packets, 0);
    __sync_fetch_and_add(packets, 1);
    u64 *mine = bpf_get_local_storage(&cg_percpu, 0);
    *mine += 1;

    void *sk = skb->sk;
    if (sk)
        sk = bpf_sk_fullsock(sk);
    if (sk)
    {
        u64 *bytes = bpf_sk_storage_get(&sk_bytes, sk, 0, 1 /* BPF_SK_STORAGE_GET_F_CREATE */);
        if (bytes)
            __sync_fetch_and_add(bytes, skb->len);
    }
    return 1;
}

char _license[] SEC("license") = "GPL";
