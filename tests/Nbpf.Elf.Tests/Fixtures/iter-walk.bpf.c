// SPDX-License-Identifier: GPL-2.0-only
// Fixture for the iterator options tests: a cgroup iterator that writes the id of each cgroup it is run for, and a task iterator that writes each task's ids.
//
// Self-contained like the other fixtures: no vmlinux.h, no kernel headers. The kernel's structures are partial declarations, their members found by CO-RE;
// the iterators' contexts are pointers in the order the kernel passes them. A cgroup iterator is Linux 6.1.
//
// Regenerate with eng/gen-fixtures.sh — do not edit iter-walk.bpf.o by hand. Built with -mcpu=v2 like the others.

typedef unsigned long long u64;

struct kernfs_node
{
    u64 id;
} __attribute__((preserve_access_index));

struct cgroup
{
    struct kernfs_node *kn;
} __attribute__((preserve_access_index));

struct task_struct
{
    int pid;
    int tgid;
} __attribute__((preserve_access_index));

struct seq_file;

// The first member of the kernel's struct bpf_iter_meta.
struct bpf_iter_meta
{
    struct seq_file *seq;
};

struct bpf_iter__cgroup
{
    struct bpf_iter_meta *meta;
    struct cgroup *cgroup;
};

struct bpf_iter__task
{
    struct bpf_iter_meta *meta;
    struct task_struct *task;
};

static long (*bpf_seq_write)(struct seq_file *m, const void *data, unsigned int len) = (void *)127;

__attribute__((section("iter/cgroup"), used)) int walk_cgroups(struct bpf_iter__cgroup *ctx)
{
    struct seq_file *seq = ctx->meta->seq;
    struct cgroup *cgroup = ctx->cgroup;
    if (!cgroup) // the call after the last one
        return 0;

    u64 id = cgroup->kn->id;
    bpf_seq_write(seq, &id, sizeof(id));
    return 0;
}

struct walked_task
{
    int pid;
    int tgid;
};

__attribute__((section("iter/task"), used)) int walk_tasks(struct bpf_iter__task *ctx)
{
    struct seq_file *seq = ctx->meta->seq;
    struct task_struct *task = ctx->task;
    if (!task)
        return 0;

    struct walked_task walked = {.pid = task->pid, .tgid = task->tgid};
    bpf_seq_write(seq, &walked, sizeof(walked));
    return 0;
}

char _license[] __attribute__((section("license"), used)) = "GPL";
