using System.Buffers.Binary;
using System.Text;
using Playground.Kernel;

namespace Playground.Host;

/// <summary>
/// Feeds hand-made packets to the two XDP programs of <c>WireSkeleton</c> with BPF_PROG_TEST_RUN and checks what they did: the
/// verdicts, the counters, and the events that came out of the ring buffer. No interface is involved. The host sets
/// <c>WatchPort</c> and <c>BlockedPort</c> before the load (they are options of the skeleton), and the verifier sees them as constants.
/// </summary>
static class WireCheck
{
    const uint Drop = 1, Pass = 2;
    const int WatchPort = 5353, BlockedPort = 9999;

    public static bool Run()
    {
        using var wire = Skeletons.TryLoad("Wire", () => WireSkeleton.Load(new() { WatchPort = WatchPort, BlockedPort = BlockedPort }));
        if (wire is null) return false;

        var observe = wire.Observe;
        var guard = wire.Guard;
        var byProtocol = wire.ByProtocol;
        var verdicts = wire.Verdicts;
        var failures = 0;

        void Expect(string what, bool ok)
        {
            if (!ok) failures++;
            Console.WriteLine($"  {(ok ? "ok   " : "WRONG")} {what}");
        }

        var hello = Frames.Udp(5353, "hello world 123");           // 10 letters of 15 bytes
        var other = Frames.Udp(53, "dns");                         // not the watched port
        var ping = Frames.Icmp(totalLength: 84);
        var pingOfDeath = Frames.Icmp(totalLength: 1500);
        var deadTtl = Frames.Udp(5353, "late", ttl: 0);
        var blocked = Frames.Udp(BlockedPort, "nope");

        Expect("Observe passes everything", new[] { hello, other, ping }.All(p => observe.TestRun(p) == Pass));
        Expect("  it counted two UDP packets and one ICMP", byProtocol[17] == 2 && byProtocol[1] == 1);
        Expect("  and three IPv4 packets in all, in the program's own global", wire.Seen == 3);

        var events = new List<DatagramEvent>();
        using (var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
            wire.Events.Consume((scoped ref readonly DatagramEvent e) => events.Add(e), stop.Token);
        Expect("  and reported only the watched port, with 10 letters in the text",
            events is [{ DestPort: WatchPort, SourcePort: 40000, Letters: 10, Length: 8 + 15 }]);

        Expect("Guard passes a normal ping and a normal datagram", guard.TestRun(ping) == Pass && guard.TestRun(hello) == Pass);
        Expect("Guard drops a dead TTL", guard.TestRun(deadTtl) == Drop);
        Expect("Guard drops a ping of death", guard.TestRun(pingOfDeath) == Drop);
        Expect("Guard drops the blocked port", guard.TestRun(blocked) == Drop);
        Expect("  and counted each reason once (and the two it passed)",
            verdicts[0] == 2 && verdicts[1] == 1 && verdicts[2] == 1 && verdicts[3] == 1);

        Console.WriteLine(failures == 0 ? "  Wire behaves" : $"  {failures} checks failed");
        return failures == 0;
    }

    /// <summary>Attaches <c>Observe</c> to a real interface and prints the UDP datagrams it sees until the token is cancelled.</summary>
    public static void Live(string interfaceName, CancellationToken ct)
    {
        using var wire = Skeletons.TryLoad("Wire", () => WireSkeleton.Load());
        if (wire is null) return;

        using var attachment = wire.Observe.Attach(interfaceName);
        Console.WriteLine($"  Observe is on {interfaceName}; Ctrl-C to stop");

        try
        {
            wire.Events.Consume((scoped ref readonly DatagramEvent e) =>
                Console.WriteLine($"  udp {Frames.Address(e.Source)}:{e.SourcePort} -> {Frames.Address(e.Dest)}:{e.DestPort}, {e.Length} bytes, {e.Letters} letters"), ct);
        }
        catch (OperationCanceledException) { }

        Console.WriteLine($"  tcp {wire.ByProtocol[6]}, udp {wire.ByProtocol[17]}, icmp {wire.ByProtocol[1]}");
    }
}

/// <summary>Builds Ethernet, IPv4 and UDP or ICMP frames by hand. The checksums are not computed: nothing here looks at them.</summary>
static class Frames
{
    public static byte[] Udp(int destPort, string payload, byte ttl = 64)
    {
        var data = Encoding.ASCII.GetBytes(payload);
        var frame = Ipv4(proto: 17, ttl, totalLength: 20 + 8 + data.Length, extra: 8 + data.Length);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(34), 40000);           // source port
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(36), (ushort)destPort);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(38), (ushort)(8 + data.Length));
        data.CopyTo(frame, 42);
        return frame;
    }

    public static byte[] Icmp(int totalLength)
    {
        var frame = Ipv4(proto: 1, ttl: 64, totalLength, extra: 8);
        frame[34] = 8; // echo request
        return frame;
    }

    static byte[] Ipv4(byte proto, byte ttl, int totalLength, int extra)
    {
        var frame = new byte[14 + 20 + extra];
        frame.AsSpan(0, 6).Fill(0xAA);                                             // destination MAC
        frame.AsSpan(6, 6).Fill(0xBB);                                             // source MAC
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), 0x0800);           // IPv4
        frame[14] = 0x45;                                                          // version 4, 5 words of header
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(16), (ushort)totalLength);
        frame[22] = ttl;
        frame[23] = proto;
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(26), 0x0A000001);       // 10.0.0.1
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(30), 0x0A000002);       // 10.0.0.2
        return frame;
    }

    /// <summary>An address the way the program reads it: <c>Ipv4Hdr.SourceAddress</c> is the host-order number.</summary>
    public static string Address(uint a) => $"{a >> 24}.{(a >> 16) & 255}.{(a >> 8) & 255}.{a & 255}";
}
