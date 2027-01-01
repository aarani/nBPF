using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nbpf.Core.Native;
using Nbpf.Kernel;
using Nbpf.Testing;

[assembly: DoNotParallelize]

namespace MSTestTests;

[TestClass]
public sealed class FirewallTests
{
    private const ushort Blocked = 9999;

    // A test that loads a program is inconclusive, with the reason, where it cannot be (not Linux, no privileges, too old a kernel).
    [TestInitialize]
    public void NeedsAKernel()
    {
        if (Requirements.All(Requirements.ProgramType(BpfProgType.Xdp), Requirements.KernelVersion("5.15")) is { } reason)
            Assert.Inconclusive(reason);
    }

    private static byte[] Datagram(ushort port) => new PacketBuilder()
        .Ethernet()
        .IPv4("10.0.0.1", "10.0.0.2")
        .Udp(40000, port)
        .Payload("hello")
        .Build();

    [TestMethod]
    public void Drops_the_blocked_port_and_counts_it()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });

        var run = firewall.Filter.Run(Datagram(Blocked));

        Assert.AreEqual(XdpAction.Drop, run.Action);
        Assert.AreEqual(1ul, firewall.Dropped);
    }

    [TestMethod]
    public void Passes_another_port()
    {
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });

        Assert.AreEqual(XdpAction.Pass, firewall.Filter.Run(Datagram(53)).Action);
    }
}
