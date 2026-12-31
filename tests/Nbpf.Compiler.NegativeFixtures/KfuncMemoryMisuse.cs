using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

// C# only warns (CS9192) where a pointer is taken for the memory of a structure by a `ref readonly` parameter, and says nothing for an `in` one.
#pragma warning disable CS9192

namespace Nbpf.Compiler.NegativeFixtures;

public struct KeptPointers
{
    public KPtr<Vmlinux.TaskStruct> Task;
    public Kptr<Vmlinux.BpfCpumask> Kept;
}

/// <summary>A CPU mask of the program's own.</summary>
public struct MaskWord
{
    public ulong Bits;
}

/// <summary>A pointer given to a kfunc as the memory of a structure. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class KfuncMemoryMisuse
{
    static ulong sink;

    [MaxEntries(1)] static ArrayMap<uint, KeptPointers> kept;
    [MaxEntries(1)] static ArrayMap<uint, MaskWord> masks;

    [Fentry("bpf_fentry_test1")]
    public static int ALocalPointerAsAMask(FentryContext ctx)
    {
        var task = Kfuncs.BpfTaskFromPid(1);
        sink = Kfuncs.BpfCpumaskWeight(task); // error NBPF2006
        return 0;
    }

    [Fentry("bpf_fentry_test1")]
    public static int APointerKeptInAMap(FentryContext ctx)
    {
        var found = kept.Lookup(0);
        if (!found.IsNull)
            sink = Kfuncs.BpfCpumaskWeight(found.Value.Task); // error NBPF2006
        return 0;
    }

    [Fentry("bpf_fentry_test1")]
    public static int AKptrAsAMask(FentryContext ctx)
    {
        var found = kept.Lookup(0);
        if (!found.IsNull)
            Kfuncs.BpfCpumaskClear(ref found.Value.Kept); // error NBPF2006
        return 0;
    }

    [Fentry("bpf_fentry_test1")]
    public static int APointerAsParameters(FentryContext ctx)
    {
        var found = kept.Lookup(0);
        int error = 0;
        if (!found.IsNull)
        {
            var made = Kfuncs.BpfCryptoCtxCreate(found.Value.Task, ref error); // error NBPF2006
            if (!made.IsNull)
                Kfuncs.BpfCryptoCtxRelease(made);
        }

        return 0;
    }

    // The memory of the program's own, and the pointer by value, are what the kfuncs take.
    [Fentry("bpf_fentry_test1")]
    public static int ItsOwnMemory(FentryContext ctx)
    {
        var mask = masks.Lookup(0);
        if (!mask.IsNull)
            sink = Kfuncs.BpfCpumaskWeight(ref mask.Value) + Kfuncs.BpfCpumaskWeight(Kfuncs.BpfTaskFromPid(1).CpusPtr);
        return 0;
    }
}
