using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

// No mistakes: maps whose helpers are newer than the 5.15 the fixtures are compiled for, or not allowed in the program that names them.
// The tests compile these with their own options.

/// <summary>
/// The legacy cgroup storage. Its helper is for the programs of cgroups, so this XDP object is only compiled, with the helper check off.
/// </summary>
[BpfObject]
public static partial class LegacyCgroupStorage
{
    static CgroupStorage<ulong> shared;
    static PerCpuCgroupStorage<ulong> perCpu;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        var total = shared.Get();
        if (!total.IsNull)
            Atomic.Add(ref total.Value, 1);
        var mine = perCpu.Get();
        if (!mine.IsNull)
            mine.Value += 1;
        return XdpAction.Pass;
    }
}

/// <summary>Cgroup storage (Linux 6.2): the system calls of a thread the test has named, counted in its cgroup's storage.</summary>
[BpfObject(License = "GPL")]
public static partial class CgroupStorageMaps
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    static CgrpStorage<ulong> perCgroup;
    static CgrpStorage<ulong> scratch;
    [MaxEntries(2)] static ArrayMap<uint, ulong> results;

    [Tracepoint("raw_syscalls", "sys_enter")]
    public static int OnSyscall(TracepointContext ctx)
    {
        Sixteen comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;

        var cgroup = Vmlinux.GetCurrentTaskBtf().Cgroups.DflCgrp;
        var made = scratch.GetOrCreate(cgroup);
        if (!made.IsNull)
            made.Value = 1;
        var deleted = scratch.Delete(cgroup);
        var gone = results.Lookup(1);
        if (!gone.IsNull)
            gone.Value = deleted == 0 && scratch.Get(cgroup).IsNull ? 1ul : 0;

        var calls = perCgroup.GetOrCreate(cgroup);
        if (calls.IsNull)
            return 0;

        calls.Value += 1;
        var total = results.Lookup(0);
        if (!total.IsNull)
            total.Value = calls.Value;
        return 0;
    }
}

/// <summary>A user ring buffer (Linux 6.1): the records the host sent are added up.</summary>
[BpfObject(License = "GPL")]
public static partial class UserRingMaps
{
    static ulong sum;
    static ulong drained;

    [MaxEntries(4096)] static UserRingBuffer orders;

    struct Total
    {
        public ulong Sum;
    }

    private static long Order(ref BpfDynptr record, ref Total total)
    {
        ulong value = 0;
        if (Bpf.DynptrRead(ref value, in record, 0, 0) == 0)
            total.Sum += value;
        return 0;
    }

    [Xdp]
    public static XdpAction Drain(XdpContext ctx)
    {
        Total total = default;
        var taken = orders.Drain(Order, ref total);
        sum += total.Sum;
        if (taken > 0)
            drained += (ulong)taken;
        return XdpAction.Pass;
    }
}

/// <summary>Inode storage, which the kernel lets LSM programs use. The compiler has no LSM programs, so this tracing program is only compiled.</summary>
[BpfObject(License = "GPL")]
public static partial class InodeMaps
{
    static InodeStorage<ulong> perInode;

    [Fentry("security_inode_permission")]
    public static int OnPermission(KPtr<Vmlinux.Inode> inode, int mask)
    {
        var checks = perInode.GetOrCreate(inode);
        if (!checks.IsNull)
            checks.Value += 1;
        if (mask == 0)
            perInode.Delete(inode);
        return 0;
    }
}

/// <summary>The socket maps' verdicts, which are for <c>sk_skb</c> programs. The compiler has none, so this tc program is only compiled.</summary>
[BpfObject]
public static partial class SocketVerdicts
{
    [MaxEntries(4)] static SockMap socks;
    [MaxEntries(4)] static SockHash<ulong> named;

    [Tc]
    public static TcAction Verdict(SkBuffContext ctx)
    {
        ulong name = 42;
        if (socks.Redirect(ctx, 0, RedirectFlags.Ingress) == SkAction.Pass)
            return (TcAction)(int)named.Redirect(ctx, in name);
        return TcAction.Ok;
    }
}
