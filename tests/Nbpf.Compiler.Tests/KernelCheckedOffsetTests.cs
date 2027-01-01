using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Object;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The <c>CheckedOffsets</c> fixture in the running kernel. The compiler leaves out the comparison it puts before a variable packet offset where the program's
/// own comparison bounded the value, and a mask such a comparison made redundant; whether the verifier of this kernel has the bound too is what loading
/// says. Each program then answers what the model says, as the compiler writes it and as the plain translation.
/// </summary>
public class KernelCheckedOffsetTests
{
    private static byte[] Object(bool optimize)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".CheckedOffsets", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { Optimize = optimize }).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    public static TheoryData<string> Programs() => new(CheckedOffsetModel.Programs);

    [KernelTheory]
    [MemberData(nameof(Programs))]
    public void A_byte_at_an_offset_the_program_checked_is_read_as_the_model_reads_it(string program)
    {
        using var optimized = BpfObject.Load(Object(optimize: true));
        using var plain = BpfObject.Load(Object(optimize: false));

        var answers = new HashSet<uint>();
        foreach (var whole in CheckedOffsetModel.Frames())
        {
            // 14 bytes is the least a test run of an XDP program takes.
            for (var length = 14; length <= whole.Length; length++)
            {
                var frame = whole[..length];
                var expected = CheckedOffsetModel.Expected(program, frame);
                Assert.True(expected == plain.Programs[program].TestRun(frame), $"{program} (the plain translation), {length} bytes of {Convert.ToHexString(whole[14..34])}");
                Assert.True(expected == optimized.Programs[program].TestRun(frame), $"{program} (optimized), {length} bytes of {Convert.ToHexString(whole[14..34])}");
                answers.Add(expected);
            }
        }

        Assert.Superset(new HashSet<uint> { CheckedOffsetModel.Drop, CheckedOffsetModel.Pass, CheckedOffsetModel.Tx }, answers);
        Assert.Equal(3, answers.Count);
    }
}
