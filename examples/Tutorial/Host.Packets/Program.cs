using Host;

// The interface to watch: `lo` is the loopback interface, which every machine has.
var device = args.Length > 0 ? args[0] : "lo";

using var packets = PacketsSkeleton.Load();
using var attachment = packets.Count.Attach(device);

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine($"Counting IPv4 packets on {device}. Press Ctrl-C to stop.");

while (!stop.Token.WaitHandle.WaitOne(2000))
    Console.WriteLine($"icmp {packets.ByProtocol[1]}   tcp {packets.ByProtocol[6]}   udp {packets.ByProtocol[17]}");
