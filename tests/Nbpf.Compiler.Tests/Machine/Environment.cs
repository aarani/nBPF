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
        var context = new Region("ctx", ContextBase, 20, writable: false, strictAlignment: false);
        BinaryPrimitives.WriteUInt32LittleEndian(context.Data, (uint)PacketBase);
        BinaryPrimitives.WriteUInt32LittleEndian(context.Data.AsSpan(4), (uint)(PacketBase + packet.Length));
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
