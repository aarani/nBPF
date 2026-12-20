using System.Buffers.Binary;
using System.Net;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A longest-prefix-match trie, the map of routing tables and network allow lists, in the compiled object and in a real kernel.</summary>
public class LpmTrieTests
{
    private const uint Drop = 1;

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>The key of a prefix, with the address's bytes as they are in a packet (which is how the program reads them).</summary>
    private static Ipv4LpmKey Prefix(string address, uint length) =>
        new() { PrefixLength = length, Address = BitConverter.ToUInt32(IPAddress.Parse(address).GetAddressBytes()) };

    /// <summary>A frame whose IPv4 destination address, at offset 30, is <paramref name="address"/>; the first two bytes are what <c>Add</c> and <c>Remove</c> read.</summary>
    private static byte[] Frame(string address, byte first = 0, byte second = 0)
    {
        var frame = new byte[64];
        frame[0] = first;
        frame[1] = second;
        IPAddress.Parse(address).GetAddressBytes().CopyTo(frame, 30);
        return frame;
    }

    [Fact]
    public void The_map_is_a_trie_that_asks_for_no_preallocation_and_has_a_key_with_the_prefix_first()
    {
        var (code, output, error) = Run("ir", IlCorpus.FixturesPath, "--type", "LpmRoutes");

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("map routes: lpmtrie<Nbpf.Kernel.Ipv4LpmKey, uint>, max_entries 16", output);
    }

    [Fact]
    public void A_key_that_would_put_padding_between_the_prefix_and_the_data_is_refused()
    {
        var (code, _, error) = Run("ir", typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location, "--type", "LpmKeys");

        Assert.Equal(1, code);
        Assert.Contains("must start with a 32-bit prefix length", error);
        Assert.Contains("is at byte 8, and the kernel looks for it at byte 4", error);
    }

    [KernelFact]
    public void The_longest_prefix_that_holds_an_address_is_the_one_found_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("LpmRoutes"));
        Assert.Equal(BpfMapType.LpmTrie, obj.Maps["routes"].Type);
        var routes = obj.Maps["routes"].AsTyped<Ipv4LpmKey, uint>();
        var routed = obj.Maps["routed"].AsTyped<uint, uint>();
        var route = obj.Programs["Route"];

        routes[Prefix("10.0.0.0", 8)] = 1;
        routes[Prefix("10.1.0.0", 16)] = 2;
        routes[Prefix("10.1.2.0", 24)] = 3;

        uint Lookup(string address)
        {
            Assert.Equal(Drop, route.TestRun(Frame(address)));
            return routed[0u];
        }

        Assert.Equal(3u, Lookup("10.1.2.3"));       // /24
        Assert.Equal(2u, Lookup("10.1.9.9"));       // not the /24, so the /16
        Assert.Equal(1u, Lookup("10.9.9.9"));       // not the /16, so the /8
        Assert.Equal(0xFFFFu, Lookup("192.168.0.1")); // no prefix holds it
    }

    [KernelFact]
    public void The_program_adds_and_removes_prefixes_and_the_host_sees_them_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("LpmRoutes"));
        var routes = obj.Maps["routes"].AsTyped<Ipv4LpmKey, uint>();

        Assert.Equal(Drop, obj.Programs["Add"].TestRun(Frame("172.16.0.0", first: 12, second: 7)));
        Assert.True(routes.TryGetValue(Prefix("172.16.0.0", 12), out var value));
        Assert.Equal(7u, value);

        Assert.Equal(Drop, obj.Programs["Remove"].TestRun(Frame("172.16.0.0", first: 12)));
        Assert.False(routes.TryGetValue(Prefix("172.16.0.0", 12), out _));
    }
}
