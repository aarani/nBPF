using System.Buffers.Binary;
using System.Text;

namespace Nbpf.Tool.Guest;

/// <summary>What a frame the guest sends is.</summary>
internal enum FrameType : byte
{
    /// <summary>The agent started; the data is the kernel's release.</summary>
    Hello = 1,

    /// <summary>What the step named wrote to its output or error stream.</summary>
    Output = 2,

    /// <summary>The step named ended; the data is its exit code, a little-endian int32.</summary>
    StepEnd = 3,

    /// <summary>A file of the results directory, by its path in it.</summary>
    File = 4,

    /// <summary>Everything was sent.</summary>
    Done = 5,

    /// <summary>The agent could not do part of the job; the data says why.</summary>
    Problem = 6,
}

internal sealed record Frame(FrameType Type, string Name, byte[] Data)
{
    public string Text => Encoding.UTF8.GetString(Data);
}

/// <summary>
/// The results travel from the guest to the host as frames over a virtio-serial port, which QEMU writes to a file: <c>NBPF</c>, the type, a zero, the length of
/// the name (u16), the length of the data (u32), the name in UTF-8 and the data, the numbers little-endian.
/// </summary>
internal static class Protocol
{
    public const string PortName = "nbpf.results";
    private const int HeaderLength = 12;

    /// <summary>More than any frame the agent sends; a length above it means the stream is not what it should be.</summary>
    private const int MaxData = 256 * 1024 * 1024;

    public static byte[] Encode(FrameType type, string name, ReadOnlySpan<byte> data)
    {
        var nameBytes = Encoding.UTF8.GetBytes(name);
        var frame = new byte[HeaderLength + nameBytes.Length + data.Length];
        "NBPF"u8.CopyTo(frame);
        frame[4] = (byte)type;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(6), checked((ushort)nameBytes.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(8), (uint)data.Length);
        nameBytes.CopyTo(frame.AsSpan(HeaderLength));
        data.CopyTo(frame.AsSpan(HeaderLength + nameBytes.Length));
        return frame;
    }

    /// <summary>Reads frames from what has arrived so far, which may end in the middle of one.</summary>
    internal sealed class Reader
    {
        private byte[] _buffer = new byte[64 * 1024];
        private int _length;

        public void Append(ReadOnlySpan<byte> bytes)
        {
            if (_length + bytes.Length > _buffer.Length)
                Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _length + bytes.Length));
            bytes.CopyTo(_buffer.AsSpan(_length));
            _length += bytes.Length;
        }

        public bool TryRead(out Frame frame)
        {
            frame = null!;
            if (_length < HeaderLength)
                return false;
            var header = _buffer.AsSpan(0, HeaderLength);
            if (!header[..4].SequenceEqual("NBPF"u8))
                throw new InvalidDataException("The guest's results are not in the tool's format.");
            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
            var dataLength = BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);
            if (dataLength > MaxData)
                throw new InvalidDataException($"The guest's results have a frame of {dataLength} bytes.");
            var total = HeaderLength + nameLength + (int)dataLength;
            if (_length < total)
                return false;

            frame = new Frame(
                (FrameType)header[4],
                Encoding.UTF8.GetString(_buffer, HeaderLength, nameLength),
                _buffer.AsSpan(HeaderLength + nameLength, (int)dataLength).ToArray());
            _buffer.AsSpan(total, _length - total).CopyTo(_buffer);
            _length -= total;
            return true;
        }
    }
}
