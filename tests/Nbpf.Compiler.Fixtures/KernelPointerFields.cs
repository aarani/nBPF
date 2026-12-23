using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A map value that holds a kernel pointer.</summary>
public struct PointerHolder
{
    public KPtr<Vmlinux.TaskStruct> Task;
}

/// <summary>
/// <c>IsNull</c> on a <c>KPtr</c> kept in a map value tests the pointer stored there. <c>seen</c> has bit 0 set when the field
/// read in place is null, and bit 1 when it is null through a <c>ref</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class KernelPointerFields
{
    [MaxEntries(1)] static ArrayMap<uint, PointerHolder> holders;
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    private static bool IsEmpty(ref KPtr<Vmlinux.TaskStruct> task) => task.IsNull;

    [Tc]
    public static TcAction Look(SkBuffContext skb)
    {
        var holder = holders.Lookup(0);
        var entry = seen.Lookup(0);
        if (holder.IsNull || entry.IsNull)
            return TcAction.Ok;

        ulong empty = holder.Value.Task.IsNull ? 1UL : 0;
        if (IsEmpty(ref holder.Value.Task))
            empty |= 2;
        entry.Value = empty;
        return TcAction.Ok;
    }
}
