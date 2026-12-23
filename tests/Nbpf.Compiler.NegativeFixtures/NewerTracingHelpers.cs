using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A name of at most 31 characters and its terminating zero, eight to a field.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SymbolName
{
    public ulong Part0;
    public ulong Part1;
    public ulong Part2;
    public ulong Part3;
}

/// <summary>The context of <see cref="NewerSymbols.Find"/>: a kernel symbol's name, and its address, or an error.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SymbolLookup
{
    public SymbolName Name;
    public ulong Address;
    public long Answer;
}

/// <summary>A thread's name, as two words.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ThreadName
{
    public ulong Low;
    public ulong High;
}

/// <summary>Room for the longest digest IMA computes.</summary>
[InlineArray(8)]
public struct MeasuredDigest
{
    private ulong _first;
}

// Helpers newer than the kernel compiled programs target (5.15), so their tests compile these for a newer one.

/// <summary>A syscall program that finds a kernel symbol's address (<c>bpf_kallsyms_lookup_name</c>, 5.16).</summary>
[BpfObject(License = "GPL")]
public static partial class NewerSymbols
{
    [Syscall]
    public static int Find(ref SymbolLookup context)
    {
        SymbolName name = default;
        name.Part0 = context.Name.Part0;
        name.Part1 = context.Name.Part1;
        name.Part2 = context.Name.Part2;
        name.Part3 = context.Name.Part3;
        ulong address = 0;
        context.Answer = Bpf.KallsymsLookupName(in name, 0, ref address);
        context.Address = address;
        return 0;
    }
}

/// <summary>
/// What IMA computes of a file the test's thread executes (<c>bpf_ima_file_hash</c>, 5.18): the helper's answer and the digest it gave. The hook is one where the
/// file is open for reading; at <c>file_open</c> it is not yet.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewerMeasuredExecutions
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(1)] static ArrayMap<uint, long> answers;
    [MaxEntries(1)] static ArrayMap<uint, MeasuredDigest> digests;

    [Lsm("bprm_creds_for_exec", Sleepable = true)]
    public static int Hash(KPtr<Vmlinux.LinuxBinprm> bprm)
    {
        ThreadName comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;

        var answer = answers.Lookup(0);
        var digest = digests.Lookup(0);
        if (!answer.IsNull && !digest.IsNull)
            answer.Value = Vmlinux.ImaFileHash(bprm.File, ref digest.Value);
        return 0;
    }
}
