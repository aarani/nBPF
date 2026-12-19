using System.Buffers.Binary;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What the XDP fixture does not reach, run on the interpreter against a C# model of each program:
/// struct fields at odd offsets (stack accesses must be aligned, so they are read in pieces), atomics
/// that return the old value in 32 and 64 bits, and a struct assembled field by field.
/// </summary>
public class BackendPackedFieldsTests
{
    private const long Aborted = 0, Drop = 1, Pass = 2;

    private static readonly Lazy<Dictionary<string, BpfCode>> Programs_ = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("PackedFields", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);
        Assert.Empty(diagnostics);
        return compiled.Functions.ToDictionary(f => f.Name, Programs.FromCompiled);
    });

    private static BpfCode Program(string name) => Programs_.Value["PackedFields." + name];

    private static XdpEnvironment Environment(ulong tally = 0, uint small = 0)
    {
        var environment = new XdpEnvironment();
        environment.AddMap("folded", 4, 8, 1);
        environment.AddMap("tally", 4, 8, 1).Set(0, tally);
        environment.AddMap("small", 4, 4, 1).Set(0, small);
        return environment;
    }

    [Fact]
    public void Fields_at_odd_offsets_are_read_correctly_and_never_with_a_misaligned_stack_access()
    {
        var random = new Random(31);
        var dropped = 0;
        for (var run = 0; run < 600; run++)
        {
            var packet = new byte[random.Next(0, 40)];
            random.NextBytes(packet);
            var environment = Environment();

            var action = environment.Run(Program("FoldsOddFields"), packet);

            if (packet.Length < 15)
            {
                Assert.Equal(Pass, action);
                Assert.Equal(0ul, environment.Map("folded").Value(0));
                continue;
            }

            // The model: a packed struct { byte A; ushort B; uint C; ulong D } at the start of the packet.
            ulong a = packet[0], b = BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(1));
            ulong c = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(3)), d = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(7));
            Assert.Equal(Drop, action);
            Assert.Equal(((a + (b << 8)) ^ (c * 31 + d)), environment.Map("folded").Value(0));
            dropped++;
        }

        Assert.True(dropped > 300);
    }

    [Theory]
    [InlineData(0ul, Pass)]
    [InlineData(2ul, Pass)]
    [InlineData(5ul, Pass)] // old > 5 is false
    [InlineData(6ul, Drop)]
    [InlineData(1000ul, Drop)]
    [InlineData(ulong.MaxValue, Drop)]
    public void A_64_bit_fetch_add_returns_the_old_value_and_adds(ulong initial, long expectedAction)
    {
        var environment = Environment(tally: initial);

        Assert.Equal(expectedAction, environment.Run(Program("FetchesTheOldValue"), []));
        Assert.Equal(unchecked(initial + 3), environment.Map("tally").Value(0));
    }

    [Theory]
    [InlineData(0u, 3u)]
    [InlineData(2u, 5u)]
    [InlineData(3u, 6u)] // before the second add the value is 4, which is not above 4: Pass
    [InlineData(4u, 7u)] // 5, which is: Drop
    [InlineData(0xFFFFFFFEu, 1u)] // wraps at 32 bits: a 64-bit add would touch four bytes the value does not own
    public void A_32_bit_atomic_works_on_four_bytes_and_wraps_there(uint initial, uint expectedFinal)
    {
        var environment = Environment(small: initial);

        var action = environment.Run(Program("AddsToAThirtyTwoBitValue"), []);

        // The program adds 1, then fetch-adds 2, and drops when the value before the second add is above 4.
        var before = unchecked(initial + 1);
        Assert.Equal(before > 4 ? Drop : Pass, action);
        Assert.Equal(expectedFinal, (uint)environment.Map("small").Value(0));
    }

    [Fact]
    public void A_struct_assigned_field_by_field_is_handed_over_whole()
    {
        // Weigh = Source + Port * 3 + Flag = 7 + 240 + 1 = 248, over 100.
        Assert.Equal(Drop, Environment().Run(Program("FillsAStructFieldByField"), [], Programs_.Value));
    }

    [Fact]
    public void Without_a_map_value_the_program_aborts_instead_of_dereferencing_null()
    {
        var environment = new XdpEnvironment();
        environment.AddMap("folded", 4, 8, 0); // no entries: every lookup misses
        environment.AddMap("tally", 4, 8, 0);
        environment.AddMap("small", 4, 4, 0);

        Assert.Equal(Aborted, environment.Run(Program("FetchesTheOldValue"), []));
        Assert.Equal(Aborted, environment.Run(Program("AddsToAThirtyTwoBitValue"), []));
    }
}
