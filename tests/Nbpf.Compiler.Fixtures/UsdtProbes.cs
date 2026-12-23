using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// USDT programs on the probes of usdt-target.so: <c>ReadArgs</c> records what <see cref="UsdtContext"/> says of <c>nbpf:args</c>, as the usdt.bpf.c
/// fixture does with libbpf's <c>usdt.bpf.h</c>; the others take the arguments as parameters.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class UsdtProbes
{
    static ulong Hits;
    static ulong Cookie;
    static int Count;
    static long Sum;
    static long SumAgain;
    static int Number;
    static ulong Value;
    static int Constant;
    static short Second;
    static sbyte Third;
    static ulong Element;
    static int Negative;
    static ulong Beyond;

    [MaxEntries(8)] static ArrayMap<uint, long> arguments;

    /// <summary>1 where the argument was read, 0 where the probe has none or it could not be read.</summary>
    [MaxEntries(8)] static ArrayMap<uint, ulong> read;

    /// <summary>A function of its own the context is passed to.</summary>
    private static long First(UsdtContext ctx) => ctx.Arg(0);

    private static void Record(uint index, bool ok, long value)
    {
        var argument = arguments.Lookup(index);
        var found = read.Lookup(index);
        if (argument.IsNull || found.IsNull)
            return;
        argument.Value = value;
        found.Value = ok ? 1UL : 0UL;
    }

    [Usdt]
    public static int ReadArgs(UsdtContext ctx)
    {
        Hits += 1;
        Cookie = ctx.Cookie;
        Count = ctx.ArgCount;

        long value;
        var ok = ctx.TryArg(0, out value);
        Record(0, ok, value);
        ok = ctx.TryArg(1, out value);
        Record(1, ok, value);
        ok = ctx.TryArg(2, out value);
        Record(2, ok, value);
        ok = ctx.TryArg(3, out value);
        Record(3, ok, value);
        ok = ctx.TryArg(4, out value);
        Record(4, ok, value);
        ok = ctx.TryArg(5, out value);
        Record(5, ok, value);
        ok = ctx.TryArg(6, out value);
        Record(6, ok, value);
        ok = ctx.TryArg(7, out value);
        Record(7, ok, value);
        return 0;
    }

    [Usdt]
    public static int Typed(int number, ulong value, int constant, short second, sbyte third, ulong element, int negative, ulong beyond)
    {
        Number = number;
        Value = value;
        Constant = constant;
        Second = second;
        Third = third;
        Element = element;
        Negative = negative;
        Beyond = beyond;
        return 0;
    }

    [Usdt]
    public static int SumTwice(UsdtContext ctx, long x)
    {
        Atomic.Add(ref Sum, x);
        Atomic.Add(ref SumAgain, First(ctx));
        Atomic.Add(ref Hits, 1);
        return 0;
    }
}
