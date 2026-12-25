using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The conntrack kfuncs (<c>bpf_skb_ct_lookup</c> and the rest), which are in the <c>nf_conntrack</c> module on common distribution kernels: the flow's entry is looked
/// up, made and looked up again where there is none, a field of its <c>struct nf_conn</c> is read, and the reference is released. Slot 0 of <c>seen</c> is whether
/// there was an entry to read, 1 its status, 2 the error the kernel gave where there was none.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class Conntrack
{
    private const byte Udp = 17;
    private const int CurrentNetns = -1;
    private const uint TimeoutMilliseconds = 30_000;

    [MaxEntries(3)] static ArrayMap<uint, ulong> seen;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction Tc(SkBuffContext skb)
    {
        BpfSockTuple.Ipv4Struct flow = default;
        flow.Saddr = 0x0A000001;
        flow.Daddr = 0x0A000002;
        flow.Sport = 1000;
        flow.Dport = 53;
        BpfCtOpts opts = default;
        opts.NetnsId = CurrentNetns;
        opts.L4proto = Udp;

        var found = Kfuncs.BpfSkbCtLookup(skb, ref flow, ref opts);
        if (found.IsNull)
        {
            var made = Kfuncs.BpfSkbCtAlloc(skb, ref flow, ref opts);
            if (made.IsNull)
            {
                Store(2, (ulong)opts.Error);
                return TcAction.Ok;
            }

            Kfuncs.BpfCtSetTimeout(made, TimeoutMilliseconds);
            var inserted = Kfuncs.BpfCtInsertEntry(made);
            if (!inserted.IsNull)
                Kfuncs.BpfCtRelease(inserted);
            found = Kfuncs.BpfSkbCtLookup(skb, ref flow, ref opts);
            if (found.IsNull)
            {
                Store(2, (ulong)opts.Error);
                return TcAction.Ok;
            }
        }

        Store(0, 1);
        Store(1, found.Status);
        Kfuncs.BpfCtRelease(found);
        return TcAction.Ok;
    }

    [Xdp]
    public static XdpAction Xdp(XdpContext ctx)
    {
        BpfSockTuple.Ipv4Struct flow = default;
        flow.Saddr = 0x0A000001;
        flow.Daddr = 0x0A000002;
        flow.Sport = 2000;
        flow.Dport = 53;
        BpfCtOpts opts = default;
        opts.NetnsId = CurrentNetns;
        opts.L4proto = Udp;

        var found = Kfuncs.BpfXdpCtLookup(ctx, ref flow, ref opts);
        if (found.IsNull)
        {
            var made = Kfuncs.BpfXdpCtAlloc(ctx, ref flow, ref opts);
            if (made.IsNull)
            {
                Store(2, (ulong)opts.Error);
                return XdpAction.Pass;
            }

            Kfuncs.BpfCtSetTimeout(made, TimeoutMilliseconds);
            var inserted = Kfuncs.BpfCtInsertEntry(made);
            if (!inserted.IsNull)
                Kfuncs.BpfCtRelease(inserted);
            found = Kfuncs.BpfXdpCtLookup(ctx, ref flow, ref opts);
            if (found.IsNull)
            {
                Store(2, (ulong)opts.Error);
                return XdpAction.Pass;
            }
        }

        Store(0, 1);
        Store(1, found.Status);
        Kfuncs.BpfCtRelease(found);
        return XdpAction.Pass;
    }
}

/// <summary>
/// Programs on a function of a kernel module (<c>nf_conntrack</c>'s <c>bpf_skb_ct_lookup</c>): the fentry one names the module, as libbpf's
/// <c>module:function</c> does, and the fexit one does not; both have their parameters checked against the module's prototype. <c>sizes</c> is the sum of the tuple
/// sizes the test thread's lookups were given, <c>returns</c> how many of them returned.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class ConntrackProbes
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    static ulong sizes;
    static ulong returns;

    private static bool Mine()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [Fentry("nf_conntrack:bpf_skb_ct_lookup")]
    public static int OnLookup(FentryContext ctx, KPtr<Vmlinux.UapiSkBuff> skb, KPtr<Vmlinux.BpfSockTuple> tuple, uint tupleSize)
    {
        if (Mine())
            Atomic.Add(ref sizes, tupleSize);
        return 0;
    }

    [Fexit("bpf_skb_ct_lookup")]
    public static int OnReturn(FexitContext ctx)
    {
        if (Mine())
            Atomic.Add(ref returns, 1);
        return 0;
    }
}
