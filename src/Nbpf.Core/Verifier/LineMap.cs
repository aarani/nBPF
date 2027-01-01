using Nbpf.Btf;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;

namespace Nbpf.Core.Verifier;

/// <summary>A position in a source file, as an object's line info has it.</summary>
internal readonly record struct SourceLine(string File, int Line, int Column);

/// <summary>
/// Turns an instruction of a loaded program back into a line of C#. The program the kernel verified is the program's
/// own instructions followed by its subprograms, and the loader says where each run came from in the object
/// (<see cref="BpfInsnSegment"/>); the object's <c>.BTF.ext</c> line info, which the compiler wrote, says which source line
/// each instruction of a section is. The compiler and clang both write it.
/// </summary>
internal sealed class LineMap
{
    private readonly Dictionary<string, BtfLineInfo[]> _bySection = [];

    internal LineMap(byte[] objectFile)
    {
        var elf = ElfReader.Read(objectFile);
        if (elf.FindSection(".BTF") is not { } btf || elf.FindSection(".BTF.ext") is not { } ext)
            return;

        foreach (var section in BtfExtReader.Read(ext.Data, btf.Data).LineInfo)
            _bySection[section.SectionName] = section.Records.OrderBy(r => r.InsnByteOffset).ToArray();
    }

    /// <summary>The source position of instruction <paramref name="insn"/> of the linked program, or null when the object does not say.</summary>
    internal SourceLine? Find(IReadOnlyList<BpfInsnSegment> segments, int insn)
    {
        foreach (var segment in segments)
        {
            if (insn < segment.FirstInsn || insn >= segment.FirstInsn + segment.Count)
                continue;
            if (!_bySection.TryGetValue(segment.Section, out var records))
                return null;

            var offset = (uint)((segment.SectionInsn + (insn - segment.FirstInsn)) * 8);
            BtfLineInfo? found = null;
            foreach (var record in records)
            {
                if (record.InsnByteOffset > offset)
                    break;
                found = record;
            }

            return found is { } line ? new SourceLine(line.FileName, (int)line.LineNumber, (int)line.ColumnNumber) : null;
        }

        return null;
    }
}
