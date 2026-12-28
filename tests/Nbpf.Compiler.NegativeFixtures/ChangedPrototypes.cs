using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

// inode_permission, which Linux 7.4 gave an idmap before the inode: each object is compiled for the target that has its parameters, and is refused for the
// other. Both count the reads the test's named thread is allowed in the file's inode storage, and keep the mask, which only a right place gives.

[BpfObject(License = "GPL")]
public static partial class PermissionBefore74
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    static InodeStorage<ulong> perInode;
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    [Lsm("inode_permission")]
    public static int OnPermission(KPtr<Vmlinux.Inode> inode, int mask, int previous)
    {
        ThreadName comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh || (mask & 4) == 0)
            return previous;

        var reads = perInode.GetOrCreate(inode);
        if (reads.IsNull)
            return previous;
        reads.Value += 1;
        var count = seen.Lookup(0);
        if (!count.IsNull)
            count.Value = reads.Value;
        var asked = seen.Lookup(1);
        if (!asked.IsNull)
            asked.Value = (ulong)mask;
        return previous;
    }
}

[BpfObject(License = "GPL")]
public static partial class PermissionFrom74
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    static InodeStorage<ulong> perInode;
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    [Lsm("inode_permission")]
    public static int OnPermission(KPtr<Vmlinux.Void> idmap, KPtr<Vmlinux.Inode> inode, int mask, int previous)
    {
        ThreadName comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh || (mask & 4) == 0)
            return previous;

        var reads = perInode.GetOrCreate(inode);
        if (reads.IsNull)
            return previous;
        reads.Value += 1;
        var count = seen.Lookup(0);
        if (!count.IsNull)
            count.Value = reads.Value;
        var asked = seen.Lookup(1);
        if (!asked.IsNull)
            asked.Value = (ulong)mask;
        return previous;
    }
}
