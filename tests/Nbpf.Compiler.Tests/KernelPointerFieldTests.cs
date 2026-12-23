using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary><c>KPtr.IsNull</c> on a pointer that is kept in memory.</summary>
public class KernelPointerFieldTests
{
    [Fact]
    public void IsNull_on_a_field_tests_the_pointer_loaded_from_it()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".KernelPointerFields", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        Assert.Empty(diagnostics);

        // The tests of a pointer against null: the two lookups', and the two of the field, each of a load.
        var tested = module.Functions.SelectMany(f => f.Blocks).SelectMany(b => b.Insts)
            .Where(i => i is { Op: Op.Compare, CmpOp: CmpOp.Eq } && i.Operands[0].Shape == IrShape.Ptr)
            .Select(i => i.Operands[0].Op)
            .ToList();

        Assert.Equal(2, tested.Count(op => op == Op.Load));
        Assert.Equal(2, tested.Count(op => op == Op.MapLookup));
        Assert.Equal(4, tested.Count);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void IsNull_on_a_field_of_a_map_value_says_whether_a_pointer_is_stored()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("KernelPointerFields"));
        var holders = obj.Maps["holders"].AsTyped<uint, ulong>();
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        obj.Programs["Look"].TestRun(new byte[64]);
        Assert.Equal(3ul, seen[0u]);

        holders[0u] = 0xffff_8880_0000_0000; // the program only compares it
        obj.Programs["Look"].TestRun(new byte[64]);
        Assert.Equal(0ul, seen[0u]);
    }
}
