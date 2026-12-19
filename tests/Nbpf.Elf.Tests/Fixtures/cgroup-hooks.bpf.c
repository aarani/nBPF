// Fixture for the cgroup hook tests: one program per non-skb cgroup hook that Linux 5.4
// has (cgroup_skb has cgroup-drop.bpf.c). Each acts only on something no other test
// does, a port of its own, /dev/full, kernel.domainname, so it can't disturb tests
// running alongside, and counts exactly what it acted on in hits[]:
//
//   slot  program            hook                acts on
//   0     deny_raw           cgroup/sock_create  raw IPv4 IPPROTO_RAW sockets: denied
//   1     deny_post_bind     cgroup/post_bind4   a socket bound to port 13146: denied
//   2     deny_bind          cgroup/bind4        bind(2) to port 13145: denied
//   3     redirect_connect4  cgroup/connect4     connect(2) to 127.0.0.1:13141: sent to 13142
//   4     redirect_connect6  cgroup/connect6     connect(2) to [::1]:13141: sent to 13142
//   5     redirect_sendmsg   cgroup/sendmsg4     sendto(2) to 127.0.0.1:13143: sent to 13144
//   6     rewrite_recvmsg    cgroup/recvmsg4     a datagram from port 13147: shown as from 13148
//   7     deny_dev_full      cgroup/dev          opening /dev/full (char 1:7): denied
//   8     guard_domainname   cgroup/sysctl       reads of kernel/domainname: counted
//   9                                            writes of it: denied
//
// deny_raw also sets SO_MARK on every socket it sees created, so a test can tell the
// hook ran on a socket it allowed.
//
// Ports are in network byte order in bpf_sock_addr.user_port and host order in
// bpf_sock.src_port, as the kernel lays them out. cgroup programs return 1 to allow and
// 0 to deny (EPERM); recvmsg programs must return 1.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers. The context
// structs are the leading fields of the uapi ones, which is all the programs read.
// Regenerate with eng/gen-fixtures.sh — do not edit cgroup-hooks.bpf.o by hand.
// Built with -mcpu=v2 so the increments stay plain atomic adds that 5.4 accepts.

typedef unsigned char u8;
typedef unsigned short u16;
typedef unsigned int u32;
typedef unsigned long long u64;

#define AF_INET 2
#define SOCK_RAW 3
#define RAW_PROTOCOL 255 // IPPROTO_RAW: send-only, and nothing else in the suite opens one

#define SOCK_MARK 0x6E425046 // "nBPF"

#define CONNECT_FROM 13141
#define CONNECT_TO 13142
#define SENDMSG_FROM 13143
#define SENDMSG_TO 13144
#define BIND_DENIED 13145
#define POST_BIND_DENIED 13146
#define RECVMSG_FROM 13147
#define RECVMSG_SHOWN 13148

#define MEM_MAJOR 1
#define FULL_MINOR 7

struct bpf_sock
{
    u32 bound_dev_if;
    u32 family;
    u32 type;
    u32 protocol;
    u32 mark;
    u32 priority;
    u32 src_ip4;
    u32 src_ip6[4];
    u32 src_port; // host byte order
};

struct bpf_sock_addr
{
    u32 user_family;
    u32 user_ip4;
    u32 user_ip6[4];
    u32 user_port; // network byte order
};

struct bpf_cgroup_dev_ctx
{
    u32 access_type; // (BPF_DEVCG_ACC_* << 16) | BPF_DEVCG_DEV_*
    u32 major;
    u32 minor;
};

struct bpf_sysctl
{
    u32 write; // 1 for a write, 0 for a read
    u32 file_pos;
};

#define BPF_DEVCG_DEV_CHAR 2

struct
{
    int (*type)[2]; // BPF_MAP_TYPE_ARRAY
    u32 *key;
    u64 *value;
    int (*max_entries)[10];
} hits __attribute__((section(".maps"), used));

static void *(*bpf_map_lookup_elem)(void *map, const void *key) = (void *)1;
static long (*bpf_sysctl_get_name)(struct bpf_sysctl *ctx, char *buf, unsigned long buf_len, u64 flags) = (void *)101;

static __attribute__((always_inline)) void count(u32 slot)
{
    u64 *value = bpf_map_lookup_elem(&hits, &slot);
    if (value)
        __sync_fetch_and_add(value, 1);
}

static __attribute__((always_inline)) u32 port(u16 host_order)
{
    return __builtin_bswap16(host_order);
}

__attribute__((section("cgroup/sock_create"), used))
int deny_raw(struct bpf_sock *sk)
{
    sk->mark = SOCK_MARK;
    if (sk->family == AF_INET && sk->type == SOCK_RAW && sk->protocol == RAW_PROTOCOL)
    {
        count(0);
        return 0;
    }
    return 1;
}

__attribute__((section("cgroup/post_bind4"), used))
int deny_post_bind(struct bpf_sock *sk)
{
    if (sk->src_port == POST_BIND_DENIED)
    {
        count(1);
        return 0;
    }
    return 1;
}

__attribute__((section("cgroup/bind4"), used))
int deny_bind(struct bpf_sock_addr *ctx)
{
    if (ctx->user_port == port(BIND_DENIED))
    {
        count(2);
        return 0;
    }
    return 1;
}

__attribute__((section("cgroup/connect4"), used))
int redirect_connect4(struct bpf_sock_addr *ctx)
{
    if (ctx->user_port == port(CONNECT_FROM))
    {
        ctx->user_port = port(CONNECT_TO);
        count(3);
    }
    return 1;
}

__attribute__((section("cgroup/connect6"), used))
int redirect_connect6(struct bpf_sock_addr *ctx)
{
    if (ctx->user_port == port(CONNECT_FROM))
    {
        ctx->user_port = port(CONNECT_TO);
        count(4);
    }
    return 1;
}

__attribute__((section("cgroup/sendmsg4"), used))
int redirect_sendmsg(struct bpf_sock_addr *ctx)
{
    if (ctx->user_port == port(SENDMSG_FROM))
    {
        ctx->user_port = port(SENDMSG_TO);
        count(5);
    }
    return 1;
}

__attribute__((section("cgroup/recvmsg4"), used))
int rewrite_recvmsg(struct bpf_sock_addr *ctx)
{
    if (ctx->user_port == port(RECVMSG_FROM))
    {
        ctx->user_port = port(RECVMSG_SHOWN);
        count(6);
    }
    return 1;
}

__attribute__((section("cgroup/dev"), used))
int deny_dev_full(struct bpf_cgroup_dev_ctx *ctx)
{
    if ((ctx->access_type & 0xFFFF) == BPF_DEVCG_DEV_CHAR && ctx->major == MEM_MAJOR && ctx->minor == FULL_MINOR)
    {
        count(7);
        return 0;
    }
    return 1;
}

__attribute__((section("cgroup/sysctl"), used))
int guard_domainname(struct bpf_sysctl *ctx)
{
    // "kernel/domainname" is 17 characters; a longer name is truncated to fill buf, so
    // it can't match the terminating zero at name[17].
    char name[18] = {};
    if (bpf_sysctl_get_name(ctx, name, sizeof(name), 0) != 17)
        return 1;

    const char expected[] = "kernel/domainname";
#pragma unroll
    for (int i = 0; i < 17; i++)
        if (name[i] != expected[i])
            return 1;

    if (ctx->write)
    {
        count(9);
        return 0;
    }
    count(8);
    return 1;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
