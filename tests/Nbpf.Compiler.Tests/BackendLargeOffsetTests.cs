using System.Runtime.InteropServices;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Accesses past the signed 16-bit offset of a load or store, in a map value of 40000 bytes.</summary>
public class BackendLargeOffsetTests
{
    private const long Drop = 1, Pass = 2;

    private static (XdpEnvironment Environment, ArrayMapRuntime Values, BpfCode Code) Compile(string program)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".LargeValues", StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);

        var environment = new XdpEnvironment();
        var values = environment.AddMap("values", keySize: 4, valueSize: 40000, maxEntries: 1);
        return (environment, values, Programs.FromCompiled(compiled.Functions.Single(f => f.Name.EndsWith(program, StringComparison.Ordinal))));
    }

    [Fact]
    public void A_spill_slot_past_the_16_bit_offset_is_a_diagnostic()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".XdpDrop", StringComparison.Ordinal)));
        var machine = new MFunction(new IlToIr(model, diagnostics).BuildModule().Functions.First());
        var block = new MBlock("entry");
        block.Insts.Add(new MInst { Kind = MKind.Insn, Opcode = Isa.Load(8), Dst = 0, Src = MFunction.Reg10, Off = short.MinValue - 8 });
        machine.Blocks.Add(block);

        Assert.Null(Emitter.Emit(machine, spillBytes: 0, diagnostics));
        Assert.Equal(DiagnosticCodes.StackLimit, Assert.Single(diagnostics).Code);
    }

    private static byte[] Value(LargeValue value) => MemoryMarshal.AsBytes(new ReadOnlySpan<LargeValue>(in value)).ToArray();

    [Fact]
    public void A_large_value_is_zeroed_and_read_and_written_past_the_16_bit_offset()
    {
        var (environment, values, code) = Compile("Reset");
        var bytes = values.Regions.Single().Data;
        bytes.AsSpan().Fill(0xAA);
        MemoryMarshal.Write(bytes.AsSpan(39992), 41ul);

        Assert.Equal(Pass, environment.Run(code, []));

        Assert.Equal(Value(new LargeValue { First = 41, Edge = 41, Far = 42 }), values.Bytes(0));
    }

    [Fact]
    public void A_large_value_is_copied_from_the_packet_or_zeroed()
    {
        var (environment, values, code) = Compile("Copy");
        var packet = new byte[40000];
        new Random(1).NextBytes(packet);

        Assert.Equal(Pass, environment.Run(code, packet));
        Assert.Equal(packet, values.Bytes(0));

        Assert.Equal(Drop, environment.Run(code, packet[..100]));
        Assert.Equal(new byte[40000], values.Bytes(0));
    }

    [KernelFact]
    public void The_verifier_accepts_the_addresses_and_the_kernel_reads_back_what_was_written()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("LargeValues"));
        var values = obj.Maps["values"].AsTyped<uint, LargeValue>();
        var filled = new byte[40000];
        filled.AsSpan().Fill(0xAA);
        var value = MemoryMarshal.Read<LargeValue>(filled);
        value.Far = 41;
        values.Update(0u, value);

        Assert.Equal((uint)Pass, obj.Programs["Reset"].TestRun(new byte[64]));

        Assert.True(values.TryGetValue(0u, out var after));
        Assert.Equal(Value(new LargeValue { First = 41, Edge = 41, Far = 42 }), Value(after));

        // Too short for a value, so the copy's other path: the value is zeroed.
        Assert.Equal((uint)Drop, obj.Programs["Copy"].TestRun(new byte[64]));
        Assert.True(values.TryGetValue(0u, out after));
        Assert.Equal(new byte[40000], Value(after));
    }
}
