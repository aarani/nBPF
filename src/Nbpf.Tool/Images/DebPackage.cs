using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Nbpf.Tool.Images;

/// <summary>
/// A Debian package (deb(5)): an <c>ar</c> archive whose <c>data.tar</c> member holds the files the package installs, zstd-compressed in Ubuntu's.
/// </summary>
internal static class DebPackage
{
    private const int HeaderLength = 60;

    /// <summary>The package's files, as an uncompressed tar.</summary>
    public static Stream Data(byte[] package)
    {
        var magic = "!<arch>\n"u8;
        if (!package.AsSpan().StartsWith(magic))
            throw new ToolException("A package of the guest is not an ar archive.");
        var at = magic.Length;
        while (at + HeaderLength <= package.Length)
        {
            // A header is text: the member's name in 16 characters, then its times, owner and mode, its size in decimal at 48, and "`\n".
            var name = Encoding.ASCII.GetString(package, at, 16).TrimEnd().TrimEnd('/');
            if (!int.TryParse(Encoding.ASCII.GetString(package, at + 48, 10).TrimEnd(), NumberStyles.None, CultureInfo.InvariantCulture, out var size)
                || size > package.Length - at - HeaderLength)
            {
                throw new ToolException($"A package of the guest has a member '{name}' that is longer than the package.");
            }

            at += HeaderLength;
            if (name.StartsWith("data.tar", StringComparison.Ordinal))
            {
                var member = new MemoryStream(package, at, size, writable: false);
                return name["data.tar".Length..] switch
                {
                    "" => member,
                    ".gz" => new GZipStream(member, CompressionMode.Decompress),
                    ".zst" => new ZstdSharp.DecompressionStream(member),
                    var other => throw new ToolException($"A package of the guest is compressed as '{other}', which the tool does not read."),
                };
            }

            // Members start at even offsets.
            at += size + (size & 1);
        }

        throw new ToolException("A package of the guest has no data.tar.");
    }
}
