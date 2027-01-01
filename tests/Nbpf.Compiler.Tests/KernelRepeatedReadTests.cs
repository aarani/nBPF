using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Object;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The <see cref="RepeatedReads"/> fixture in the running kernel: a field loaded once for two reads, a stored value read back without a load, a phi where two
/// stores meet. Each program is run as the compiler writes it and as the plain translation, which loads at every read, and both are held to the same action
/// and the same four numbers.
/// </summary>
public class KernelRepeatedReadTests
{
    internal static readonly string[] All =
    [
        "FieldReadAgain", "PacketWrittenBetween", "CallBetween", "StoredThenRead", "StoredOnTwoWays", "StoredInALoop", "ComputedTwice", "ComputedAfterAComparison",
    ];

    private static byte[] Object(string fixture, bool optimize)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + fixture, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { Optimize = optimize }).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    public static TheoryData<string> Programs() => new(All);

    [KernelTheory]
    [MemberData(nameof(Programs))]
    public void A_program_answers_as_its_plain_translation_does(string program) => SameAsPlain("RepeatedReads", program);

    /// <summary>
    /// Loads a fixture as the compiler writes it and as the plain translation, runs one of its programs on every truncation of the test frames, and holds
    /// the two to the same action and the same four numbers in slot 0 of <c>seen</c>.
    /// </summary>
    internal static void SameAsPlain(string fixture, string program)
    {
        using var optimized = BpfObject.Load(Object(fixture, optimize: true));
        using var plain = BpfObject.Load(Object(fixture, optimize: false));

        (uint Action, ReadsSeen Seen)? Run(BpfObject obj, byte[] frame)
        {
            var seen = obj.Maps["seen"].AsTyped<uint, ReadsSeen>();
            seen[0u] = default;
            try
            {
                return (obj.Programs[program].TestRun(frame), seen[0u]);
            }
            catch (BpfException)
            {
                return null; // a frame this kernel's test run does not take
            }
        }

        var answers = new HashSet<(uint, ReadsSeen)>();
        foreach (var (name, whole) in Frames.All())
        {
            for (var length = 14; length <= whole.Length; length++)
            {
                var frame = whole[..length];
                if (Run(plain, frame) is not { } expected)
                    continue;
                var actual = Run(optimized, frame);
                Assert.True(expected.Equals(actual), $"{program}, {name}, {length} of {whole.Length} bytes: plain {Describe(expected)}, optimized {(actual is { } a ? Describe(a) : "refused")}");
                answers.Add(expected);
            }
        }

        // Some frames are too short and some are read to the end, with more than one header among them.
        Assert.True(answers.Count >= 3, string.Join(" ", answers.Select(Describe)));
    }

    private static string Describe((uint Action, ReadsSeen Seen) answer) => $"{answer.Action}:{answer.Seen.A},{answer.Seen.B},{answer.Seen.C},{answer.Seen.D}";
}
