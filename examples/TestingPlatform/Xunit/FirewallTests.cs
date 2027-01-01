using Nbpf.Core.Native;
using Nbpf.Kernel;
using Nbpf.Testing;
using Xunit;

namespace XunitTests;

public sealed class FirewallTests
{
    private const ushort Blocked = 9999;

    // A test that loads a program is skipped, with the reason, where it cannot be (not Linux, no privileges, too old a kernel).
    public FirewallTests()
    {
        if (Requirements.All(Requirements.ProgramType(BpfProgType.Xdp), Requirements.KernelVersion("5.15")) is { } reason)
            Assert.Skip(reason);
    }

    private static byte[] Datagram(ushort port) => new PacketBuilder()
        .Ethernet()
        .IPv4("10.0.0.1", "10.0.0.2")
        .Udp(40000, port)
        .Payload("hello")
        .Build();

    [Fact]
    public void Drops_the_blocked_port_and_counts_it()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });

        var run = firewall.Filter.Run(Datagram(Blocked));

        Assert.Equal(XdpAction.Drop, run.Action);
        Assert.Equal(1ul, firewall.Dropped);
    }

    [Fact]
    public void Passes_another_port()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });

        Assert.Equal(XdpAction.Pass, firewall.Filter.Run(Datagram(53)).Action);
    }
}
