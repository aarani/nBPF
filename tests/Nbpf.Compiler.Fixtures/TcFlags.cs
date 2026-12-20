using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The flags and modes of a helper, as the enums generated from the kernel's headers: <c>Bpf.SkbAdjustRoom(ctx, 0, AdjRoomMode.Net, flags)</c> takes a mode and flags.
/// Slot 0 of <c>seen</c> is what the helper answers to a flags value with a bit the kernel does not define (EINVAL, which shows the flags reached it), slot 1 what
/// it answers to <c>SkbAdjustRoomFlags.FixedGso</c> in <c>AdjRoomMode.Mac</c>.
/// </summary>
[BpfObject]
public static partial class TcFlags
{
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Reads(SkBuffContext ctx)
    {
        var undefinedBit = seen.Lookup(0);
        var fixedGso = seen.Lookup(1);
        if (undefinedBit.IsNull || fixedGso.IsNull)
            return TcAction.Ok;

        undefinedBit.Value = (ulong)Bpf.SkbAdjustRoom(ctx, 0, AdjRoomMode.Net, (SkbAdjustRoomFlags)0x8000_0000UL);
        fixedGso.Value = (ulong)Bpf.SkbAdjustRoom(ctx, 0, AdjRoomMode.Mac, SkbAdjustRoomFlags.FixedGso);
        return TcAction.Ok;
    }
}
