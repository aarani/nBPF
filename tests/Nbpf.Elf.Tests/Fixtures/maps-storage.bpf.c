// Fixture for the storage maps the host alone can use: inode storage (5.10) and task storage (5.11), written and read by descriptor. The programs that
// reach them are of other types (LSM for inodes). Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]
#define __type(name, val) typeof(val) *name

#define BPF_MAP_TYPE_INODE_STORAGE 28
#define BPF_MAP_TYPE_TASK_STORAGE 29
#define BPF_F_NO_PREALLOC 1

struct
{
    __uint(type, BPF_MAP_TYPE_INODE_STORAGE);
    __uint(map_flags, BPF_F_NO_PREALLOC);
    __type(key, int);
    __type(value, u64);
} inodes SEC(".maps");

struct
{
    __uint(type, BPF_MAP_TYPE_TASK_STORAGE);
    __uint(map_flags, BPF_F_NO_PREALLOC);
    __type(key, int);
    __type(value, u64);
} tasks SEC(".maps");
