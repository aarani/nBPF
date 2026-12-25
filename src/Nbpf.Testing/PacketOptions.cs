using System.Buffers.Binary;

namespace Nbpf.Testing;

/// <summary>The flag bits of a TCP header (RFC 9293 section 3.1), in the order they are on the wire.</summary>
[Flags]
public enum TcpFlags
{
    None = 0,
    Fin = 0x01,
    Syn = 0x02,
    Rst = 0x04,
    Psh = 0x08,
    Ack = 0x10,
    Urg = 0x20,
    Ece = 0x40,
    Cwr = 0x80,
}

/// <summary>A TCP option: a kind and its data. <see cref="NoOperation"/> and <see cref="EndOfList"/> are a kind alone, every other option carries a length.</summary>
public sealed class TcpOption : IEquatable<TcpOption>
{
    private const byte EndKind = 0;
    private const byte NopKind = 1;
    private const byte MssKind = 2;
    private const byte WindowScaleKind = 3;
    private const byte SackPermittedKind = 4;
    private const byte SackKind = 5;
    private const byte TimestampsKind = 8;

    private readonly byte[] _data;

    /// <summary>An option of any kind, with the bytes after its length byte.</summary>
    public TcpOption(byte kind, ReadOnlySpan<byte> data = default)
    {
        if (kind is EndKind or NopKind && !data.IsEmpty)
            throw new ArgumentException("The end-of-list and no-operation options have no data.", nameof(data));
        if (data.Length > 253)
            throw new ArgumentException("A TCP option holds at most 253 bytes of data.", nameof(data));
        Kind = kind;
        _data = data.ToArray();
    }

    public byte Kind { get; }

    /// <summary>The bytes after the kind and length.</summary>
    public ReadOnlySpan<byte> Data => _data;

    public static TcpOption EndOfList { get; } = new(EndKind);

    public static TcpOption NoOperation { get; } = new(NopKind);

    public static TcpOption SackPermitted { get; } = new(SackPermittedKind);

    public static TcpOption MaximumSegmentSize(ushort size)
    {
        Span<byte> data = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(data, size);
        return new TcpOption(MssKind, data);
    }

    public static TcpOption WindowScale(byte shift) => new(WindowScaleKind, [shift]);

    public static TcpOption Timestamps(uint value, uint echoReply)
    {
        Span<byte> data = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32BigEndian(data, value);
        BinaryPrimitives.WriteUInt32BigEndian(data[4..], echoReply);
        return new TcpOption(TimestampsKind, data);
    }

    /// <summary>Selective acknowledgment: the edges of each block that was received.</summary>
    public static TcpOption Sack(params (uint Left, uint Right)[] blocks)
    {
        var data = new byte[blocks.Length * 8];
        for (var i = 0; i < blocks.Length; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(i * 8), blocks[i].Left);
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(i * 8 + 4), blocks[i].Right);
        }
        return new TcpOption(SackKind, data);
    }

    /// <summary>The options as the header holds them, padded with zeros (end of list) to a multiple of four bytes.</summary>
    internal static byte[] Encode(IReadOnlyList<TcpOption> options)
    {
        var bytes = new List<byte>();
        foreach (var option in options)
        {
            bytes.Add(option.Kind);
            if (option.Kind is EndKind or NopKind)
                continue;
            bytes.Add((byte)(2 + option._data.Length));
            bytes.AddRange(option._data);
        }
        while (bytes.Count % 4 != 0)
            bytes.Add(EndKind);
        return [.. bytes];
    }

    /// <summary>The options of a header's option bytes, up to the end of the list; what follows a malformed length is left out.</summary>
    internal static List<TcpOption> Decode(ReadOnlySpan<byte> bytes)
    {
        var options = new List<TcpOption>();
        while (!bytes.IsEmpty)
        {
            var kind = bytes[0];
            if (kind == EndKind)
                break;
            if (kind == NopKind)
            {
                options.Add(NoOperation);
                bytes = bytes[1..];
                continue;
            }
            if (bytes.Length < 2 || bytes[1] < 2 || bytes[1] > bytes.Length)
                break;
            options.Add(new TcpOption(kind, bytes[2..bytes[1]]));
            bytes = bytes[bytes[1]..];
        }
        return options;
    }

    public bool Equals(TcpOption? other) => other is not null && Kind == other.Kind && Data.SequenceEqual(other.Data);

    public override bool Equals(object? obj) => Equals(obj as TcpOption);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.AddBytes(_data);
        return hash.ToHashCode();
    }

    public override string ToString() => _data.Length == 0 ? $"TCP option {Kind}" : $"TCP option {Kind}: {Convert.ToHexString(_data)}";
}

/// <summary>A Geneve option (RFC 8926 section 3.5): a class, a type and data in multiples of four bytes.</summary>
public sealed class GeneveOption : IEquatable<GeneveOption>
{
    private readonly byte[] _data;

    public GeneveOption(ushort optionClass, byte type, ReadOnlySpan<byte> data = default)
    {
        if (data.Length % 4 != 0 || data.Length > 31 * 4)
            throw new ArgumentException("A Geneve option's data is a multiple of four bytes, at most 124.", nameof(data));
        Class = optionClass;
        Type = type;
        _data = data.ToArray();
    }

    public ushort Class { get; }

    /// <summary>The type byte, its high bit (critical) included.</summary>
    public byte Type { get; }

    public ReadOnlySpan<byte> Data => _data;

    public bool Equals(GeneveOption? other) => other is not null && Class == other.Class && Type == other.Type && Data.SequenceEqual(other.Data);

    public override bool Equals(object? obj) => Equals(obj as GeneveOption);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Class);
        hash.Add(Type);
        hash.AddBytes(_data);
        return hash.ToHashCode();
    }

    public override string ToString() => $"Geneve option {Class:x4}/{Type:x2}: {Convert.ToHexString(_data)}";
}
