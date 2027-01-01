using System.Buffers.Binary;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What each program of the <c>CheckedOffsets</c> fixture answers for a frame, worked out in C#, and the frames to ask it about: an Ethernet header, five
/// little-endian words the programs take their offsets from, and bytes whose parity is the answer.
/// </summary>
internal static class CheckedOffsetModel
{
    internal const uint Aborted = 0, Drop = 1, Pass = 2, Tx = 3;

    internal static readonly string[] Programs =
        ["AfterAComparison", "FieldCompared", "SumMadeFirst", "MaskedAfterAComparison", "SignedComparison", "AgainstAValue", "Unbounded", "KeptAcrossACall"];

    private static readonly uint[][] Words =
    [
        [0, 0, 0, 0, 0], [1, 2, 3, 4, 5], [8, 8, 8, 8, 8], [9, 1, 1, 1, 1], [3, 0, 7, 8, 2], [2, 9, 0, 0, 0], [5, 5, 5, 5, 9], [7, 6, 5, 4, 3],
        [63, 63, 0, 0, 0], [64, 64, 0, 0, 0], [65, 65, 0, 0, 0], [64, 63, 0, 0, 0], [40, 200, 0, 0, 0], [99, 255, 0, 0, 0], [100, 255, 0, 0, 0],
        [0x1_0005, 0xff, 0, 0, 0], [0x1234, 0xff, 0, 0, 0], [0xffff_ffff, 0xff, 0, 0, 0], [0xffff_ffee, 0xff, 0, 0, 0], [0x8000_0000, 0xff, 0, 0, 0],
        [0xffec, 0xff, 0, 0, 0], [0xffed, 0xff, 0, 0, 0],
    ];

    /// <summary>The frames, whole: the programs are run on every truncation of each.</summary>
    internal static IEnumerable<byte[]> Frames()
    {
        foreach (var words in Words)
        {
            var frame = new byte[34 + 90];
            for (var i = 0; i < 5; i++)
                BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(14 + 4 * i), words[i]);
            for (var i = 34; i < frame.Length; i++)
                frame[i] = (byte)(i * 7 + 3 + words[0]);
            yield return frame;
        }
    }

    internal static uint Expected(string program, ReadOnlySpan<byte> frame)
    {
        uint Word(ReadOnlySpan<byte> from, int at) => BinaryPrimitives.ReadUInt32LittleEndian(from[at..]);
        static uint Parity(int sum) => (sum & 1) != 0 ? Drop : Tx;

        if (program == "KeptAcrossACall")
        {
            if (frame.Length < 34)
                return Pass;
            var sum = 0;
            for (var i = 0; i < 5; i++)
                if (Word(frame, 14 + 4 * i) > 8)
                    return Pass;
            for (var i = 0; i < 5; i++)
            {
                var at = 34 + (int)Word(frame, 14 + 4 * i);
                if (frame.Length < at + 1)
                    return Pass;
                sum += frame[at];
            }

            return Parity(sum);
        }

        uint n;
        if (program == "SignedComparison")
        {
            if (frame.Length < 16)
                return Pass;
            n = BinaryPrimitives.ReadUInt16LittleEndian(frame[14..]);
            if (n >= 100)
                return Pass;
        }
        else
        {
            if (frame.Length < 18)
                return Pass;
            n = Word(frame, 14);
        }

        switch (program)
        {
            case "AfterAComparison" or "FieldCompared" or "SumMadeFirst" when n > 64:
            case "MaskedAfterAComparison" when n > 63:
                return Pass;
            case "AgainstAValue":
                if (frame.Length < 19 || n > frame[18])
                    return Pass;
                break;
        }

        // The sum is made in 32 bits, and an offset past the largest a packet can have is a read that fails.
        var offset = unchecked(18 + n);
        if (offset > 0xFFFE || frame.Length < offset + 1)
            return Pass;
        return Parity(frame[(int)offset]);
    }
}
