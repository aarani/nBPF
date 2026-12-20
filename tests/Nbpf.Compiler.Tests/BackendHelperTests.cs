using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Calls to helpers, which the backend now looks up in the generated table by name: the right id is called,
/// arguments land in R1 and R2, a 32-bit result is not trusted above its low half, and a 64-bit result held
/// across later calls survives them. The interpreter models each helper from the test.
/// </summary>
public class BackendHelperTests
{
    private const long Drop = 1, Pass = 2;

    private static readonly Lazy<BpfCode> Reads = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("HelperCalls", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);
        Assert.Empty(diagnostics);
        return Programs.FromCompiled(compiled.Functions.Single());
    });

    private static XdpEnvironment Environment(List<int> calls)
    {
        var environment = new XdpEnvironment();
        environment.AddMap("seen", 4, 8, 8);

        ulong Record(int id, ulong value) { calls.Add(id); return value; }
        environment.ScalarHelpers[5] = _ => Record(5, 1_000_000);                     // ktime_get_ns
        environment.ScalarHelpers[8] = _ => Record(8, 0xDEAD_BEEF_0000_0003);         // get_smp_processor_id: u32, garbage above
        environment.ScalarHelpers[118] = _ => Record(118, 77);                        // jiffies64
        environment.ScalarHelpers[23] = a => Record(23, a[1] == 0 ? 4ul : 0ul);         // redirect(ifindex, flags): XDP_REDIRECT, or XDP_ABORTED for flags it does not know
        environment.ScalarHelpers[125] = _ => Record(125, 2_000_000);                 // ktime_get_boot_ns
        return environment;
    }

    [Fact]
    public void Each_call_is_made_with_the_tables_helper_id_and_its_result_stored()
    {
        var calls = new List<int>();
        var environment = Environment(calls);
        var packet = new byte[] { 5, 0, 0, 0 };

        Assert.Equal(Drop, environment.Run(Reads.Value, packet));

        // In the order the C# calls them, each exactly once.
        Assert.Equal([8, 5, 125, 118, 23], calls);
        Assert.Equal(3ul, environment.Map("seen").Value(0));     // the low half of 0xDEADBEEF00000003, zero-extended by the compiler
        Assert.Equal(1_000_000ul, environment.Map("seen").Value(1)); // held in a register across three calls
        Assert.Equal(2_000_000ul, environment.Map("seen").Value(2));
        Assert.Equal(77ul, environment.Map("seen").Value(3));
        Assert.Equal(0ul, environment.Map("seen").Value(4));     // the first packet byte, 5, reached R2 as flags: not understood
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(255)]
    public void The_argument_is_the_packet_byte_the_program_read(byte level)
    {
        var environment = Environment([]);
        Assert.Equal(Drop, environment.Run(Reads.Value, [level, 9, 9, 9]));
        Assert.Equal(level == 0 ? 4ul : 0ul, environment.Map("seen").Value(4)); // the byte arrived as the second argument
    }

    [Fact]
    public void A_frame_too_short_to_hold_the_byte_calls_nothing()
    {
        var calls = new List<int>();
        Assert.Equal(Pass, Environment(calls).Run(Reads.Value, []));
        Assert.Empty(calls);
    }
}
