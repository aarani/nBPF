using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Object;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Loops in the kernel (docs/compiler/loop-bounds.md). Every shape the compiler proves bounded is loaded, so the verifier has
/// to walk it, and run against a C# model of the same loop. The shapes the compiler refuses are compiled anyway,
/// with the check off, to show the verifier refuses them too: the compile errors are not spurious.
/// </summary>
public class KernelLoopTests
{
    private const uint Drop = 1, Pass = 2;

    internal static byte[] Frame(byte first, int length = 64)
    {
        var frame = new byte[length];
        for (var i = 0; i < frame.Length; i++)
            frame[i] = (byte)(i * 7 + 1);
        frame[0] = first;
        return frame;
    }

    private static uint Mix(uint a, uint b) => (a * 31) ^ (b + 7);

    /// <summary>The loop of each fixture, written out again: the verdict and the stored total for a frame.</summary>
    internal static readonly Dictionary<string, Func<byte[], (uint Action, ulong Total)>> Models = new()
    {
        ["Counted"] = _ => { ulong s = 0; for (uint i = 0; i < 16; i++) s += i * 3; return (Drop, s); },
        ["Clamped"] = f => { ulong s = 0; uint n = f[0]; for (uint i = 0; i < (n & 31u); i++) s += i * 3 + n; return (Drop, s); },
        ["Checked"] = f =>
        {
            uint n = f[0];
            if (n > 32) return (Pass, 0);
            ulong s = 0;
            for (uint i = 0; i < n; i++) s += i * 3 + n;
            return (Drop, s);
        },
        ["DownCount"] = f => { ulong s = 0; uint n = f[0]; for (var i = n & 15u; i > 0; i--) s += i * 5; return (Drop, s); },
        ["Strided"] = f => { ulong s = 0; uint n = f[0]; for (uint i = 0; i < 100; i += 7) s += i + n; return (Drop, s); },
        ["Wide"] = f => { ulong s = 0; uint n = f[0]; for (ulong i = 0; i < 40; i++) s += i * 3 + n; return (Drop, s); },
        ["Nested"] = f => { ulong s = 0; uint n = f[0]; for (uint i = 0; i < 8; i++) for (uint j = 0; j < 8; j++) s += i * j + n; return (Drop, s); },
        ["WithCall"] = f => { ulong s = 0; uint n = f[0]; for (uint i = 0; i < 8; i++) s += Mix(i, n); return (Drop, s); },
        ["WhileCapped"] = f =>
        {
            uint x = f[0] + 3u;
            var steps = 0;
            while (x != 1 && steps < 100)
            {
                x = (x & 1) != 0 ? 3 * x + 1 : x / 2;
                steps++;
            }

            return (Drop, (ulong)steps);
        },
        ["OverPacket"] = f => { ulong s = 0; for (var i = 0; i < 20 && 14 + i < f.Length; i++) s += f[14 + i]; return (Drop, s); },
        ["Pressure"] = f =>
        {
            ulong n = f[0], a = n, b = n + 1, c = n + 2, d = n + 3, e = n + 4, g = n + 6, h = n + 7, ff = n + 5;
            for (uint i = 0; i < 16; i++)
            {
                a += b; b += c; c += d; d += e; e += ff; ff += g; g += h; h += a ^ i;
            }

            return (Drop, a ^ b ^ c ^ d ^ e ^ ff ^ g ^ h);
        },
        ["DoWhile"] = _ =>
        {
            ulong s = 0;
            for (uint i = 0; i < 8; i++) for (uint j = 0; j < 16 - i; j++) s += j;
            for (uint i = 10; i > 1; i--) for (uint j = 0; j < i; j++) s += j;
            for (var i = 0; i < 4; i++) for (var j = 8; j > i; j--) s += (ulong)j;
            return (Drop, s);
        },
        ["SignedLower"] = f =>
        {
            int n = f[0] & 7, m = (sbyte)f[0];
            ulong s = 0;
            if (n > m) for (var j = 10; j > n; j--) s += 2 * (ulong)j;
            if (n >= m) for (var j = 10; j >= n; j--) s += (ulong)j;
            return (Drop, s);
        },
    };

    public static TheoryData<string, byte> Cases
    {
        get
        {
            var data = new TheoryData<string, byte>();
            foreach (var name in Models.Keys)
                foreach (byte first in new byte[] { 0, 1, 5, 15, 16, 31, 32, 33, 200, 255 })
                    data.Add(name, first);
            return data;
        }
    }

    [KernelTheory]
    [MemberData(nameof(Cases))]
    public void A_bounded_loop_is_accepted_and_does_what_the_model_says(string shape, byte first)
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Loop" + shape));
        var frame = Frame(first);

        var (action, total) = Models[shape](frame);
        Assert.Equal(action, obj.Programs["Run"].TestRun(frame));
        Assert.Equal(total, obj.Maps["total"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelTheory]
    [InlineData(14)]
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(33)]
    [InlineData(34)]
    [InlineData(35)]
    public void A_loop_over_the_packet_stops_where_the_packet_does(int length)
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("LoopOverPacket"));
        var frame = Frame(9, length);

        Assert.Equal(Drop, obj.Programs["Run"].TestRun(frame));
        Assert.Equal(Models["OverPacket"](frame).Total, obj.Maps["total"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelTheory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(64)]
    [InlineData(65)]
    public void A_loop_to_or_from_a_signed_limit_checked_from_above_is_accepted(int n)
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("LoopSignedLimit"));
        obj.Maps["limit"].AsTyped<uint, int>()[0u] = n;

        ulong expected = 0;
        if (n <= 64)
            for (var i = 1; i <= n; i++) expected += (ulong)(i - 1) + (ulong)i * 10_000 + 100_000_000;
        Assert.Equal(n <= 64 ? Drop : Pass, obj.Programs["Run"].TestRun(Frame(0)));
        Assert.Equal(expected, obj.Maps["total"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelFact]
    public void A_loop_writes_through_the_pointer_it_looked_up_last()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("LoopRelookup"));

        Assert.Equal(Pass, obj.Programs["Run"].TestRun(Frame(0)));
        var slots = obj.Maps["slots"].AsTyped<uint, ulong>();
        Assert.Equal([1UL, 1, 1, 1, 0], Enumerable.Range(0, 5).Select(i => slots[(uint)i]));
    }

    // ------------------------------------------------------------ what the verifier refuses

    private static byte[] CompileUnchecked(string name)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { CheckLoopBounds = false }).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);
        var bytes = ObjectWriter.Write(compiled, model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    [KernelTheory]
    [InlineData("LoopUnbounded")]
    [InlineData("LoopForever")]
    [InlineData("LoopHuge")]
    public void A_loop_the_compiler_refuses_is_refused_by_the_verifier_too(string name)
    {
        // The three fail differently (too complex, or an error code that depends on the kernel), but they all fail.
        var error = Assert.ThrowsAny<BpfException>(() => BpfObject.Load(CompileUnchecked(name)).Dispose());
        Assert.NotNull(error);
    }
}
