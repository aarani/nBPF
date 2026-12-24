---
title: "6. Drop packets, with a setting"
sidebar_label: "6. Drop packets"
sidebar_position: 6
---

# 6. Drop packets, with a setting

[Open this chapter in VS Code, in your browser](/playground?sample=Firewall)

So far the programs only watched. An XDP program can also decide. This one is a tiny firewall: it drops UDP datagrams sent to one
port. Which port is a setting the application chooses. And you will test the program on packets made by hand, with no network
involved.

## Step 1: write the program

Create `Kernel/Firewall.cs`:

<!-- sample: examples/Tutorial/Kernel/Firewall.cs -->
```csharp title="Kernel/Firewall.cs"
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class Firewall
{
    // A setting. The application may change it before the program is loaded, and never after.
    static readonly ushort BlockedPort = 9999;

    static ulong dropped;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var packet = ctx.Packet;
        if (!packet.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip)
            return XdpAction.Pass;
        if (!packet.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp)
            return XdpAction.Pass;

        // The IPv4 header says how long it is, in 32-bit words.
        if (!packet.TryRead(14 + ip.Ihl * 4, out Udphdr udp))
            return XdpAction.Pass;

        if (udp.Dest != BlockedPort)
            return XdpAction.Pass;

        Atomic.Add(ref dropped, 1);
        return XdpAction.Drop;
    }
}
```

What is new:

- **`static readonly ushort BlockedPort = 9999`** is a setting. The application may replace the value before the program is
  loaded. After that it is a constant, and the kernel treats it as one: the verifier knows the value and can remove code that the
  setting makes unreachable.
- **`ip.Ihl * 4`**: an IPv4 header is not always the same length, and the header says how long it is. So the UDP header is at an
  offset the program computes. `TryRead` checks that offset against the real end of the packet, whatever it turns out to be.
- **`udp.Dest`** is the destination port, already converted from network byte order.
- **`XdpAction.Drop`** throws the packet away. Nothing later in the kernel ever sees it, and no application receives it.

## Step 2: write the application

Replace `Host/Program.cs`:

<!-- sample: examples/Tutorial/Host.Firewall/Program.cs -->
```csharp title="Host/Program.cs"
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
```

- **`Load(new() { BlockedPort = port })`**: the skeleton has an option for every `static readonly` field of the program. Leave
  one out and the program keeps the value written in its source.
- **`firewall.Filter.TestRun(packet)`** asks the kernel to run the loaded program once on the bytes you give it, and returns what
  the program returned. The program is not attached to anything yet. This is how you test a packet program: quickly, repeatably,
  and without sending real traffic.
- **`firewall.Dropped`** is the global, as in chapter 1.

## Step 3: run it

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

The two test runs print first:

```text
a datagram for port 9999: Drop
a datagram for port 53: Pass
Dropping UDP datagrams for port 9999 on lo. Press Ctrl-C to stop.
0 dropped
```

Now send real datagrams from another terminal. In bash:

```bash
echo hello > /dev/udp/127.0.0.1/9999
echo hello > /dev/udp/127.0.0.1/9999
```

```text
2 dropped
```

Choose the interface and the port on the command line:

```bash
sudo dotnet Host/bin/Debug/net10.0/Host.dll lo 5353
```

:::warning Before you attach a dropping program to a real interface
Make sure it cannot drop the traffic you are using to reach the machine. Test with `TestRun` first, and try it in a virtual
machine. If you do lock yourself out, the program is detached when the application exits.
:::

## Settings that change while the program runs

A `static readonly` setting is fixed at load. For something you want to change later, such as a list of blocked ports, use a map:
the application updates it whenever it likes and the program looks the port up for every packet.

## Try it

- Block a set of ports: a `HashMap<ushort, byte>` that the application fills, and a `Lookup` in the program.
- Block TCP as well: `IpProto.Tcp` and `Tcphdr`, which also has a `Dest`.
- Write more test packets: one that is too short, one that is not IPv4. Check that both pass.

Next: [probe a kernel function](probes.md).
