using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A value longer than the signed 16-bit offset of a load or store reaches.</summary>
[StructLayout(LayoutKind.Explicit, Size = 40000)]
public struct LargeValue
{
    [FieldOffset(0)] public ulong First;
    [FieldOffset(32768)] public ulong Edge;
    [FieldOffset(39992)] public ulong Far;
}

[BpfObject]
public static partial class LargeValues
{
    [MaxEntries(1)] static ArrayMap<uint, LargeValue> values;

    [Xdp]
    public static XdpAction Reset(XdpContext ctx)
    {
        uint key = 0;
        var entry = values.Lookup(key);
        if (entry.IsNull)
            return XdpAction.Aborted;

        var seen = entry.Value.Far;
        entry.Value = default;
        entry.Value.First = seen;
        Atomic.Add(ref entry.Value.Edge, seen);
        entry.Value.Far = seen + 1;
        return XdpAction.Pass;
    }

    /// <summary>Copies the whole value from the packet, or zeroes it when the packet is too short.</summary>
    [Xdp]
    public static XdpAction Copy(XdpContext ctx)
    {
        uint key = 0;
        var entry = values.Lookup(key);
        if (entry.IsNull)
            return XdpAction.Aborted;

        return ctx.Packet.TryRead(out entry.Value) ? XdpAction.Pass : XdpAction.Drop;
    }
}
