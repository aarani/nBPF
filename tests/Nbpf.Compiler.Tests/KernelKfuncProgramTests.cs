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
[Collection(TestCgroup.Collection)] // one sched_ext scheduler can be registered at a time, and KernelTracingProgramTests registers one too
public class KernelKfuncProgramTests
{
    private static readonly ProbeThread Probe = new();

    private const int Calls = 3;

    [DllImport("libc")]
    private static extern int getpgid(int pid);

    [DllImport("libc")]
    private static extern int sched_setscheduler(int pid, int policy, in int priority);

    private static string Getpgid => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getpgid" : "__x64_sys_getpgid";

    private static BpfObject Load(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name));

    private static BpfObject LoadForProbeThread(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name), new BpfLoadOptions
    {
        Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)Probe.CommLow, ["ExpectedHigh"] = (long)Probe.CommHigh },
    });

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15", NeedsKfunc = "bpf_session_cookie")]
    public void A_kprobe_session_runs_on_entry_and_on_return_and_keeps_its_cookie()
    {
        using var obj = LoadForProbeThread("KprobeSessions");

        using var attachment = new KprobeMultiProgram(obj.Programs["Kernel"]).Attach([Getpgid]);

        AssertBothRuns(obj, "Kernel", () => getpgid(0), cookie: 5);
    }

    // Opened from a pin and given no section name, the program does not say that it is a session one: the kernel is asked.
    [KernelFact(ProgType = BpfProgType.Kprobe, Pinning = true, MinKernel = "6.12", NeedsKfunc = "bpf_session_cookie")]
    public void A_kprobe_session_opened_from_a_pin_is_attached_as_a_session()
    {
        using var obj = LoadForProbeThread("KprobeSessions");
        using var pins = new PinDirectory();
        obj.Programs["Kernel"].Pin(pins["session"]);
        using var opened = BpfProgram.Open(pins["session"]);

        Assert.Throws<ArgumentException>(() => opened.AttachKretprobeMulti([Getpgid]));
        Assert.Throws<ArgumentException>(() => opened.AttachKprobeMulti([Getpgid], mechanism: MultiProbeMechanism.PerProbe));
        Assert.Throws<ArgumentException>(() => opened.AttachUprobeMulti(UsdtTarget.Path, "nbpf_multi_one"));
        using var attachment = opened.AttachKprobeMulti([Getpgid]);

        Assert.Equal(MultiProbeMechanism.Link, attachment.Mechanism);
        AssertBothRuns(obj, "Kernel", () => getpgid(0), cookie: 5);
    }

    // uprobe.session came a release after kprobe.session, with the same kfuncs.
    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "6.13", NeedsKfunc = "bpf_session_cookie", UsdtTarget = true)]
    public void A_uprobe_session_runs_on_entry_and_on_return_and_keeps_its_cookie()
    {
        using var obj = LoadForProbeThread("UprobeSessions");
        var function = UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_one");

        using var attachment = new UprobeMultiProgram(obj.Programs["User"]).Attach(UsdtTarget.Path, "nbpf_multi_one", Environment.ProcessId);

        AssertBothRuns(obj, "User", () => function(10), cookie: 7);
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, Pinning = true, MinKernel = "6.13", NeedsKfunc = "bpf_session_cookie", UsdtTarget = true)]
    public void A_uprobe_session_opened_from_a_pin_is_attached_as_a_session()
    {
        using var obj = LoadForProbeThread("UprobeSessions");
        using var pins = new PinDirectory();
        obj.Programs["User"].Pin(pins["session"]);
        using var opened = BpfProgram.Open(pins["session"]);
        var function = UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_one");

        Assert.Throws<ArgumentException>(() => opened.AttachUretprobeMulti(UsdtTarget.Path, "nbpf_multi_one"));
        Assert.Throws<ArgumentException>(() => opened.AttachKprobeMulti([Getpgid]));
        using var attachment = opened.AttachUprobeMulti(UsdtTarget.Path, "nbpf_multi_one", Environment.ProcessId);

        Assert.Equal(MultiProbeMechanism.Link, attachment.Mechanism);
        AssertBothRuns(obj, "User", () => function(10), cookie: 7);
    }

    /// <summary>Calls from the thread the program counts, which should find an entry run, a return run and the entry's cookie for each.</summary>
    private static void AssertBothRuns(BpfObject obj, string name, Action call, int cookie)
    {
        var program = obj.Programs[name];
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        ProbeRuns.Count(
            () => Probe.Run(() =>
            {
                for (var i = 0; i < Calls; i++)
                    call();
            }),
            ProbeCount.Exactly(program, "entry runs", () => counts[0u], Calls),
            ProbeCount.Exactly(program, "return runs", () => counts[1u], Calls),
            ProbeCount.Exactly(program, "cookies added up", () => counts[2u], (ulong)(cookie * Calls), mostPerRun: (ulong)cookie));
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
    public void A_scheduler_queues_its_tasks_with_the_kfuncs_of_sched_ext() => RunScheduler("SchedulerKfuncs", "Queueing");

    [KernelFact(ProgType = BpfProgType.StructOps, SchedExt = true, NeedsKfunc = "scx_bpf_reenqueue_local___v2")]
    public void A_scheduler_calls_the_kfuncs_of_sched_ext_that_have_a_suffix() => RunScheduler("SchedulerSuffixedKfuncs", "Suffixed");

    /// <summary>Registers the scheduler of an object and has it run a thread of the SCHED_EXT class, which it counts in <c>calls</c>.</summary>
    private static void RunScheduler(string fixture, string scheduler)
    {
        using var obj = Load(fixture);
        var calls = obj.Maps["calls"].AsTyped<uint, ulong>();
        const int SchedNormal = 0, SchedExt = 7;

        using (obj.StructOps[scheduler].Attach())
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

    // Linux 6.18 has the kfunc as bpf_stream_vprintk_impl, which the loader finds by the other name.
    [KernelFact(MinKernel = "6.18")]
    public void A_line_without_arguments_is_written_to_the_programs_stream()
    {
        using var obj = Load("StreamWithoutArguments");

        Assert.Equal(2u, obj.Programs["Line"].TestRun(new byte[64])); // XDP_PASS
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
