using Nbpf.Btf;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Object;
using Nbpf.Compiler.Verify;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The path from an instruction number in a verifier log back to a C# line: the loader's segments (which run of the
/// linked program came from where in the object) and the object's <c>.BTF.ext</c> line info. Checked on the host by
/// asking, for every instruction of every linked program, the line the compiler itself recorded for it.
/// </summary>
public class LineMapTests
{
    private static (CompiledModule Compiled, byte[] Object) Compile(string name)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        var bytes = ObjectWriter.Write(compiled, model, diagnostics)!;
        Assert.Empty(diagnostics);
        return (compiled, bytes);
    }

    /// <summary>Every map and data section the object would create, with a made-up fd, so the linker can run without a kernel.</summary>
    private static Dictionary<string, int> FakeFds(IElfObject elf)
    {
        var btf = BtfReader.Read(elf.FindSection(".BTF")!.Data);
        return BpfMapPlanner.Plan(elf, btf).Select((spec, i) => (spec.Name, Fd: 100 + i)).ToDictionary(p => p.Name, p => p.Fd);
    }

    [Theory]
    [InlineData("XdpDrop")]
    [InlineData("Subprograms")]      // a program and a callee
    [InlineData("PackedFields")]     // several programs, one callee, shared
    [InlineData("TailCalls")]        // two programs that share a callee
    [InlineData("LoopWithCall")]
    [InlineData("Events")]
    public void Every_instruction_of_a_linked_program_maps_to_the_line_the_compiler_gave_it(string name)
    {
        var (compiled, bytes) = Compile(name);
        var elf = ElfReader.Read(bytes);
        var map = new LineMap(bytes);
        var bySymbol = compiled.Functions.ToDictionary(f => ObjectWriter.SymbolName(f.Source));

        var checkedInstructions = 0;
        foreach (var program in BpfLinker.Link(elf, FakeFds(elf)))
        {
            Assert.Equal(program.Insns.Length, program.Segments.Sum(s => s.Count));
            foreach (var segment in program.Segments)
            {
                // The function this run was copied from: the program's own symbol, or the .text symbol at that offset.
                var symbol = segment.Section == ".text"
                    ? elf.Symbols.Single(s => s.Type == ElfSymbolType.Func && elf.Sections[s.SectionIndex].Name == ".text" && s.Value == (ulong)segment.SectionInsn * 8).Name
                    : program.Name;
                var function = bySymbol[symbol];
                Assert.Equal(function.Instructions.Length, segment.Count);

                for (var i = 0; i < segment.Count; i++)
                {
                    if (function.Lines[i] is not { } expected)
                        continue;
                    var actual = map.Find(program.Segments, segment.FirstInsn + i);
                    Assert.True(actual is { } found && (found.File, found.Line) == (expected.File, expected.Line),
                        $"{program.Name} instruction {segment.FirstInsn + i} ({symbol} #{i}): expected {expected}, got {actual}");
                    checkedInstructions++;
                }
            }
        }

        Assert.True(checkedInstructions >= 10);
    }

    [Fact]
    public void A_program_with_callees_is_in_several_segments_that_tile_it()
    {
        var (_, bytes) = Compile("Subprograms");
        var elf = ElfReader.Read(bytes);
        var program = Assert.Single(BpfLinker.Link(elf, FakeFds(elf)));

        Assert.True(program.Segments.Count >= 2);
        Assert.Equal("xdp", program.Segments[0].Section);
        Assert.All(program.Segments.Skip(1), s => Assert.Equal(".text", s.Section));
        // Back to back, from the start: nothing is skipped or counted twice.
        var next = 0;
        foreach (var segment in program.Segments)
        {
            Assert.Equal(next, segment.FirstInsn);
            next += segment.Count;
        }

        Assert.Equal(program.Insns.Length, next);
    }

    [Fact]
    public void An_instruction_outside_every_segment_has_no_line()
    {
        var (_, bytes) = Compile("XdpDrop");
        var elf = ElfReader.Read(bytes);
        var program = Assert.Single(BpfLinker.Link(elf, FakeFds(elf)));

        Assert.Null(new LineMap(bytes).Find(program.Segments, program.Insns.Length + 5));
        Assert.Null(new LineMap(bytes).Find([], 0));
    }
}
