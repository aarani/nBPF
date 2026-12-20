using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Calls to kernel helpers by id: none, one and two arguments; 32- and 64-bit results; a result held across
/// the next call. Each value is stored in its own map slot so a test can read it back: slot 0 the CPU,
/// 1 the monotonic clock, 2 the boot clock, 3 jiffies, 4 what <c>bpf_redirect</c> answers to the flags the first packet
/// byte gives it (XDP_REDIRECT for 0, XDP_ABORTED for anything else, so the argument is seen to arrive).
/// </summary>
[BpfObject]
public static partial class HelperCalls
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

    [Xdp]
    public static XdpAction Reads(XdpContext ctx)
    {
        var slot0 = seen.Lookup(0);
        var slot1 = seen.Lookup(1);
        var slot2 = seen.Lookup(2);
        var slot3 = seen.Lookup(3);
        var slot4 = seen.Lookup(4);
        if (slot0.IsNull || slot1.IsNull || slot2.IsNull || slot3.IsNull || slot4.IsNull)
            return XdpAction.Aborted;

        if (!ctx.Packet.TryRead(0, out byte level))
            return XdpAction.Pass;

        uint cpu = Bpf.GetSmpProcessorId();     // a 32-bit result: the register's upper half is not the helper's to define
        ulong mono = Bpf.KtimeGetNs();          // held across the calls below
        ulong boot = Bpf.KtimeGetBootNs();
        ulong jiffies = Bpf.Jiffies64();
        ulong verdict = (ulong)Bpf.Redirect(1, (RedirectFlags)level); // two arguments, the second from the packet

        slot0.Value = cpu;
        slot1.Value = mono;
        slot2.Value = boot;
        slot3.Value = jiffies;
        slot4.Value = verdict;
        return XdpAction.Drop;
    }
}
