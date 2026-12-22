using System.Buffers.Binary;

namespace Nbpf.Compiler.Tests.Machine;

/// <summary>An array map as the interpreter holds it: one region per entry, so a stray pointer faults.</summary>
internal sealed class ArrayMapRuntime
{
    private readonly Region[] _values;

    internal ArrayMapRuntime(string name, long baseAddress, int keySize, int valueSize, int maxEntries)
    {
        Name = name;
        KeySize = keySize;
        Handle = (ulong)(0x4000_0000 + baseAddress / 0x10_0000);
        _values = Enumerable.Range(0, maxEntries)
            .Select(i => new Region($"{name}[{i}]", baseAddress + i * 0x1000, valueSize, writable: true, strictAlignment: false))
            .ToArray();
    }

    internal string Name { get; }
    internal int KeySize { get; }
    internal ulong Handle { get; }
    internal IEnumerable<Region> Regions => _values;

    internal ulong Value(int index) => ValueSize == 4
        ? BinaryPrimitives.ReadUInt32LittleEndian(_values[index].Data)
        : BinaryPrimitives.ReadUInt64LittleEndian(_values[index].Data);

    internal void Set(int index, ulong value)
    {
        if (ValueSize == 4)
            BinaryPrimitives.WriteUInt32LittleEndian(_values[index].Data, (uint)value);
        else
            BinaryPrimitives.WriteUInt64LittleEndian(_values[index].Data, value);
    }

    internal int ValueSize => _values[0].Data.Length;

    /// <summary>The bytes of a value, whatever its size.</summary>
    internal byte[] Bytes(int index) => _values[index].Data.ToArray();

    /// <summary>The address of the value for the key, or 0 when it is out of range, as the kernel does for an array map.</summary>
    internal ulong Lookup(uint key) => key < _values.Length ? (ulong)_values[key].Start : 0;
}

/// <summary>What an XDP program runs against: a packet, the context that points at it, array maps and read-only globals.</summary>
internal sealed class XdpEnvironment
{
    private const long PacketBase = 0x1000_0000, ContextBase = 0x2000_0000, MapBase = 0x3000_0000, GlobalBase = 0x5000_0000;

    private readonly Dictionary<string, ArrayMapRuntime> _maps = [];
    private readonly Dictionary<string, Region> _globals = [];

    /// <summary>The environment of the XdpDrop fixture: a one-slot u64 map named drops and the global BlockedPort.</summary>
    internal XdpEnvironment(ushort blockedPort)
    {
        AddMap("drops", keySize: 4, valueSize: 8, maxEntries: 1);
        var port = AddGlobal("BlockedPort", 2);
        BinaryPrimitives.WriteUInt16LittleEndian(port.Data, blockedPort);
    }

    internal XdpEnvironment()
    {
    }

    /// <summary>The context is a traffic control program's <c>struct __sk_buff</c>, whose data and data_end are at 76 and 80, not an XDP program's.</summary>
    internal bool TrafficControl { get; init; }

    internal ArrayMapRuntime AddMap(string name, int keySize, int valueSize, int maxEntries)
    {
        var map = new ArrayMapRuntime(name, MapBase + _maps.Count * 0x10_0000, keySize, valueSize, maxEntries);
        _maps[name] = map;
        return map;
    }

    internal Region AddGlobal(string name, int size)
    {
        var region = new Region(name, GlobalBase + _globals.Count * 0x1000, size, writable: false, strictAlignment: false);
        _globals[name] = region;
        return region;
    }

    internal ArrayMapRuntime Map(string name) => _maps[name];

    internal ArrayMapRuntime Drops => _maps["drops"];

