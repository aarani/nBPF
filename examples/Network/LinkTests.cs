using System.Globalization;
using System.Text.RegularExpressions;
using Nbpf.Kernel;
using Xunit;

namespace NetworkTests;

public class LinkTests
{
    private const ushort Blocked = 9999;

    [NetworkFact("ping")]
    public void A_ping_crosses_the_link()
    {
        using var link = new Link();

        Assert.True(link.Answers(link.There, Link.HereAddress));
    }

    [NetworkFact("ping", "tc")]
    public void Tc_delays_what_leaves_an_interface()
    {
        using var link = new Link();
        Link.Run("tc", "qdisc", "add", "dev", link.Here, "root", "netem", "delay", "100ms");

        var answer = link.There("ping", "-c", "1", "-W", "5", Link.HereAddress);

        var milliseconds = double.Parse(Regex.Match(answer, @"time=([0-9.]+) ms").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.True(milliseconds >= 90, answer);
    }

    [NetworkFact("ping", "nft")]
    public void An_nft_rule_drops_the_ping()
    {
        using var link = new Link();
        link.There("nft", "add", "table", "inet", "test");
        link.There("nft", "add", "chain", "inet", "test", "input", "{ type filter hook input priority 0; }");
        link.There("nft", "add", "rule", "inet", "test", "input", "icmp", "type", "echo-request", "counter", "drop");

        Assert.False(link.Answers(Link.Run, Link.ThereAddress));
        Assert.Contains("packets 1 ", link.There("nft", "list", "table", "inet", "test"));
    }

    [NetworkFact("ping", "iptables")]
    public void An_iptables_rule_drops_the_ping()
    {
        using var link = new Link();
        link.There("iptables", "-A", "INPUT", "-p", "icmp", "-m", "comment", "--comment", "no pings", "-j", "DROP");

        Assert.False(link.Answers(Link.Run, Link.ThereAddress));
        Assert.Contains("no pings", link.There("iptables", "-S", "INPUT"));
    }

    [NetworkFact("ethtool", "ss", "lsmod")]
    public void The_interface_says_what_it_is()
    {
        using var link = new Link();

        Assert.Contains("driver: veth", Link.Run("ethtool", "-i", link.Here));
        Assert.Contains("State", Link.Run("ss", "-u", "-a"));
        Assert.StartsWith("Module", Link.Run("lsmod"));
    }

    [AttachFact("bash", "bpftool")]
    public void The_firewall_drops_the_blocked_port_on_the_link()
    {
        using var link = new Link();
        using var firewall = FirewallSkeleton.Load(new() { BlockedPort = Blocked });
        using var attachment = firewall.Filter.Attach(link.Here);

        // What bpftool sees attached to the interface.
        Assert.Contains(link.Here, Link.Run("bpftool", "net", "show", "dev", link.Here));

        // bash opens a UDP socket for /dev/udp; the datagram comes in on Here, where the program is.
        link.There("bash", "-c", $"echo hello > /dev/udp/{Link.HereAddress}/{Blocked}");

        Assert.True(SpinWait.SpinUntil(() => firewall.Dropped >= 1, TimeSpan.FromSeconds(10)), "no datagram was dropped");
    }
}
