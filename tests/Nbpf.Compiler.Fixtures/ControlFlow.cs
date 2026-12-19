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
