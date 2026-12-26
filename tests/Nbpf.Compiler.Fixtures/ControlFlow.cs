namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Plain integer functions with the control flow BPF programs are made of: loops, ternaries,
/// switches, short-circuit conditions, widening and narrowing, address-taken locals and calls.
/// None is a program. The IR interpreter in the tests runs the compiled IR of each against
/// the real method on the same inputs, which is what checks stack-to-SSA and the phis.
/// </summary>
public static class ControlFlow
{
    public static int SumTo(int n)
    {
        var sum = 0;
        for (var i = 1; i <= n; i++) sum += i;
        return sum;
    }

    public static int Ternary(int a, int b) => a > b ? a - b : b - a;

    public static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

    public static int Collatz(uint n)
    {
        var steps = 0;
        while (n != 1 && steps < 200)
        {
            n = (n & 1) == 0 ? n >> 1 : 3 * n + 1;
            steps++;
        }

        return steps;
    }

    public static int Switch(int x)
    {
        switch (x)
        {
            case 0: return 10;
            case 1: return 20;
            case 2: return 30;
            case 5: return 50;
            default: return -1;
        }
    }

    public static int ShortCircuit(int a, int b)
    {
        if (a > 0 && b > 0 || a < -5) return 1;
        if (!(a == b)) return 2;
        return 3;
    }

    public static int Nested(int n)
    {
        var total = 0;
        for (var i = 0; i < n; i++)
            for (var j = 0; j < i; j++)
                total += i * j;
        return total;
    }

    public static long Widen(int a, uint b, long c) => a + (long)b * c - (long)(ulong)a;

    public static int Narrow(int x)
    {
        var b = (byte)x;
        var s = (sbyte)(x >> 3);
        var h = (short)(x * 7);
        var u = (ushort)(x >> 5);
        return b + s * 3 + h - u;
    }

    public static uint Shifts(uint x, int n) => (x << (n & 31)) ^ (x >> (n & 15)) ^ (uint)((int)x >> 3);

    public static long SignedDivision(long a, long b) => a / (b | 1) + a % (b | 1);

    /// <summary>Signed division by a power of two, which needs no signed division instruction: it rounds toward zero, for negative dividends too.</summary>
    public static long DivisionByPowersOfTwo(long a, int b) => a / 1 + a / 8 * 3 + a / (1L << 40) * 5 + b / 1 * 7 + b / 4 * 11 + b / (1 << 30) * 13;

    public static uint UnsignedDivision(uint a, uint b) => a / (b | 1) + a % (b | 1) + (a > b ? 1u : 0u);

    public static int Compares(uint a, uint b, int c, int d)
    {
        var r = 0;
        if (a < b) r |= 1;
        if (a >= b) r |= 2;
        if (c < d) r |= 4;
        if (c >= d) r |= 8;
        return r;
    }

    public static int Booleans(bool a, bool b) => (a ^ b) ? 1 : (a && b) ? 2 : 0;

    public static int AddressTaken(int a)
    {
        var x = a;
        Bump(ref x);
        Bump(ref x);
        return x * 2;
    }

    private static void Bump(ref int v) => v += 3;

    public static int Calls(int a) => Repeat(a, 2) + Repeat(a, 3);

    private static int Repeat(int a, int times)
    {
        var r = 0;
        for (var i = 0; i < times; i++) r += a;
        return r;
    }

    /// <summary>Many values live across a call: more than the four registers a callee preserves.</summary>
    public static int Pressure(int a, int b, int c, int d)
    {
        int e = a * 3, f = b * 5, g = c * 7, h = d * 11;
        int i = e ^ f, j = g + h, k = i - j, l = e + h, m = f - g;
        var r = Repeat(a & 7, 2);
        return e + f + g + h + i + j + k + l + m + r + a + b + c + d;
    }

    public static int CallsInLoop(int n)
    {
        int x1 = n + 1, x2 = n + 2, x3 = n + 3, x4 = n + 4, x5 = n + 5, x6 = n + 6;
        var total = 0;
        for (var i = 0; i < (n & 7); i++)
            total += Repeat(i, 2) + x1 * x2 + x3 * x4 + x5 * x6;
        return total + x1 + x2 + x3 + x4 + x5 + x6;
    }

    private static int Five(int a, int b, int c, int d, int e) => a + b * 2 + c * 3 + d * 4 + e * 5;

    /// <summary>All five argument registers, twice, with the arguments in different orders.</summary>
    public static int UsesFive(int a, int b) => Five(a, b, a ^ b, a - b, a + b) + Five(b, a, 1, 2, 3);

    public static int Fibonacci(int n)
    {
        var a = 0;
        var b = 1;
        for (var i = 0; i < n; i++)
        {
            var t = a + b;
            a = b;
            b = t;
        }

        return a;
    }

    /// <summary>Each iteration swaps two values: a cycle of phis, where a naive copy loses one.</summary>
    public static int SwapLoop(int a, int b, int n)
    {
        for (var i = 0; i < n; i++)
        {
            var t = a;
            a = b;
            b = t;
        }

        return a * 31 + b;
    }

    public static long LongMath(long a, long b, int c) => (a << (c & 15)) + (b >> 3) - (long)((ulong)a >> 5);

    public static int EarlyExits(int a)
    {
        for (var i = 0; i < 10; i++)
        {
            if (i == a) return i * 100;
            if (i > 6) break;
            if ((i & 1) == 0) continue;
            a += 1;
        }

        return a;
    }

    public static int WhileTrue(int a)
    {
        var n = 0;
        while (true)
        {
            if (a <= 0) return n;
            a -= 3;
            n++;
        }
    }
}
