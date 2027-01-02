using System.Globalization;
using System.Text;

namespace Nbpf.Tool.Images;

/// <summary>
/// Writes a cpio archive of the <c>newc</c> format, which is what the kernel unpacks an initramfs from (<c>Documentation/driver-api/early-userspace/buffer-format.rst</c>).
/// Names are paths from the root without the leading slash, and a directory comes before what is in it. Owners are root's and times are zero, so that the same
/// files make the same archive on every machine.
/// </summary>
internal sealed class CpioWriter(Stream output) : IDisposable
{
    private const uint TypeDirectory = 0x4000, TypeFile = 0x8000, TypeSymlink = 0xA000, TypeCharacterDevice = 0x2000, TypeBlockDevice = 0x6000, TypeFifo = 0x1000;

    private uint _inode = 1;
    private long _length;
    private bool _finished;

    public void Directory(string name, int mode = 0b111_101_101) => Header(name, TypeDirectory | (uint)mode, 0, 2);

    public void File(string name, ReadOnlySpan<byte> content, int mode = 0b110_100_100)
    {
        Header(name, TypeFile | (uint)mode, content.Length, 1);
        Write(content);
        Pad();
    }

    /// <summary>A file of <paramref name="length"/> bytes read from <paramref name="content"/>, for what is too large to hold.</summary>
    public void File(string name, Stream content, long length, int mode = 0b110_100_100)
    {
        Header(name, TypeFile | (uint)mode, length, 1);
        var buffer = new byte[128 * 1024];
        var left = length;
        while (left > 0)
        {
            var read = content.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (read == 0)
                throw new EndOfStreamException($"'{name}' is shorter than the {length} bytes it was said to have.");
            Write(buffer.AsSpan(0, read));
            left -= read;
        }

        Pad();
    }

    public void Symlink(string name, string target)
    {
        var content = Encoding.UTF8.GetBytes(target);
        Header(name, TypeSymlink | 0b111_111_111u, content.Length, 1);
        Write(content);
        Pad();
    }

    public void CharacterDevice(string name, uint major, uint minor, int mode = 0b110_000_000) => Header(name, TypeCharacterDevice | (uint)mode, 0, 1, major, minor);

    public void BlockDevice(string name, uint major, uint minor, int mode = 0b110_000_000) => Header(name, TypeBlockDevice | (uint)mode, 0, 1, major, minor);

    public void Fifo(string name, int mode = 0b110_000_000) => Header(name, TypeFifo | (uint)mode, 0, 1);

    public void Dispose()
    {
        if (_finished)
            return;
        _finished = true;
        Header("TRAILER!!!", 0, 0, 1);
    }

    private void Header(string name, uint mode, long size, uint links, uint major = 0, uint minor = 0)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name[0] == '/')
            throw new ArgumentException($"An initramfs names '{name}' without the leading slash.", nameof(name));
        if (size > uint.MaxValue)
            throw new ToolException($"'{name}' is larger than an initramfs file can be (4 GB).");

        var nameBytes = Encoding.UTF8.GetBytes(name);
        var trailer = name == "TRAILER!!!";
        // magic, ino, mode, uid, gid, nlink, mtime, filesize, devmajor, devminor, rdevmajor, rdevminor, namesize, check
        ReadOnlySpan<uint> fields = [trailer ? 0 : _inode++, mode, 0, 0, links, 0, (uint)size, 0, 0, major, minor, (uint)nameBytes.Length + 1, 0];
        var header = new StringBuilder("070701", 110);
        foreach (var field in fields)
            header.Append(field.ToString("X8", CultureInfo.InvariantCulture));

        Write(Encoding.ASCII.GetBytes(header.ToString()));
        Write(nameBytes);
        Write([0]);
        Pad();
    }

    private void Write(ReadOnlySpan<byte> bytes)
    {
        output.Write(bytes);
        _length += bytes.Length;
    }

    private void Pad() => Write("\0\0\0"u8[..(int)((4 - (_length & 3)) & 3)]);
}
