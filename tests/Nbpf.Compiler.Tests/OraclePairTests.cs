using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The oracle pairs that need nothing but a packet and an array map, in the interpreter, so that they are compared on every machine and not only where a
/// kernel runs them (<see cref="KernelOraclePairTests"/>): the compiled program and clang's must return the same and leave the same bytes in the map, on
/// every truncation of every frame. The interpreter faults on a read outside the packet, so a pass also means no bounds check was missing, in either.
/// </summary>
public class OraclePairTests
{
    private static (long Action, string Map) Run(BpfCode code, string map, int valueSize, bool tc, byte[] frame)
    {
        var environment = new XdpEnvironment { TrafficControl = tc };
        var values = environment.AddMap(map, keySize: 4, valueSize: valueSize, maxEntries: 1);
        var action = environment.Run(code, frame);
        return (action, Convert.ToHexString(values.Bytes(0)));
    }

    private static BpfCode Compiled(string fixture, string program)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + fixture, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);
        Assert.Empty(diagnostics);
        return Programs.FromCompiled(compiled.Functions.Single(f => f.Name == $"{fixture}.{program}"));
    }

    [Theory]
    [InlineData("LoopOverPacket", "Run", "xdp", "total", 8)]
    [InlineData("PacketRewrite", "Rewrite", "xdp", "after", 16)]
    [InlineData("TcClassifier", "Classify", "tc", "seen", 8)]
    public void The_compiled_program_agrees_with_clang_on_every_truncation_of_every_frame(string fixture, string program, string section, string map, int valueSize)
    {
        var clang = Programs.FromObject(Path.Combine(AppContext.BaseDirectory, "Oracles", fixture + ".bpf.o"), section, program);
        var ours = Compiled(fixture, program);
        var answers = new HashSet<(long, string)>();
        var frames = Frames.All().Append(("a broadcast frame", Enumerable.Repeat((byte)0xFF, 60).ToArray()));
        foreach (var (name, frame) in frames)
        {
            for (var length = 0; length <= frame.Length; length++)
            {
                var prefix = frame[..length];
                var expected = Run(clang, map, valueSize, section == "tc", prefix);
                var actual = Run(ours, map, valueSize, section == "tc", prefix);
                Assert.True(expected == actual, $"{fixture}.{program}, {name}, {length} of {frame.Length} bytes: clang {expected}, compiled {actual}");
                answers.Add(expected);
            }
        }

        // The comparison is not of two programs that do nothing: the frames gave different answers.
        Assert.True(answers.Count >= 2, string.Join(" ", answers));
    }
}
