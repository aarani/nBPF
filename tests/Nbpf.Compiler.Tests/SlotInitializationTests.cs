using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Object;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Which stack slots are zeroed when their address is used in a way the analysis cannot follow (<see cref="SlotInitialization"/>).</summary>
public sealed class SlotInitializationTests : IDisposable
{
    private const string Source = """
        using Nbpf.Kernel;

        [BpfObject]
        public static unsafe class Slots
        {
            public struct Pair { public uint A; public uint B; }

            [Xdp]
            public static XdpAction Indexed(XdpContext ctx)
            {
                Pair pair;
                pair.A = 1;
                var sum = 0;
                for (var i = 0; i < 8; i++) sum += ((byte*)&pair)[i];
                return sum == 1 ? XdpAction.Pass : XdpAction.Drop;
            }

            [Xdp]
            public static XdpAction Merged(XdpContext ctx)
            {
                if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Aborted;
                ulong x, y;
                *(uint*)&x = 1;
                *(uint*)&y = 2;
                var chosen = first != 0 ? (byte*)&x : (byte*)&y;
                return chosen[4] == 0 ? XdpAction.Pass : XdpAction.Drop;
            }

            [Xdp]
            public static XdpAction Subtracted(XdpContext ctx)
            {
                ulong x;
                *(uint*)&x = 1;
                var end = (byte*)&x + 8;
                return *(end - 4) == 0 ? XdpAction.Pass : XdpAction.Drop;
            }

            [Xdp]
            public static XdpAction WrittenFirst(XdpContext ctx)
            {
                ulong whole = 0x0101010101010101;
                var sum = 0;
                for (var i = 0; i < 8; i++) sum += ((byte*)&whole)[i];
                return sum == 8 ? XdpAction.Pass : XdpAction.Drop;
            }
        }
        """;

    private readonly string _directory = Directory.CreateTempSubdirectory("nbpf-slots-").FullName;

    private readonly AssemblySet _set = new(); // open until the object has been written from it

    public void Dispose()
    {
        _set.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    private (IrModule Module, BpfObjectModel Model) Build()
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal))
            .Append(IlCorpus.KernelPath)
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
        var path = Path.Combine(_directory, "Slots.dll");
        var emitted = CSharpCompilation.Create("Slots", [CSharpSyntaxTree.ParseText(Source)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, allowUnsafe: true)).Emit(path);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));

        _set.Open(IlCorpus.KernelPath);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(_set.Open(path), diagnostics));
        var module = new IlToIr(model, diagnostics).BuildModule();
        Assert.Empty(diagnostics);
        return (module, model);
    }

    [Theory]
    [InlineData("Indexed", 1)]
    [InlineData("Merged", 2)]
    [InlineData("Subtracted", 1)]
    [InlineData("WrittenFirst", 0)]
    public void A_slot_is_zeroed_when_an_address_the_analysis_cannot_follow_is_made_before_it_is_written(string program, int zeroed)
    {
        var function = Build().Module.Functions.Single(f => f.Method.Name == program);

        var slots = SlotInitialization.SlotsNeedingZero(function).Where(s => s.Size == 8).ToList();
        var labelled = IrPrinter.Print(function).Split('\n').Count(l => l.StartsWith("  slot ", StringComparison.Ordinal) && l.Contains(", zeroed"));
        var text = Disassembler.Format(BackendCompiler.Compile(function, new DiagnosticBag())!);

        Assert.Equal(zeroed, slots.Count);
        Assert.Equal(zeroed, labelled);
        Assert.Equal(zeroed, text.Split('\n').Count(l => l.Contains("*(u64 *)(r10 - ") && l.TrimEnd().EndsWith("= 0x0", StringComparison.Ordinal)));
    }

    [KernelFact]
    public void The_zeroed_bytes_read_as_zero_in_the_kernel()
    {
        var (module, model) = Build();
        var diagnostics = new DiagnosticBag();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);

        using var obj = BpfObject.Load(bytes!);
        foreach (var program in new[] { "Indexed", "Merged", "Subtracted", "WrittenFirst" })
            Assert.Equal(2u, obj.Programs[program].TestRun(new byte[64])); // XDP_PASS
    }
}
