using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Fentry and fexit programs, and kprobes with typed parameters: the arguments are typed from the probed function's prototype, and the pointers an fentry or fexit program
/// gets are read with plain loads.
/// </summary>
public class KernelTracingTests
{
    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int PrctlSetName(int option, string name, ulong a3, ulong a4, ulong a5);

    internal static Dictionary<string, long> NameThisThread(string name)
    {
        Assert.Equal(0, PrctlSetName(15, name, 0, 0, 0)); // PR_SET_NAME
        var padded = new byte[16];
        File.ReadAllBytes("/proc/thread-self/comm").TakeWhile(b => b != (byte)'\n').Take(15).ToArray().CopyTo(padded, 0);
        return new Dictionary<string, long> { ["ExpectedLow"] = BitConverter.ToInt64(padded, 0), ["ExpectedHigh"] = BitConverter.ToInt64(padded, 8) };
    }

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>Connects over IPv4 on this thread a few times, and gives the port connected to.</summary>
    private static int Connect(int times)
    {
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(times);
        var port = ((IPEndPoint)listener.LocalEndPoint!).Port;
        for (var i = 0; i < times; i++)
        {
            using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            client.Connect(IPAddress.Loopback, port);
        }

        return port;
    }

    [Fact]
    public void Trusted_pointers_are_read_with_loads_and_a_kprobes_pointers_with_probe_reads()
    {
        var (code, fentry, error) = Run("ir", IlCorpus.FixturesPath, "--type", "ConnectTracing");
        Assert.Equal((0, ""), (code, error));
        Assert.Contains("[fentry, section fentry/tcp_v4_connect]", fentry);
        Assert.Contains("[fexit, section fexit/tcp_v4_connect]", fentry);
        Assert.DoesNotContain("bpf_probe_read_kernel", fentry);

        (code, var kprobe, error) = Run("ir", IlCorpus.FixturesPath, "--type", "ConnectProbe");
        Assert.Equal((0, ""), (code, error));
        Assert.Contains("bpf_probe_read_kernel", kprobe);
    }

    [Fact]
    public void A_program_on_a_kernel_function_takes_one_context_whatever_its_method_declares()
    {
        var btf = BtfReader.Read(ElfReader.Read(ObjectWriterTests.WriteObject("ConnectTracing")).FindSection(".BTF")!.Data);
        foreach (var name in new[] { "Enter", "Exit" })
        {
            var function = Assert.Single(btf.Types.OfType<IBtfFunc>(), f => f.Name == name);
            Assert.Equal("ctx", Assert.Single(function.Proto.Params).Name);
        }
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void An_fentry_and_an_fexit_program_get_the_functions_arguments_and_return_value_and_read_through_its_pointers()
    {
        var constants = NameThisThread("nbpf-fentry");
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("ConnectTracing"), new BpfLoadOptions { Constants = constants });
        using var enter = obj.Programs["Enter"].AttachTracing();
        using var leave = obj.Programs["Exit"].AttachTracing();

        const int Connections = 3;
        var port = BinaryPrimitives.ReverseEndianness((ushort)Connect(Connections));

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(
            [Connections, Connections, Connections, Connections, port, port, port],
            Enumerable.Range(0, 7).Select(i => (int)seen[(uint)i]));
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void A_test_run_of_the_kernels_test_functions_gives_the_programs_their_arguments()
    {
        var constants = NameThisThread("nbpf-fentry");
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("FentryTest"), new BpfLoadOptions { Constants = constants });
        using var argument = obj.Programs["Argument"].AttachTracing();
        using var result = obj.Programs["Result"].AttachTracing();
        using var nothing = obj.Programs["Null"].AttachTracing();

        Assert.Equal(0u, obj.Programs["Argument"].TestRunTracing());

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal((1ul, 102ul, 100ul), (seen[0u], seen[1u], seen[2u]));
    }

    [Fact]
    public void A_function_is_read_with_plain_loads_where_every_caller_passes_a_pointer_the_verifier_knows()
    {
        var (code, output, error) = Run("ir", IlCorpus.FixturesPath, "--type", "NewTask");
        Assert.Equal((0, ""), (code, error));
        var functions = output.Split("\nfunc ");
        Assert.DoesNotContain("bpf_probe_read_kernel", Assert.Single(functions, f => f.StartsWith("NewTask.Pid(", StringComparison.Ordinal)));
        Assert.Contains("bpf_probe_read_kernel", Assert.Single(functions, f => f.StartsWith("NewTask.Tgid(", StringComparison.Ordinal)));
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void A_pointer_a_loop_moves_and_functions_given_known_and_unknown_pointers_read_the_same_tasks()
    {
        var constants = NameThisThread("nbpf-newtask");
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("NewTask"), new BpfLoadOptions { Constants = constants });
        using var woken = obj.Programs["Woken"].AttachTracing();

        var thread = new Thread(() => { });
        thread.Start();
        thread.Join();

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.InRange(seen[0u], 1ul, 16ul);
        // The new task is a thread of this process: its group is the current task's, read both ways, and its id is its own.
        Assert.NotEqual(0ul, seen[1u]);
        Assert.Equal(seen[2u], seen[1u]);
        Assert.NotEqual(seen[1u], seen[3u]);
    }

    [KernelFact(ProgType = BpfProgType.Kprobe)]
    public void A_kprobe_and_a_kretprobe_get_typed_arguments_from_the_registers()
    {
        var constants = NameThisThread("nbpf-typed");
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("ConnectProbe"), new BpfLoadOptions { Constants = constants });
        using var enter = obj.Programs["Enter"].AttachKprobe();
        using var leave = obj.Programs["Return"].AttachKprobe();

        const int Connections = 3;
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        ProbeRuns.Count(
            () => Connect(Connections),
            ProbeCount.Exactly(obj.Programs["Enter"], "connects", () => seen[0u], Connections),
            ProbeCount.Exactly(obj.Programs["Return"], "connects that returned 0", () => seen[1u], Connections));

        Assert.Equal(2ul, seen[2u]); // AF_INET
    }
}
