using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Global data in each of the three sections: constants the host sets before load (.rodata), state with an
/// initial value (.data), and state that starts at zero (.bss), of mixed sizes so that alignment matters.
/// </summary>
[BpfObject]
public static partial class Globals
{
    static readonly uint Threshold = 100;                 // .rodata, offset 0
    static readonly ulong Seed = 0x1122334455667788;      // .rodata, aligned to 8
    static readonly byte Flag = 3;                        // .rodata

    static uint counter = 10;                             // .data
    static ushort mixed = 7;                              // .data

    static ulong total;                                   // .bss
    static byte spare;                                    // .bss

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        counter += 1;
        mixed += Flag;
        total += Threshold + Seed + Flag;
        spare = (byte)(spare + 1);
        return counter > Threshold ? XdpAction.Drop : XdpAction.Pass;
    }
}

/// <summary>Initial values at the edges of their widths: the C# compiler writes many of them as a shorter constant and a conversion.</summary>
[BpfObject]
public static partial class WideGlobals
{
    static readonly long AboveInt = int.MaxValue + 1L;    // .rodata
    static readonly ulong UIntMax = uint.MaxValue;
    static readonly long Negative = -3000000000;
    static readonly long NegativeInt = -5;
    static readonly long LongMin = long.MinValue;
    static readonly ulong AboveLong = 0x8000000000000001;
    static readonly ulong ULongMax = ulong.MaxValue;
    static readonly uint Narrow = uint.MaxValue;
    static readonly sbyte Tiny = -1;

    static long aboveInt = int.MaxValue + 1L;             // .data
    static ulong uintMax = uint.MaxValue;
    static long negative = -3000000000;
    static long negativeInt = -5;
    static long longMin = long.MinValue;
    static ulong aboveLong = 0x8000000000000001;
    static ulong ulongMax = ulong.MaxValue;
    static ushort narrow = ushort.MaxValue;
    static bool truth = true;

    [Xdp]
    public static XdpAction Sum(XdpContext ctx)
    {
        aboveInt += AboveInt;
        uintMax += UIntMax;
        negative += Negative;
        negativeInt += NegativeInt;
        longMin += LongMin;
        aboveLong += AboveLong;
        ulongMax += ULongMax;
        narrow += (ushort)(Narrow + (uint)Tiny);
        truth = !truth;
        return XdpAction.Pass;
    }
}
