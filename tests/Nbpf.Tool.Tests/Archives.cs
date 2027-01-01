using System.Formats.Tar;
using System.Globalization;
using System.Text;

namespace Nbpf.Tool.Tests;

internal sealed record CpioEntry(string Name, uint Mode, byte[] Data, uint Major, uint Minor)
{
    public bool IsDirectory => (Mode & 0xF000) == 0x4000;

    public bool IsSymlink => (Mode & 0xF000) == 0xA000;

    public string Text => Encoding.UTF8.GetString(Data);
}

/// <summary>Reads back what the tool writes, the way the kernel does (init/initramfs.c): headers and data each padded to four bytes.</summary>
internal static class Archives
{
    public static List<CpioEntry> ReadCpio(byte[] archive)
    {
        var entries = new List<CpioEntry>();
        var at = 0;
        while (true)
        {
            Assert.Equal("070701", Encoding.ASCII.GetString(archive, at, 6));
            uint Field(int index) => uint.Parse(Encoding.ASCII.GetString(archive, at + 6 + index * 8, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

            var mode = Field(1);
            var size = (int)Field(6);
            var nameSize = (int)Field(11);
            var name = Encoding.UTF8.GetString(archive, at + 110, nameSize - 1);
            Assert.Equal(0, archive[at + 110 + nameSize - 1]);
            var data = Align(at + 110 + nameSize);
            if (name == "TRAILER!!!")
            {
                Assert.Equal(archive.Length, Align(data));
                return entries;
            }

            entries.Add(new CpioEntry(name, mode, archive[data..(data + size)], Field(9), Field(10)));
            at = Align(data + size);
        }

        static int Align(int offset) => (offset + 3) & ~3;
    }

    /// <summary>A Debian package whose second member is <paramref name="member"/>, holding <paramref name="tar"/> compressed as its name says.</summary>
    public static byte[] Deb(string member, byte[] tar)
    {
        if (member.EndsWith(".gz", StringComparison.Ordinal) && member.StartsWith("data", StringComparison.Ordinal))
        {
            var compressed = new MemoryStream();
            using (var gzip = new System.IO.Compression.GZipStream(compressed, System.IO.Compression.CompressionMode.Compress, leaveOpen: true))
                gzip.Write(tar);
            tar = compressed.ToArray();
        }
        else if (member.EndsWith(".zst", StringComparison.Ordinal))
        {
            using var compressor = new ZstdSharp.Compressor();
            tar = compressor.Wrap(tar).ToArray();
        }

        var package = new MemoryStream();
        package.Write("!<arch>\n"u8);
        foreach (var (name, content) in new[] { ("debian-binary", "2.0\n"u8.ToArray()), (member, tar) })
        {
            package.Write(Encoding.ASCII.GetBytes($"{name,-16}{0,-12}{0,-6}{0,-6}{100644,-8}{content.Length,-10}`\n"));
            package.Write(content);
            if (content.Length % 2 != 0)
                package.WriteByte((byte)'\n');
        }

        return package.ToArray();
    }

    /// <summary>A layer of a container image: an entry for each line, a directory when its name ends in a slash, a link when it has a target.</summary>
    public static MemoryStream Tar(params (string Name, string? Content, string? Link)[] entries)
    {
        var stream = new MemoryStream();
        using (var writer = new TarWriter(stream, TarEntryFormat.Pax, leaveOpen: true))
        {
            foreach (var (name, content, link) in entries)
            {
                if (link is not null)
                {
                    var type = content == "hard" ? TarEntryType.HardLink : TarEntryType.SymbolicLink;
                    writer.WriteEntry(new PaxTarEntry(type, name) { LinkName = link });
                }
                else if (name.EndsWith('/'))
                {
                    writer.WriteEntry(new PaxTarEntry(TarEntryType.Directory, name) { Mode = (UnixFileMode)0b111_101_101 });
                }
                else
                {
                    writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content ?? "")) });
                }
            }
        }

        stream.Position = 0;
        return stream;
    }
}
