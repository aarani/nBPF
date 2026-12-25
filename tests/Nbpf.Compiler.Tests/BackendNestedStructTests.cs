using System.Buffers.Binary;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A struct nested at an offset that is no multiple of 8 is cleared and read into with aligned stores only, on the interpreter and in the kernel.</summary>
public class BackendNestedStructTests
{
    private const uint Drop = 1, Pass = 2;

    /// <summary>What the program leaves in the map: the tag, and the twelve bytes of the packet, or zeros when the packet is shorter.</summary>
    private static ulong Model(byte[] packet)
    {
        ulong Word(int at) => packet.Length >= 12 ? BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(at)) : 0;
        return 7 + Word(0) * 3 + Word(4) * 5 + Word(8) * 7;
    }

    [Fact]
    public void Clearing_and_reading_into_a_nested_struct_never_stores_across_an_alignment_boundary()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("NestedStructs", StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);
        var program = Programs.FromCompiled(Assert.Single(compiled.Functions));

        var random = new Random(32);
        for (var run = 0; run < 200; run++)
        {
            var packet = new byte[random.Next(0, 24)];
            random.NextBytes(packet);
            var environment = new XdpEnvironment();
            environment.AddMap("folded", 4, 8, 1);

            // The interpreter faults on a misaligned stack access.
            var action = environment.Run(program, packet);

            Assert.Equal(packet.Length >= 12 ? Drop : Pass, action);
            Assert.Equal(Model(packet), environment.Map("folded").Value(0));
        }
    }

    [KernelFact]
    public void Clearing_and_reading_into_a_nested_struct_passes_the_verifier()
    {
        using var obj = Nbpf.Core.ObjectFile.BpfObject.Load(ObjectWriterTests.WriteObject("NestedStructs"));
        var folded = obj.Maps["folded"].AsTyped<uint, ulong>();
        var packet = new byte[64];
        new Random(32).NextBytes(packet);

        Assert.Equal(Drop, obj.Programs["ReadsIntoANestedStruct"].TestRun(packet));
        Assert.Equal(Model(packet), folded[0u]);
    }
}
