using System.Buffers.Binary;
using Nbpf.Btf;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// The <c>func_info</c> and <c>line_info</c> records one linked program is loaded with, as <c>BPF_PROG_LOAD</c> takes them: which BTF function starts at each
/// subprogram, and which source line each instruction is. <c>.BTF.ext</c> gives them per ELF section, at byte offsets in it; the kernel wants instruction indexes of
/// the program it is given, which <see cref="LinkedProgram.Segments"/> says how to get. Pure: no syscalls.
/// </summary>
internal readonly record struct ProgramBtfInfo(int BtfFd, byte[]? FuncInfo, byte[]? LineInfo)
{
    public const int FuncInfoSize = 8, LineInfoSize = 16;

    public int FuncInfoCount => (FuncInfo?.Length ?? 0) / FuncInfoSize;
    public int LineInfoCount => (LineInfo?.Length ?? 0) / LineInfoSize;

    /// <summary>
    /// The records for a program put together from <paramref name="segments"/>. The kernel wants a function record for every subprogram and a line record at the
    /// start of each, so an object that does not say so for one of them gives none of that kind (one compiled without <c>-g</c> has no <c>.BTF.ext</c> to begin with).
    /// <c>stringOffset</c> is where each string is in the string section of the BTF that was loaded.
    /// </summary>
    internal static ProgramBtfInfo For(
        int btfFd, IReadOnlyList<BpfInsnSegment> segments, IBtfExtInfo ext, IReadOnlyDictionary<string, uint> stringOffset)
    {
        var funcs = new List<(uint Insn, uint TypeId)>();
        var lines = new List<(uint Insn, BtfLineInfo Line)>();
        bool everyFunction = true, everyLine = true;

        foreach (var segment in segments)
        {
            var func = Within(ext.FuncInfo, segment, r => r.InsnByteOffset).FirstOrDefault(r => r.Insn == (uint)segment.FirstInsn);
            if (func.Record.TypeId == 0)
                everyFunction = false;
            else
                funcs.Add((func.Insn, func.Record.TypeId));

            var own = Within(ext.LineInfo, segment, r => r.InsnByteOffset).OrderBy(r => r.Insn).DistinctBy(r => r.Insn).ToList();
            if (own.Count == 0 || own[0].Insn != (uint)segment.FirstInsn)
                everyLine = false;
            lines.AddRange(own.Select(r => (r.Insn, r.Record)));
        }

        byte[]? funcInfo = null, lineInfo = null;
        if (everyFunction)
        {
            funcInfo = new byte[funcs.Count * FuncInfoSize];
            for (var i = 0; i < funcs.Count; i++)
            {
                var record = funcInfo.AsSpan(i * FuncInfoSize);
                BinaryPrimitives.WriteUInt32LittleEndian(record, funcs[i].Insn);
                BinaryPrimitives.WriteUInt32LittleEndian(record[4..], funcs[i].TypeId);
            }
        }

        if (everyLine)
        {
            lineInfo = new byte[lines.Count * LineInfoSize];
            for (var i = 0; i < lines.Count; i++)
            {
                var (insn, line) = lines[i];
                var record = lineInfo.AsSpan(i * LineInfoSize);
                BinaryPrimitives.WriteUInt32LittleEndian(record, insn);
                BinaryPrimitives.WriteUInt32LittleEndian(record[4..], stringOffset.GetValueOrDefault(line.FileName));
                BinaryPrimitives.WriteUInt32LittleEndian(record[8..], stringOffset.GetValueOrDefault(line.SourceLine));
                BinaryPrimitives.WriteUInt32LittleEndian(record[12..], (line.LineNumber << 10) | line.ColumnNumber);
            }
        }

        return new ProgramBtfInfo(btfFd, funcInfo, lineInfo);
    }

    /// <summary>The records of the segment's section that are on its instructions, each with its index in the linked program.</summary>
    private static IEnumerable<(uint Insn, TRecord Record)> Within<TRecord>(
        IReadOnlyList<BtfExtSection<TRecord>> sections, BpfInsnSegment segment, Func<TRecord, uint> byteOffset)
    {
        foreach (var section in sections)
        {
            if (section.SectionName != segment.Section)
                continue;
            foreach (var record in section.Records)
            {
                var at = byteOffset(record);
                if (at % 8 == 0 && at / 8 >= segment.SectionInsn && at / 8 < segment.SectionInsn + segment.Count)
                    yield return ((uint)(segment.FirstInsn + (int)(at / 8) - segment.SectionInsn), record);
            }
        }
    }
}
