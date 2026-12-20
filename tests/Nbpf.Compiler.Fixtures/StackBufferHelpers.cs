using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>Eight bytes the program checksums.</summary>
public struct Words
{
    public uint A;
    public uint B;
}

/// <summary>
/// A helper that takes a buffer on the stack and its size, with the size taken from the buffer's type: <c>bpf_csum_diff</c>. The XDP program
/// reads eight bytes of the packet and stores, each in its own map slot: 0 the checksum of the eight bytes from the seed 0x1234, and
/// 1 what replacing the first word by the second does to a checksum that starts at 0.
/// </summary>
[BpfObject]
public static partial class StackBufferHelpers
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

    [Xdp]
    public static XdpAction Checksums(XdpContext ctx)
    {
        var slot0 = seen.Lookup(0);
        var slot1 = seen.Lookup(1);
        if (slot0.IsNull || slot1.IsNull)
            return XdpAction.Aborted;

        if (!ctx.Packet.TryRead(0, out Words words))
            return XdpAction.Pass;

        long sum = Bpf.CsumDiff(in words, 0x1234u);

        uint from = words.A;
        uint to = words.B;
        long diff = Bpf.CsumDiff(in from, in to, 0);

        slot0.Value = (ulong)sum;
        slot1.Value = (ulong)diff;
        return XdpAction.Drop;
    }
}
