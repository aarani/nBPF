// Fixture for a storage map the host alone can use: task storage (5.11), written and read by a pidfd. Inode storage (5.10) is in maps-storage.
// Self-contained like the other fixtures. Regenerate with eng/gen-fixtures.sh.

typedef unsigned long long u64;

#define SEC(NAME) __attribute__((section(NAME), used))
#define __uint(name, val) int(*name)[val]
#define __type(name, val) typeof(val) *name

#define BPF_MAP_TYPE_TASK_STORAGE 29
#define BPF_F_NO_PREALLOC 1

struct
{
    __uint(type, BPF_MAP_TYPE_TASK_STORAGE);
    __uint(map_flags, BPF_F_NO_PREALLOC);
    __type(key, int);
    __type(value, u64);
} tasks SEC(".maps");
