using System.Buffers.Binary;
using Host;
using Nbpf.Kernel;

var device = args.Length > 0 ? args[0] : "lo";
ushort port = args.Length > 1 ? ushort.Parse(args[1]) : (ushort)9999;

// The program's `static readonly` field is an option here: it is set before the kernel checks the program.
using var firewall = FirewallSkeleton.Load(new() { BlockedPort = port });

// Try the program on two packets made by hand. No interface is involved.
Console.WriteLine($"a datagram for port {port}: {(XdpAction)firewall.Filter.TestRun(Udp(port))}");
Console.WriteLine($"a datagram for port 53: {(XdpAction)firewall.Filter.TestRun(Udp(53))}");

using var attachment = firewall.Filter.Attach(device);

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine($"Dropping UDP datagrams for port {port} on {device}. Press Ctrl-C to stop.");

while (!stop.Token.WaitHandle.WaitOne(2000))
    Console.WriteLine($"{firewall.Dropped} dropped");

// An Ethernet frame with an IPv4 header and a UDP header, and nothing after it.
static byte[] Udp(ushort destinationPort)
{
    var frame = new byte[14 + 20 + 8];
    BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), 0x0800);        // Ethernet: the payload is IPv4
    frame[14] = 0x45;                                                       // IPv4, with a header of 5 words
    frame[23] = 17;                                                         // the protocol: UDP
    BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(36), destinationPort);
    return frame;
}
