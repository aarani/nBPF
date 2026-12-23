using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A value that takes most of the stack: two of them would not fit.</summary>
[StructLayout(LayoutKind.Explicit, Size = 320)]
public struct StackValue
{
    [FieldOffset(0)] public ulong First;
    [FieldOffset(312)] public ulong Last;
}

/// <summary>A map update of a value held in a local, with a key that the compiler has to store on the stack itself.</summary>
[BpfObject]
public static partial class StackValues
{
    [MaxEntries(1)] static ArrayMap<uint, StackValue> values;

    [Xdp]
    public static XdpAction Store(XdpContext ctx)
    {
        StackValue value = default;
        value.First = 41;
        value.Last = 42;
        values.Update(0, in value);
        return XdpAction.Pass;
    }
}
