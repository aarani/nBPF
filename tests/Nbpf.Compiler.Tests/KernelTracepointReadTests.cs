using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Nbpf.Btf;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Tracepoint programs that read their event's fields through its generated context type.</summary>
public class KernelTracepointReadTests
{
    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int PrctlSetName(int option, string name, ulong a3, ulong a4, ulong a5);

    private static (long Low, long High) Words(ReadOnlySpan<byte> name)
    {
        var padded = new byte[16];
        name[..Math.Min(name.Length, 15)].CopyTo(padded);
        return (BitConverter.ToInt64(padded, 0), BitConverter.ToInt64(padded, 8));
    }

    [Fact]
    public void Fields_of_a_record_with_a_kernel_structure_are_relocated_against_it()
    {
        var btf = BtfReader.Read(ElfReader.Read(ObjectWriterTests.WriteObject("TracepointReads")).FindSection(".BTF")!.Data);
        var record = Assert.Single(btf.Types.OfType<IBtfStruct>(), s => s.Name == "trace_event_raw_sched_process_exec");
        Assert.Contains(record.Members, m => m.Name == "pid");
        Assert.Contains(record.Members, m => m.Name == "__data_loc_filename");
        // A system call's record has no structure in the kernel: the format's offsets are what is read.
        Assert.DoesNotContain(btf.Types.OfType<IBtfStruct>(), s => s.Name.Contains("openat", StringComparison.Ordinal));
    }

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    [SupportedOSPlatform("linux")]
    public void The_fields_of_each_event_are_what_happened()
    {
        var script = Path.Combine(Path.GetTempPath(), "nbpf-exec");
        File.WriteAllText(script, "#!/bin/sh\nexit 0\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        Assert.Equal(0, PrctlSetName(15, "nbpf-events", 0, 0, 0)); // PR_SET_NAME
        var thread = Words("nbpf-events"u8);
        var exec = Words("nbpf-exec"u8);
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("TracepointReads"),
            new BpfLoadOptions
            {
                Constants = new Dictionary<string, long>
                {
                    ["ExpectedLow"] = thread.Low, ["ExpectedHigh"] = thread.High, ["ScriptLow"] = exec.Low, ["ScriptHigh"] = exec.High,
                },
            });
        using var onExec = obj.Programs["OnExec"].AttachTracepoint();
        using var onOpen = obj.Programs["OnOpen"].AttachTracepoint();
        using var onSwitch = obj.Programs["OnSwitch"].AttachTracepoint();
        using var onState = obj.Programs["OnState"].AttachTracepoint();
        using var onLock = obj.Programs["OnLock"].AttachTracepoint();

        Marshal.FreeHGlobal(Marshal.AllocHGlobal(1 << 24)); // a mapping made and removed

        using (var process = Process.Start(script))
            process.WaitForExit();
        using (File.OpenHandle("/proc/self/status"))
        {
        }

        Thread.Sleep(20); // a switch away from this thread
        int port;
        using (var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
        {
            listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            listener.Listen(1);
            port = ((IPEndPoint)listener.LocalEndPoint!).Port;
            using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            client.Connect(IPAddress.Loopback, port);
        }

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        var path = obj.Maps["path"].AsTyped<uint, PathBytes>()[0u];
        var bytes = MemoryMarshal.AsBytes(new ReadOnlySpan<PathBytes>(ref path));

        Assert.Equal(script, Encoding.UTF8.GetString(bytes[..bytes.IndexOf((byte)0)]));
        Assert.Equal((ulong)script.Length + 1, seen[0u]);
        Assert.Equal(1ul, seen[1u]);
        Assert.InRange(seen[2u], 1ul, ulong.MaxValue);
        Assert.Equal(15ul, seen[4u]);
        Assert.Equal((ulong)port, seen[5u]);
        Assert.Equal(0x0100007Ful, seen[6u]); // 127.0.0.1, the bytes as they are in memory
        Assert.Equal(127ul, seen[7u]);
        Assert.Equal(1ul, seen[8u]);
        Assert.Equal(1ul, seen[9u]);
    }
}
