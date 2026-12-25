using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A socket kept in a field of a struct is the pointer the field holds, not the field's address.</summary>
public class HeldSocketTests
{
    private static readonly Lazy<Dictionary<string, BpfCode>> Compiled = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".HeldSockets", StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);
        return compiled.Functions.ToDictionary(f => f.Name, Programs.FromCompiled);
    });

    private const long Drop = 1, Pass = 2;

    private static XdpEnvironment Environment(ulong found)
    {
        var environment = new XdpEnvironment();
        environment.AddMap("seen", keySize: 4, valueSize: 8, maxEntries: 4);
        environment.ScalarHelpers[HelperTable.FindByKernelName("bpf_sk_lookup_tcp")!.Id] = _ => found;
        environment.ScalarHelpers[HelperTable.FindByKernelName("bpf_sk_release")!.Id] = _ => 0;
        return environment;
    }

    [Fact]
    public void A_field_nothing_was_put_in_is_null()
    {
        Assert.Equal(Pass, Environment(0).Run(Compiled.Value["HeldSockets.Nothing"], new byte[14]));
    }

    [Theory]
    [InlineData(0ul, Pass)]
    [InlineData(0x1234_5678_9000ul, Drop)]
    public void IsNull_says_whether_the_socket_in_the_field_is(ulong found, long expected)
    {
        Assert.Equal(expected, Environment(found).Run(Compiled.Value["HeldSockets.Lookup"], new byte[14]));
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_socket_kept_in_a_field_is_tested_read_passed_on_and_released_in_the_kernel()
    {
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(1);
        var port = ((IPEndPoint)listener.LocalEndPoint!).Port;
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("HeldSockets"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ListenPort"] = BinaryPrimitives.ReverseEndianness((ushort)port) } });
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        obj.Programs["Find"].TestRun(new byte[64]);

        Assert.Equal(1ul, seen[0u]);
        Assert.Equal((ulong)port, seen[1u]);
        Assert.Equal(10ul, seen[2u]); // BPF_TCP_LISTEN
        Assert.Equal(1ul, seen[3u]);
    }
}
