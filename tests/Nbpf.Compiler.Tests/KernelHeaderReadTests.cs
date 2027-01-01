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
/// The <see cref="HeaderReads"/> fixture in the running kernel, so that the verifier reads what the compiler makes of a header read, and the helpers that
/// move and write a packet are the kernel's own: after a write into the packet, after a helper that moves it or writes into it, and after a call of a
/// function that does either, a program reads from its local what the header was when it was read. Each program is run as the compiler writes it and as the
/// plain translation, which copies every header, and both are held to the same answers (<see cref="HeaderReadModel"/>).
/// </summary>
public class KernelHeaderReadTests
{
    private static byte[] Object(string fixture, bool optimize)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + fixture, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { Optimize = optimize }).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    private static readonly Lazy<byte[]> Optimized = new(() => Object("HeaderReads", optimize: true));
    private static readonly Lazy<byte[]> Unoptimized = new(() => Object("HeaderReads", optimize: false));

    /// <summary>Runs a program on every truncation of the frames and holds it to the model. Returns how many runs went to the program's end.</summary>
    private static int Check(BpfObject obj, string program, string build)
    {
        var seen = obj.Maps["seen"].AsTyped<uint, HeaderSeen>();
        var finished = 0;
        foreach (var (name, whole) in Frames.All())
        {
            for (var length = 14; length <= whole.Length; length++)
            {
                var frame = whole[..length];
                seen[0u] = default;
                uint action;
                try
                {
                    action = obj.Programs[program].TestRun(frame);
                }
                catch (BpfException)
                {
                    continue; // newer kernels refuse a traffic control test run whose IP frame is too short for its header
                }

                var expected = HeaderReadModel.Expected(program, frame);
                var actual = (action, seen[0u]);
                Assert.True(expected.Equals(actual),
                    $"{program} ({build}), {name}, {length} of {whole.Length} bytes: expected {expected.Action} {HeaderReadModel.Describe(expected.Seen)}, got {action} {HeaderReadModel.Describe(actual.Item2)}");
                finished += actual.Item2.Done == 1 ? 1 : 0;
            }
        }

        return finished;
    }

    public static TheoryData<string> XdpPrograms() =>
        new(HeaderReadModel.Plain.Select(p => p.Program).Concat(HeaderReadModel.WithHelpers.Where(p => p != "AfterTcBytesWereStored")));

    [KernelTheory]
    [MemberData(nameof(XdpPrograms))]
    public void A_program_reads_from_its_local_what_the_header_was_when_it_was_read(string program)
    {
        using var optimized = BpfObject.Load(Optimized.Value);
        using var plain = BpfObject.Load(Unoptimized.Value);

        Assert.True(Check(plain, program, "the plain translation") > 0);
        Assert.True(Check(optimized, program, "optimized") > 0);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void After_a_traffic_control_helper_stored_bytes_the_local_holds_what_it_read()
    {
        using var optimized = BpfObject.Load(Optimized.Value);
        using var plain = BpfObject.Load(Unoptimized.Value);

        Assert.True(Check(plain, "AfterTcBytesWereStored", "the plain translation") > 0);
        Assert.True(Check(optimized, "AfterTcBytesWereStored", "optimized") > 0);
    }

    // bpf_xdp_store_bytes is of Linux 5.18.
    [KernelFact(MinKernel = "5.18")]
    public void After_a_helper_wrote_into_the_packet_where_it_is_the_local_holds_what_it_read()
    {
        using var optimized = BpfObject.Load(Object("XdpFragsHeaderRead", optimize: true));
        using var plain = BpfObject.Load(Object("XdpFragsHeaderRead", optimize: false));

        Assert.True(Check(plain, "AfterBytesWereStored", "the plain translation") > 0);
        Assert.True(Check(optimized, "AfterBytesWereStored", "optimized") > 0);
    }

    [KernelFact]
    public void The_verifier_accepts_every_program_with_the_optimizer_and_without_it()
    {
        using var optimized = BpfObject.Load(Optimized.Value);
        using var plain = BpfObject.Load(Unoptimized.Value);

        Assert.Equal(plain.Programs.Select(p => p.Key).Order(), optimized.Programs.Select(p => p.Key).Order());
        Assert.Equal(HeaderReadModel.Plain.Length + HeaderReadModel.WithHelpers.Length, optimized.Programs.Count());
    }
}
