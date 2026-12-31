using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// A count under a resilient spin lock (<c>struct bpf_res_spin_lock</c>, Linux 6.15) in one map value. The kernel finds the lock by the name and the exact
/// size of its structure, 4 bytes, so the count is right after it.
/// </summary>
public struct Guarded
{
    public BpfResSpinLock Lock;
    public uint Count;
}

/// <summary>Each packet takes the lock, counts and releases it, once plainly and once with interrupts off. Slot 0 of <c>seen</c> is the packets it locked for.</summary>
[BpfObject(License = "GPL")]
public static partial class ResSpinLockCounts
{
    [MaxEntries(1)] static ArrayMap<uint, Guarded> guarded;
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Count(SkBuffContext skb)
    {
        var found = guarded.Lookup(0);
        var total = seen.Lookup(0);
        if (found.IsNull || total.IsNull)
            return TcAction.Ok;

        if (Kfuncs.BpfResSpinLock(ref found.Value.Lock) != 0)
            return TcAction.Ok;
        found.Value.Count++;
        Kfuncs.BpfResSpinUnlock(ref found.Value.Lock);

        ulong interrupts = 0;
        if (Kfuncs.BpfResSpinLockIrqsave(ref found.Value.Lock, ref interrupts) != 0)
            return TcAction.Ok;
        found.Value.Count++;
        Kfuncs.BpfResSpinUnlockIrqrestore(ref found.Value.Lock, ref interrupts);

        total.Value++;
        return TcAction.Ok;
    }
}
