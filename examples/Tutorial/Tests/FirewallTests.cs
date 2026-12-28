using Nbpf.Kernel;
using Nbpf.Testing;
using Xunit;

namespace Tests;

public class FirewallTests
{
    private const ushort Blocked = 9999;

    // A frame from 10.0.0.1 to 10.0.0.2 with a UDP datagram in it. Lengths and checksums are worked out.
    private static PacketBuilder Datagram(ushort port) => new PacketBuilder()
        .Ethernet()
        .IPv4("10.0.0.1", "10.0.0.2")
        .Udp(40000, port)
        .Payload("hello");

    [BpfFact]
    public void Drops_the_blocked_port_and_counts_it()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });

        var run = firewall.Filter.Run(Datagram(Blocked).Build());

        Assert.Equal(XdpAction.Drop, run.Action);
        Assert.Equal(1ul, firewall.Dropped);
    }

    [BpfFact]
    public void Passes_another_port_and_leaves_the_packet_alone()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });
        var frame = Datagram(53).Build();

        var run = firewall.Filter.Run(frame);

        Assert.Equal(XdpAction.Pass, run.Action);
        Assert.Equal(frame, run.Data);
        Assert.Equal(53, run.Packet.Udp!.DestinationPort);
        Assert.True(run.Packet.ChecksumsValid);
        Assert.Equal(0ul, firewall.Dropped);
    }

    [BpfFact]
    public void Finds_the_port_behind_IPv4_options()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });
        // Four no-operation options: the UDP header starts four bytes further on.
        var frame = new PacketBuilder()
            .Ethernet()
            .IPv4("10.0.0.1", "10.0.0.2", ip => ip.Options = [1, 1, 1, 1])
            .Udp(40000, Blocked)
            .Build();

        Assert.Equal(XdpAction.Drop, firewall.Filter.Run(frame).Action);
    }
}
