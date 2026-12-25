using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

public struct Triple
{
    public uint A;
    public uint B;
    public uint C;
}

/// <summary>Twelve bytes at offset 4, which no 8-byte store can start at.</summary>
public struct Tagged
{
    public uint Tag;
    public Triple Inner;
}

/// <summary>A nested struct at an offset that is no multiple of 8, cleared and read into whole: the stores have to be split, as the verifier wants them aligned.</summary>
[BpfObject]
public static partial class NestedStructs
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> folded;

    [Xdp]
    public static XdpAction ReadsIntoANestedStruct(XdpContext ctx)
    {
        var slot = folded.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        Tagged t;
        t.Tag = 7;
        t.Inner = default;
        var whole = ctx.Packet.TryRead(0, out t.Inner);
        slot.Value = t.Tag + (ulong)t.Inner.A * 3 + (ulong)t.Inner.B * 5 + (ulong)t.Inner.C * 7;
        return whole ? XdpAction.Drop : XdpAction.Pass;
    }
}
