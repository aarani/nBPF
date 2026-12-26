using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>The helpers that fill a sockmap and a sockhash and redirect to their sockets, from the programs that may call them.</summary>
[BpfObject]
public static partial class SocketMapHelpers
{
    [MaxEntries(4)] static SockMap socks;
    [MaxEntries(4)] static SockHash<ulong> named;
    [MaxEntries(2)] static ArrayMap<uint, long> seen;

    /// <summary>Puts the accepting socket of a connection into both maps, at 0 and as 42.</summary>
    [SockOps]
    public static int Enroll(SockOpsContext ctx)
    {
        if ((SockOpsOp)ctx.Op != SockOpsOp.PassiveEstablishedCb)
            return 1;
        uint first = 0;
        var byIndex = socks.Update(ctx, in first);
        ulong name = 42;
        var byName = named.Update(ctx, in name, MapUpdateFlags.NoExist);
        var mine = seen.Lookup(0);
        if (!mine.IsNull)
            mine.Value = byIndex;
        var other = seen.Lookup(1);
        if (!other.IsNull)
            other.Value = byName;
        return 1;
    }

    /// <summary>Gives what is sent to the socket at 1, as something it received.</summary>
    [SkMsg]
    public static SkAction Forward(SkMsgContext ctx) => socks.Redirect(ctx, 1, RedirectFlags.Ingress);

    /// <summary>The same, to the socket named 7.</summary>
    [SkMsg]
    public static SkAction ForwardByName(SkMsgContext ctx)
    {
        ulong name = 7;
        return named.Redirect(ctx, in name, RedirectFlags.Ingress);
    }

    /// <summary>Gives what a socket receives to the socket at 1.</summary>
    [SkSkb(SkSkbHook.Verdict)]
    public static SkAction Relay(SkBuffContext ctx) => socks.Redirect(ctx, 1, RedirectFlags.Ingress);

    /// <summary>The same, to the socket named 7.</summary>
    [SkSkb(SkSkbHook.Verdict)]
    public static SkAction RelayByName(SkBuffContext ctx)
    {
        ulong name = 7;
        return named.Redirect(ctx, in name, RedirectFlags.Ingress);
    }
}

/// <summary>A reuseport program that gives every datagram to the socket at 1 of its array.</summary>
[BpfObject]
public static partial class ReuseportHelpers
{
    [MaxEntries(4)] static ReusePortSockArray workers;

#pragma warning disable CS0169 // the host fills it
    [SkReuseport]
    public static SkAction Pick(SkReuseportContext ctx)
    {
        uint second = 1;
        return workers.Select(ctx, in second) == 0 ? SkAction.Pass : SkAction.Drop;
    }
#pragma warning restore CS0169
}

/// <summary>The legacy cgroup storage, which the programs of cgroups may use: the packets their cgroup sent, counted there and copied out.</summary>
[BpfObject]
public static partial class CgroupStorageCounts
{
    static CgroupStorage<ulong> shared;
    static PerCpuCgroupStorage<ulong> perCpu;
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    [CgroupSkb(CgroupSkbHook.Egress)]
    public static int Count(SkBuffContext ctx)
    {
        var total = shared.Get();
        if (!total.IsNull)
        {
            Atomic.Add(ref total.Value, 1);
            var copy = seen.Lookup(0);
            if (!copy.IsNull)
                copy.Value = total.Value;
        }

        var mine = perCpu.Get();
        if (!mine.IsNull)
        {
            mine.Value += 1;
            var copy = seen.Lookup(1);
            if (!copy.IsNull)
                copy.Value += 1;
        }

        return 1;
    }
}

/// <summary>Inode storage from an LSM program: the opens by the test's named thread, counted in each file's inode storage.</summary>
[BpfObject(License = "GPL")]
public static partial class InodeChecks
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    static InodeStorage<ulong> perInode;
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    // Not inode_permission, whose parameters Linux 7.4 changed: an object for it loads on one side of that release only (ChangedPrototypeTests).
    [Lsm("file_open")]
    public static int OnOpen(KPtr<Vmlinux.File> file)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;
        var opens = perInode.GetOrCreate(file.FInode);
        if (opens.IsNull)
            return 0;
        opens.Value += 1;
        var copy = seen.Lookup(0);
        if (!copy.IsNull)
            copy.Value = opens.Value;
        return 0;
    }
}
