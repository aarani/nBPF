---
title: "5. Look at network packets"
sidebar_label: "5. Look at packets"
sidebar_position: 5
---

# 5. Look at network packets

[Open this chapter in VS Code, in your browser](/playground?sample=Packets)

Time for the other family of programs. An **XDP** program runs for every packet that arrives on a network interface, before the
rest of the kernel has looked at it. This one reads each packet's headers and counts packets by protocol.

## Step 1: write the program

Create `Kernel/Packets.cs`:

<!-- sample: examples/Tutorial/Kernel/Packets.cs -->
```csharp title="Kernel/Packets.cs"
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class Packets
{
    // IP protocol number (1 is ICMP, 6 is TCP, 17 is UDP) -> packets seen.
    [MaxEntries(256)] static ArrayMap<uint, ulong> byProtocol;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        var packet = ctx.Packet;

        // A packet starts with an Ethernet header. Is it all there, and does it carry IPv4?
        if (!packet.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip)
            return XdpAction.Pass;

        // The IPv4 header follows the 14 bytes of the Ethernet header.
        if (!packet.TryRead(14, out Iphdr ip))
            return XdpAction.Pass;

        var count = byProtocol.Lookup((uint)ip.Protocol);
        if (!count.IsNull)
            Atomic.Add(ref count.Value, 1);

        return XdpAction.Pass;
    }
}
```

What is new:

- **`[Xdp]`** makes this an XDP program. It takes an `XdpContext` and returns an `XdpAction`: what to do with the packet.
  `XdpAction.Pass` lets it continue as if the program were not there.
- **`ctx.Packet`** is the packet's bytes, as a cursor that only lets you read safely.
- **`packet.TryRead(out Ethhdr eth)`** does two things at once: it checks that a whole Ethernet header is inside the packet, and
  if so copies it out. The check is the point. A packet can be any length, and the [verifier](../concepts/verifier.md) refuses a
  program that might read past its end. With `TryRead` you cannot forget.
- **`Ethhdr` and `Iphdr`** are the kernel's own header structures, from `Nbpf.Kernel.Structs`. Their fields have the kernel's
  names in C# style: `h_proto` is `HProto`.
- **`eth.HProto != EtherType.Ip`**: the Ethernet header says what follows it. Anything that is not IPv4 is passed untouched.
  Numbers that travel in network byte order, like this one, are converted when you read them, so you compare with ordinary values.
- **`packet.TryRead(14, out Iphdr ip)`** reads at an offset. An Ethernet header is 14 bytes.
- **`ArrayMap<uint, ulong>`** has 256 slots that always exist, one for each possible protocol number. `Lookup` on an array map
  still has to be checked, because the index could be out of range.

A packet program should always have an answer for a packet it does not understand, and that answer is nearly always `Pass`.

## Step 2: write the application

Replace `Host/Program.cs`:

<!-- sample: examples/Tutorial/Host.Packets/Program.cs -->
```csharp title="Host/Program.cs"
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
```

`packets.Count.Attach(device)` attaches the program to a network interface by name. An XDP program is attached to one
interface, so unlike the tracepoint, `Attach` takes an argument. The indexer `ByProtocol[1]` reads one slot of the map.

The default is `lo`, the loopback interface: traffic from the machine to itself. It is a safe place to experiment, because
nothing you do there affects your connection to the machine.

## Step 3: run it

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

In another terminal, send some traffic through loopback:

```bash
ping -c 3 127.0.0.1
```

```text
Counting IPv4 packets on lo. Press Ctrl-C to stop.
icmp 0   tcp 0   udp 0
icmp 6   tcp 0   udp 0
```

Three pings count as six because the request and the reply both arrive on `lo`.

To watch a real interface, pass its name (`ip link` lists them):

```bash
sudo dotnet Host/bin/Debug/net10.0/Host.dll eth0
```

This program passes every packet, so it is harmless on any interface.

## Try it

- Count IPv6 packets too: `EtherType.Ipv6`, in a second map or a global.
- Add up bytes instead of packets: `ip.TotLen` is the length of the IP packet.

Next: [drop packets, with a setting](firewall.md).
