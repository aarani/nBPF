using System.Buffers.Binary;
using System.Text;

namespace Nbpf.Core.Native;

/// <summary>
/// Builds one netlink message: the nlmsghdr, a fixed family header (ifinfomsg, tcmsg…),
/// then attributes, nested ones included. Host byte order (little-endian on every
/// kernel nBPF runs on), and every part padded to 4 bytes (NLMSG_ALIGN / NLA_ALIGN).
/// </summary>
internal sealed class NetlinkMessageBuilder
{
    private byte[] _buffer = new byte[256];
    private int _length;

    public NetlinkMessageBuilder(ushort type, ushort flags, uint sequence)
    {
        var header = Reserve(RtNetlink.NlMsgHdrLength);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], type);
        BinaryPrimitives.WriteUInt16LittleEndian(header[6..], flags);
        BinaryPrimitives.WriteUInt32LittleEndian(header[8..], sequence);
        // length (0..4) is filled in by Build; the pid (12..16) stays 0 for the kernel.
    }

    /// <summary>Appends <paramref name="length"/> zeroed bytes (padded) and returns them to fill.</summary>
    public Span<byte> Reserve(int length)
    {
        int padded = RtNetlink.Align4(length);
        if (_length + padded > _buffer.Length)
            Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _length + padded));
        var span = _buffer.AsSpan(_length, length);
        _length += padded;
        return span;
    }

    public void AddAttribute(ushort type, ReadOnlySpan<byte> value)
    {
        var attr = Reserve(RtNetlink.NlAttrHdrLength + value.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(attr, (ushort)(RtNetlink.NlAttrHdrLength + value.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(attr[2..], type);
        value.CopyTo(attr[RtNetlink.NlAttrHdrLength..]);
    }

    public void AddUInt32(ushort type, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        AddAttribute(type, bytes);
    }

    /// <summary>A NUL-terminated string attribute (NLA_STRING / NLA_NUL_STRING).</summary>
    public void AddString(ushort type, string value)
    {
        Span<byte> bytes = stackalloc byte[Encoding.UTF8.GetByteCount(value) + 1];
        Encoding.UTF8.GetBytes(value, bytes);
        bytes[^1] = 0;
        AddAttribute(type, bytes);
    }

    /// <summary>Starts a nested attribute; pass the result to <see cref="EndNested"/>
    /// after adding its children.</summary>
    public int BeginNested(ushort type)
    {
        int start = _length;
        var attr = Reserve(RtNetlink.NlAttrHdrLength);
        BinaryPrimitives.WriteUInt16LittleEndian(attr[2..], (ushort)(type | RtNetlink.NLA_F_NESTED));
        return start;
    }

    public void EndNested(int start)
        => BinaryPrimitives.WriteUInt16LittleEndian(_buffer.AsSpan(start), (ushort)(_length - start));

    public byte[] Build()
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer, (uint)_length);
        return _buffer.AsSpan(0, _length).ToArray();
    }
}
