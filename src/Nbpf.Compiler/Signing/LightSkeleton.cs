using System.Globalization;
using System.Text.RegularExpressions;

namespace Nbpf.Compiler.Signing;

/// <summary>
/// What is read out of the C header <c>bpftool gen skeleton -L -S</c> writes, which is the only form bpftool gives a signed loader in: the loader's
/// instructions, its data, the signature, and the names of the maps and programs in the order the loader returns their descriptors.
/// </summary>
internal sealed partial record LightSkeleton(byte[] Instructions, byte[] Data, byte[] Signature, IReadOnlyList<string> Maps, IReadOnlyList<string> Programs)
{
    /// <exception cref="InvalidDataException">The header is not one of a signed light skeleton.</exception>
    internal static LightSkeleton Parse(string header) => new(
        Literal(header, "opts_insn"), Literal(header, "opts_data"), Literal(header, "opts_sig"),
        [.. MapMember().Matches(header).Select(m => m.Groups[1].Value)],
        [.. ProgramMember().Matches(header).Select(m => m.Groups[1].Value)]);

    /// <summary>The bytes of <c>static const char name[] ... = "..."</c>, as bpftool prints them: <c>\xNN</c>, <c>\0</c>, and lines continued by a backslash.</summary>
    private static byte[] Literal(string header, string name)
    {
        var declaration = header.IndexOf($"static const char {name}[]", StringComparison.Ordinal);
        var open = declaration < 0 ? -1 : header.IndexOf('"', declaration);
        var close = open < 0 ? -1 : header.IndexOf('"', open + 1); // every byte is escaped, so no quote is inside
        if (close < 0)
            throw new InvalidDataException($"bpftool's skeleton has no {name}: is it a bpftool that signs (7.7 or newer)?");

        var bytes = new List<byte>();
        for (var i = open + 1; i < close;)
        {
            if (header[i] == '\\' && i + 1 < close && header[i + 1] is '\n' or '\r')
                i += 2;
            else if (header[i] == '\\' && i + 1 < close && header[i + 1] == '0')
            {
                bytes.Add(0);
                i += 2;
            }
            else if (header[i] == '\\' && i + 3 < close && header[i + 1] == 'x' &&
                     byte.TryParse(header.AsSpan(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
            {
                bytes.Add(value);
                i += 4;
            }
            else if (header[i] is '\n' or '\r')
                i++;
            else
                throw new InvalidDataException($"bpftool's skeleton writes {name} in a form this compiler does not read.");
        }

        return [.. bytes];
    }

    [GeneratedRegex(@"^\s*struct bpf_map_desc (\w+);", RegexOptions.Multiline)]
    private static partial Regex MapMember();

    [GeneratedRegex(@"^\s*struct bpf_prog_desc (\w+);", RegexOptions.Multiline)]
    private static partial Regex ProgramMember();
}