    /// <summary>Runs the program on the packet and returns what it returns, as an unsigned 32-bit value.</summary>
    internal long Run(BpfCode code, byte[] packet, IReadOnlyDictionary<string, BpfCode>? functions = null, IReadOnlyDictionary<int, string>? descriptors = null)
    {
        // Descriptors stand for the file descriptors a loader patches into a linked program: a descriptor is a map's name.
        var interpreter = new BpfInterpreter(Helper, ResolveMap, ResolveGlobal,
            name => functions is not null && functions.TryGetValue(name, out var callee) ? callee : throw new BpfFault($"call to {name}"),
            descriptors is null ? null : (src, fd, offset) => src == 1
                ? ResolveMap(descriptors[fd])
                : (ulong)(_globals.Values.First().Start + offset));
        var packetRegion = new Region("packet", PacketBase, packet.Length, writable: true, strictAlignment: false);
        packet.CopyTo(packetRegion.Data, 0);
        var at = TrafficControl ? 76 : 0;
        var context = new Region("ctx", ContextBase, TrafficControl ? 192 : 20, writable: false, strictAlignment: false);
        BinaryPrimitives.WriteUInt32LittleEndian(context.Data.AsSpan(at), (uint)PacketBase);
        BinaryPrimitives.WriteUInt32LittleEndian(context.Data.AsSpan(at + 4), (uint)(PacketBase + packet.Length));
        interpreter.Map(packetRegion);
        interpreter.Map(context);
        foreach (var region in _globals.Values.Concat(_maps.Values.SelectMany(m => m.Regions)))
            interpreter.Map(region);

        return (long)(uint)interpreter.Run(code, (ulong)ContextBase);
    }

    /// <summary>The XdpDrop fixture's view: the verdict and the final drop counter.</summary>
    internal (long Action, ulong Drops) RunForDrops(BpfCode code, byte[] packet)
    {
        var action = Run(code, packet);
        return (action, Drops.Value(0));
    }

    private ulong ResolveMap(string name) =>
        _maps.TryGetValue(name, out var map) ? map.Handle : throw new BpfFault($"unknown map '{name}'");

    private ulong ResolveGlobal(string name) =>
        _globals.TryGetValue(name, out var region) ? (ulong)region.Start : throw new BpfFault($"unknown global '{name}'");

    /// <summary>Helpers that take and return plain integers, by id: the test says what each returns for its arguments.</summary>
    internal Dictionary<int, Func<ulong[], ulong>> ScalarHelpers { get; } = [];

    private ulong Helper(int id, ulong[] args, BpfInterpreter interpreter)
    {
        if (ScalarHelpers.TryGetValue(id, out var scalar))
            return scalar(args);
        if (id != 1)
            throw new BpfFault($"helper {id} is not modelled");
        var map = _maps.Values.FirstOrDefault(m => m.Handle == args[0])
            ?? throw new BpfFault("bpf_map_lookup_elem called with something that is not a map");

        // The key must be readable: on the stack, initialized, for the map's key size.
        var key = interpreter.ReadBytes(args[1], map.KeySize);
        return map.Lookup(map.KeySize == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(key) : key[0]);
    }
}

/// <summary>Frames for the programs that parse Ethernet, VLAN, IP and what IP carries.</summary>
internal static class Frames
{
    private static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();

