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
