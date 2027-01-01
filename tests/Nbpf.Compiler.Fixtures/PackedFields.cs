using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A struct with no padding: its fields sit at odd offsets.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct OddFields
{
    public byte A;
    public ushort B;
    public uint C;
    public ulong D;
}

/// <summary>A struct whose fields are assigned one at a time.</summary>
public struct PartialKey
{
    public uint Source;
    public ushort Port;
    public byte Flag;
}

/// <summary>
/// What the XDP fixture does not exercise: struct fields at unaligned offsets (the verifier insists on
/// aligned stack accesses), 32- and 64-bit atomics that return the old value, and a struct that is filled
/// field by field and then handed to another function.
/// </summary>
[BpfObject]
public static partial class PackedFields
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> folded;
    [MaxEntries(1)] static ArrayMap<uint, ulong> tally;
    [MaxEntries(1)] static ArrayMap<uint, uint> small;

    [Xdp]
    public static XdpAction FoldsOddFields(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out OddFields o)) return XdpAction.Pass;
        var slot = folded.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        slot.Value = ((ulong)o.A + ((ulong)o.B << 8)) ^ ((ulong)o.C * 31 + o.D);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction FetchesTheOldValue(XdpContext ctx)
    {
        var slot = tally.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        var old = Atomic.FetchAdd(ref slot.Value, 3);
        return old > 5 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction AddsToAThirtyTwoBitValue(XdpContext ctx)
    {
        var slot = small.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        Atomic.Add(ref slot.Value, 1u);
        var before = Atomic.FetchAdd(ref slot.Value, 2u);
        return before > 4 ? XdpAction.Drop : XdpAction.Pass;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Weigh(ref PartialKey key) => (int)key.Source + key.Port * 3 + key.Flag;

    [Xdp]
    public static XdpAction FillsAStructFieldByField(XdpContext ctx)
    {
        PartialKey key;
        key.Source = 7;
        key.Port = 80;
        key.Flag = 1;
        return Weigh(ref key) > 100 ? XdpAction.Drop : XdpAction.Pass;
    }
}