    private static byte[] Big16(ushort value)
    {
        var bytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, value);
        return bytes;
    }

    /// <summary>The Ethernet header, then the VLAN tags (outer first) and the EtherType of what follows.</summary>
    internal static byte[] Ethernet(ushort etherType, params (ushort Tpid, ushort Tci)[] tags)
    {
        var frame = new List<byte> { 2, 0, 0, 0, 0, 1, 2, 0, 0, 0, 0, 2 };
        foreach (var (tpid, tci) in tags)
        {
            frame.AddRange(Big16(tpid));
            frame.AddRange(Big16(tci));
        }

        frame.AddRange(Big16(etherType));
        return [.. frame];
    }

    internal static byte[] Ipv4(byte protocol, byte[] payload, int ihl = 5, byte ttl = 64)
    {
        var header = new byte[ihl * 4];
        header[0] = (byte)(0x40 | ihl);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), (ushort)(header.Length + payload.Length));
        header[8] = ttl;
        header[9] = protocol;
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(12), 0x0A000001);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(16), 0xC0A80102);
        return Join(header, payload);
    }

    internal static byte[] Ipv6(byte next, byte[] payload, byte hopLimit = 64)
    {
        var header = new byte[40];
        header[0] = 0x60;
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(4), (ushort)payload.Length);
        header[6] = next;
        header[7] = hopLimit;
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(8), 0x20010DB8);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(20), 0x11223344);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(24), 0xFE800000);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(36), 0x55667788);
        return Join(header, payload);
    }

    internal static byte[] Tcp(ushort source = 443, ushort destination = 51000, byte flags = 0x12, int words = 5)
    {
        var header = new byte[words * 4];
        BinaryPrimitives.WriteUInt16BigEndian(header, source);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), destination);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 0x01020304);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(8), 0xA0B0C0D0);
        header[12] = (byte)(words << 4);
        header[13] = flags;
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(14), 0x2000);
        return header;
    }

    internal static byte[] Udp(ushort source = 5353, ushort destination = 53, int payload = 4)
    {
        var header = new byte[8 + payload];
        BinaryPrimitives.WriteUInt16BigEndian(header, source);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), destination);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(4), (ushort)header.Length);
        return header;
    }

    internal static byte[] Icmp(byte type, byte code) => [type, code, 0, 0, 0, 1, 0, 2];

    internal static byte[] Frame(byte[] ethernet, byte[] payload) => Join(ethernet, payload);

    private const byte TcpProtocol = 6, UdpProtocol = 17, IcmpProtocol = 1, Icmpv6Protocol = 58;
    private const ushort Ip = 0x0800, IpV6 = 0x86DD, Vlan = 0x8100, ServiceVlan = 0x88A8;

    /// <summary>Frames that reach every path of the parse, by name.</summary>
    internal static IEnumerable<(string Name, byte[] Frame)> All()
    {
        yield return ("IPv4 TCP", Frame(Ethernet(Ip), Ipv4(TcpProtocol, Tcp())));
        yield return ("IPv4 TCP with IP options and TCP options", Frame(Ethernet(Ip), Ipv4(TcpProtocol, Tcp(words: 8, flags: 0x02), ihl: 9)));
        yield return ("IPv4 TCP, every flag", Frame(Ethernet(Ip), Ipv4(TcpProtocol, Tcp(flags: 0xFF))));
        yield return ("IPv4 UDP", Frame(Ethernet(Ip), Ipv4(UdpProtocol, Udp())));
        yield return ("IPv4 ICMP echo", Frame(Ethernet(Ip), Ipv4(IcmpProtocol, Icmp(8, 0))));
        yield return ("IPv4 with a protocol nothing parses", Frame(Ethernet(Ip), Ipv4(47, new byte[8])));
        yield return ("IPv4 with an impossible IHL", Frame(Ethernet(Ip), Ipv4(UdpProtocol, Udp())).Select((b, i) => i == 14 ? (byte)0x43 : b).ToArray());
        yield return ("IPv6 TCP", Frame(Ethernet(IpV6), Ipv6(TcpProtocol, Tcp())));
        yield return ("IPv6 UDP", Frame(Ethernet(IpV6), Ipv6(UdpProtocol, Udp())));
        yield return ("IPv6 ICMPv6", Frame(Ethernet(IpV6), Ipv6(Icmpv6Protocol, Icmp(128, 0))));
        yield return ("IPv6 with a next header nothing parses", Frame(Ethernet(IpV6), Ipv6(44, new byte[8])));
        yield return ("one VLAN tag, IPv4 UDP", Frame(Ethernet(Ip, (Vlan, 0x2064)), Ipv4(UdpProtocol, Udp())));
        yield return ("two VLAN tags, IPv6 TCP", Frame(Ethernet(IpV6, (ServiceVlan, 100), (Vlan, 200)), Ipv6(TcpProtocol, Tcp())));
        yield return ("three VLAN tags, one more than is parsed", Frame(Ethernet(Ip, (Vlan, 1), (Vlan, 2), (Vlan, 3)), Ipv4(UdpProtocol, Udp())));
        yield return ("ARP", Frame(Ethernet(0x0806), new byte[28]));
        yield return ("a bare Ethernet header", Ethernet(Ip));
    }
}

/// <summary>Frames the XDP fixture's tests send.</summary>
internal static class PacketBuilder
{
    /// <summary>An Ethernet + IPv4 + UDP frame with the given fields and a four-byte payload.</summary>
    internal static byte[] Udp(ushort destPort = 13132, byte protocol = 17, ushort etherType = 0x0800, int ihl = 5, ushort fragment = 0, int payload = 4)
    {
        var length = 14 + ihl * 4 + 8 + payload;
        var frame = new byte[length];
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), etherType);
        frame[14] = (byte)(0x40 | ihl);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(14 + 6), fragment);
        frame[14 + 8] = 64;
        frame[14 + 9] = protocol;
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(14 + 12), 0x0A000001);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(14 + 16), 0x0A000002);
        var udp = 14 + ihl * 4;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(udp), 4000);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(udp + 2), destPort);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(udp + 4), (ushort)(8 + payload));
        return frame;
    }
}
