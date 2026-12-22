using System.Buffers.Binary;
using Nbpf.Btf;
using Nbpf.Core.Insns;
using Nbpf.Core.ObjectFile;
using Nbpf.Shared;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// <c>.BTF.ext</c> offsets, moved from bytes in an ELF section to instructions of the linked program, and the calls that have to be linked for that
/// to be right. Pure — no syscalls.
/// </summary>
public class ProgramBtfInfoTests
{
    private static ProgramBtfInfo Info(IReadOnlyList<BpfInsnSegment> segments) =>
        ProgramBtfInfo.For(7, segments, SubprogFixture.BtfExt, BtfRecords.StringOffsets(SubprogFixture.Btf));

    private static uint U32(byte[] bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));

    [Fact]
    public void Every_function_the_program_reaches_is_appended_once_and_called()
    {
        var linked = SubprogFixture.Linked;

        // The program, then global_fn, mid and leaf: the calls between mid, leaf and global_fn have no relocation.
        Assert.Equal(4, linked.Segments.Count);
        Assert.Equal(linked.Insns.Length, linked.Segments.Sum(s => s.Count));
        var starts = linked.Segments.Skip(1).Select(s => s.FirstInsn).ToHashSet();
        var targets = linked.Insns
            .Select((insn, i) => (insn, i))
            .Where(c => c.insn.OpCode == Asm.CallOpCode && (byte)c.insn.Src == Asm.PseudoCall)
            .Select(c => c.i + 1 + c.insn.Imm)
            .ToList();

        Assert.Equal(5, targets.Count); // program → global_fn, mid; global_fn → mid; mid → leaf, twice
        Assert.Equal(starts, targets.ToHashSet());
    }

    [Fact]
    public void There_is_a_function_record_at_the_start_of_each_subprogram()
    {
        var linked = SubprogFixture.Linked;
        var btf = BtfReader.Read(SubprogFixture.Btf);
        var info = Info(linked.Segments);

        Assert.Equal(linked.Segments.Count, info.FuncInfoCount);
        var names = new List<string>();
        for (var i = 0; i < info.FuncInfoCount; i++)
        {
            Assert.Equal((uint)linked.Segments[i].FirstInsn, U32(info.FuncInfo!, i * ProgramBtfInfo.FuncInfoSize));
            var type = btf.Types[(int)U32(info.FuncInfo!, i * ProgramBtfInfo.FuncInfoSize + 4) - 1];
            names.Add(Assert.IsAssignableFrom<IBtfFunc>(type).Name);
        }

        Assert.Equal(["subprog_calls", "global_fn", "mid", "leaf"], names);
    }

    [Fact]
    public void Line_records_rise_through_the_program_and_start_each_subprogram()
    {
        var linked = SubprogFixture.Linked;
        var btf = SubprogFixture.Btf;
        var info = Info(linked.Segments);

        var at = Enumerable.Range(0, info.LineInfoCount).Select(i => U32(info.LineInfo!, i * ProgramBtfInfo.LineInfoSize)).ToList();
        Assert.Equal(at.Order().Distinct(), at);
        Assert.All(linked.Segments, s => Assert.Contains((uint)s.FirstInsn, at));
        Assert.All(at, insn => Assert.True(insn < linked.Insns.Length));

        for (var i = 0; i < info.LineInfoCount; i++)
        {
            var record = i * ProgramBtfInfo.LineInfoSize;
            Assert.EndsWith("subprog-calls.bpf.c", BtfRecords.String(btf, U32(info.LineInfo!, record + 4)));
            Assert.True(U32(info.LineInfo!, record + 12) >> 10 > 0); // a line number
        }

        // The last line of the object's records for leaf is the one at the same place in the linked program.
        var leaf = linked.Segments[^1];
        var own = SubprogFixture.BtfExt.LineInfo.Single(s => s.SectionName == ".text").Records
            .Where(r => r.InsnByteOffset / 8 >= leaf.SectionInsn && r.InsnByteOffset / 8 < leaf.SectionInsn + leaf.Count)
            .MaxBy(r => r.InsnByteOffset);
        var last = (info.LineInfoCount - 1) * ProgramBtfInfo.LineInfoSize;
        Assert.Equal((uint)(leaf.FirstInsn + own.InsnByteOffset / 8 - leaf.SectionInsn), U32(info.LineInfo!, last));
        Assert.Equal(own.SourceLine, BtfRecords.String(btf, U32(info.LineInfo!, last + 8)));
        Assert.Equal((own.LineNumber << 10) | own.ColumnNumber, U32(info.LineInfo!, last + 12));
    }

    [Fact]
    public void A_subprogram_the_object_says_nothing_of_leaves_both_out()
    {
        var segments = SubprogFixture.Linked.Segments.ToList();
        segments[^1] = segments[^1] with { Section = "elsewhere" };

        var info = Info(segments);

        Assert.Null(info.FuncInfo);
        Assert.Null(info.LineInfo);
        Assert.Equal(0, info.FuncInfoCount + info.LineInfoCount);
    }
}
