using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Helpers that take memory and kernel objects, called through their generated stubs.</summary>
public class KernelHelperTests
{
    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int PrctlSetName(int option, string name, ulong a3, ulong a4, ulong a5);

    private static BpfObject Load()
    {
        Assert.Equal(0, PrctlSetName(15, "nbpf-helpers", 0, 0, 0)); // PR_SET_NAME
        var name = new byte[16];
        "nbpf-helpers"u8.CopyTo(name);
        return BpfObject.Load(
            ObjectWriterTests.WriteObject("TypedHelpers"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ExpectedLow"] = BitConverter.ToInt64(name, 0), ["ExpectedHigh"] = BitConverter.ToInt64(name, 8) } });
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_buffer_is_passed_with_its_size_and_a_value_is_written_back()
    {
        using var obj = Load();
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        obj.Programs["Rewrite"].TestRun(new byte[64]);

        Assert.Equal(0x1122334455667788ul, seen[0u]);
        Assert.Equal(65536ul, seen[1u]);
    }

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void The_path_a_system_call_is_given_is_read_from_user_memory()
    {
        const string Path = "/tmp/nbpf-helpers-file";
        File.WriteAllText(Path, "x");
        using var obj = Load();
        using var link = obj.Programs["OnOpen"].AttachTracepoint();

        using (File.OpenHandle(Path))
        {
        }

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        var path = obj.Maps["paths"].AsTyped<uint, PathBytes>()[0u];
        var bytes = MemoryMarshal.AsBytes(new ReadOnlySpan<PathBytes>(ref path));
        Assert.Equal(Path, Encoding.UTF8.GetString(bytes[..bytes.IndexOf((byte)0)]));
        Assert.Equal((ulong)Path.Length + 1, seen[2u]);
        Assert.Equal(1ul, seen[3u]);
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void A_helper_returns_a_kernel_pointer_and_takes_the_context()
    {
        using var obj = Load();
        var program = obj.Programs["OnTest"];
        using var link = program.AttachTracing();

        program.TestRunTracing();

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(1ul, seen[4u]);
        Assert.Equal(1ul, seen[5u]);
        Assert.Equal(6ul, seen[6u]); // "40-2-" and the NUL: a null %s is the empty string
        Assert.Equal(12ul, seen[7u]);
        Assert.Equal(1ul, seen[9u]);
    }
}
