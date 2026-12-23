using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The kfuncs of session programs and of the struct_ops interfaces, from C#, in a real kernel. A family is skipped where the running kernel's BTF has none of
/// its functions (<c>NeedsKfunc</c>): what brought each, and the options it needs, differ from kernel to kernel.
/// </summary>
public class KernelKfuncProgramTests
{
    private const int Calls = 3;

    [DllImport("libc")]
    private static extern int getpgid(int pid);

    [DllImport("libc")]
    private static extern int sched_setscheduler(int pid, int policy, in int priority);

    private static BpfObject Load(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name));

    private static BpfObject LoadForProbeThread(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name), new BpfLoadOptions
    {
        Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)ProbeThread.CommLow, ["ExpectedHigh"] = (long)ProbeThread.CommHigh },
    });

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15", NeedsKfunc = "bpf_session_cookie")]
    public void A_kprobe_session_runs_on_entry_and_on_return_and_keeps_its_cookie()
    {
        using var obj = LoadForProbeThread("KprobeSessions");
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var function = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getpgid" : "__x64_sys_getpgid";

        using var attachment = new KprobeMultiProgram(obj.Programs["Kernel"]).Attach([function]);
        ProbeThread.Run(() =>
        {
            for (var i = 0; i < Calls; i++)
                getpgid(0);
        });

        Assert.Equal([(ulong)Calls, Calls, 5 * Calls], new[] { counts[0u], counts[1u], counts[2u] });
    }

    // uprobe.session came a release after kprobe.session, with the same kfuncs.
    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "6.13", NeedsKfunc = "bpf_session_cookie")]
    public void A_uprobe_session_runs_on_entry_and_on_return_and_keeps_its_cookie()
    {
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64)
            return;

        using var obj = LoadForProbeThread("UprobeSessions");
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var function = UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_one");

        using var attachment = new UprobeMultiProgram(obj.Programs["User"]).Attach(UsdtTarget.Path, "nbpf_multi_one", Environment.ProcessId);
        ProbeThread.Run(() =>
        {
            for (var i = 0; i < Calls; i++)
                function(10);
        });

        Assert.Equal([(ulong)Calls, Calls, 7 * Calls], new[] { counts[0u], counts[1u], counts[2u] });
    }

    [KernelFact(ProgType = BpfProgType.StructOps, MinKernel = "5.15", NeedsKfunc = "tcp_reno_cong_avoid")]
    public void A_congestion_control_made_of_the_kernels_Reno_carries_a_connection()
    {
        using var obj = Load("CongestionKfuncs");
        using var registered = obj.StructOps["Reno"].Attach();
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.SetRawSocketOption(6, 13, Encoding.ASCII.GetBytes("nbpf_reno")); // SOL_TCP, TCP_CONGESTION
        client.Connect(listener.LocalEndPoint!);
        using var server = listener.Accept();

        var sent = new byte[64 * 1024];
        var received = new byte[sent.Length];
        var sending = Task.Run(() => client.Send(sent));
        for (var total = 0; total < sent.Length;)
            total += server.Receive(received, total, received.Length - total, SocketFlags.None);

        Assert.Equal(sent.Length, sending.Result);
        Assert.True(obj.Maps["calls"].AsTyped<uint, ulong>()[0u] >= 1, "the connection did not use the congestion control");
    }

    [KernelFact(ProgType = BpfProgType.StructOps, SchedExt = true, NeedsKfunc = "scx_bpf_dsq_insert")]
    public void A_scheduler_queues_its_tasks_with_the_kfuncs_of_sched_ext()
    {
        using var obj = Load("SchedulerKfuncs");
        var calls = obj.Maps["calls"].AsTyped<uint, ulong>();
        const int SchedNormal = 0, SchedExt = 7;

        using (obj.StructOps["Queueing"].Attach())
        {
            Exception? failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    Assert.Equal(0, sched_setscheduler(0, SchedExt, 0));
                    for (var i = 0; i < 20; i++)
                        Thread.Sleep(1); // each wake queues it again
                    sched_setscheduler(0, SchedNormal, 0);
                }
                catch (Exception e)
                {
                    failed = e;
                }
            });
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "the scheduler did not run the thread");
            Assert.Null(failed);
            Assert.True(calls[0u] >= 1, "the thread of the SCHED_EXT class was not queued");
            Assert.Equal("enabled", File.ReadAllText("/sys/kernel/sched_ext/state").Trim());
        }
    }

    // The kfunc is older than hid_bpf_ops, which is a struct_ops from 6.11.
    [KernelFact(ProgType = BpfProgType.StructOps, MinKernel = "6.11", NeedsKfunc = "hid_bpf_get_data")]
    public void The_verifier_takes_a_HID_filter_that_reads_its_report()
    {
        using var obj = Load("HidKfuncs");
        Assert.Contains("Events", obj.StructOps.Keys); // loading is what has the verifier read the members' programs
    }

    [KernelFact(ProgType = BpfProgType.StructOps, NeedsKfunc = "bpf_qdisc_skb_drop")]
    public void The_verifier_takes_a_queueing_discipline_that_drops()
    {
        using var obj = Load("DroppingQueue");
        Assert.Contains("Dropping", obj.StructOps.Keys);
    }
}
