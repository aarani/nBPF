using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The compiled tracing programs in the running kernel: raw and BTF tracepoints, fmod_ret, LSM and lsm_cgroup, iterators, syscall and perf_event
/// programs, and struct_ops implementations, each attached (or run) through the loader and watched doing what it says.
/// </summary>
[Collection(TestCgroup.Collection)] // lsm_cgroup moves the process, and the refusing hooks and registrations are system-wide
public partial class KernelTracingProgramTests
{
    private const int EPERM = 1, EACCES = 13, EEXIST = 17, EINVAL = 22;

    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int Prctl(int option, byte[] name, ulong a3, ulong a4, ulong a5);

    [DllImport("libc", SetLastError = true)]
    private static extern int open(string path, int flags);

    [DllImport("libc")]
    private static extern int close(int fd);

    [DllImport("libc", SetLastError = true)]
    private static extern int sched_setscheduler(int pid, int policy, in int priority);

    private static byte[] ObjectOf(string name) => ObjectWriterTests.WriteObject(name);

    /// <summary>The thread name the programs that act on the test's own thread look for, and the constants that tell them.</summary>
    private const string Watched = "nbpf-watched";

    private static BpfLoadOptions ForWatchedThread()
    {
        var comm = new byte[16];
        Encoding.ASCII.GetBytes(Watched, comm);
        return new BpfLoadOptions
        {
            Constants = new Dictionary<string, long> { ["ExpectedLow"] = BitConverter.ToInt64(comm, 0), ["ExpectedHigh"] = BitConverter.ToInt64(comm, 8) },
        };
    }

    /// <summary>Runs <paramref name="what"/> on a thread of its own with the watched name, so that nothing else the process does is caught by it.</summary>
    private static T OnWatchedThread<T>(Func<T> what)
    {
        T result = default!;
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            var name = new byte[16];
            Encoding.ASCII.GetBytes(Watched, name);
            var before = new byte[16];
            Assert.Equal(0, Prctl(16, before, 0, 0, 0)); // PR_GET_NAME
            try
            {
                Assert.Equal(0, Prctl(15, name, 0, 0, 0)); // PR_SET_NAME
                result = what();
            }
            catch (Exception e)
            {
                failed = e;
            }
            finally
            {
                Prctl(15, before, 0, 0, 0);
            }
        });
        thread.Start();
        thread.Join();
        return failed is null ? result : throw new InvalidOperationException("The watched thread failed.", failed);
    }

    /// <summary>open(2) of a file every system has: 0, or errno.</summary>
    private static int TryOpen()
    {
        int fd = open("/proc/self/status", 0);
        if (fd < 0)
            return Marshal.GetLastPInvokeError();
        close(fd);
        return 0;
    }

    private static void Eventually(Func<bool> condition, string what)
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(10), what);
            Thread.Sleep(10);
        }
    }

    // ------------------------------------------------------------ raw_tp, tp_btf

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void Raw_and_typed_tracepoints_see_the_same_new_task()
    {
        using var obj = BpfObject.Load(ObjectOf("NewTaskTracepoints"), ForWatchedThread());
        using var raw = new RawTracepointProgram(obj.Programs["Raw"]).Attach();
        using var typed = new TracingProgram(obj.Programs["Typed"]).Attach();
        Assert.Equal("task_newtask", raw.Name);
        Assert.Equal((TracingAttachType.BtfTracepoint, "task_newtask"), (typed.AttachType, typed.Function));

        OnWatchedThread(() =>
        {
            var thread = new Thread(() => { });
            thread.Start();
            thread.Join();
            return 0;
        });

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        const ulong CloneThread = 0x10000;
        Assert.Equal(seen[6u], seen[0u]); // a thread of the thread group that started it
        Assert.NotEqual(0ul, seen[0u]);
        Assert.Equal(CloneThread, seen[1u] & CloneThread);
        Assert.Equal(seen[1u], seen[2u]);
        Assert.Equal((seen[0u], seen[1u], seen[2u]), (seen[3u], seen[4u], seen[5u]));
    }

    // ------------------------------------------------------------ freplace, and fentry and fexit on a program

    [KernelFact(ProgType = BpfProgType.Ext)]
    public void Compiled_programs_watch_and_replace_a_compiled_program()
    {
        using var target = BpfObject.Load(ObjectOf("ReplaceableFilter"));
        var filter = new XdpProgram(target.Programs["Filter"]);
        using var obj = BpfObject.Load(ObjectOf("FilterReplacement"), new BpfLoadOptions
        {
            AttachTargets = new Dictionary<string, BpfProgramTarget>
            {
                ["Drop"] = new(filter), ["Entered"] = new(filter), ["Left"] = new(filter),
            },
        });
        var packet = new byte[64];
        var entries = obj.Global<ulong>("entries");
        var exits = obj.Global<ulong>("exits");
        using (var entered = new TracingProgram(obj.Programs["Entered"]).Attach())
        using (var left = new TracingProgram(obj.Programs["Left"]).Attach())
        {
            Assert.Equal((uint)Nbpf.Kernel.XdpAction.Pass, filter.TestRun(packet));
            Assert.Equal((1ul, 1ul, (ulong)Nbpf.Kernel.XdpAction.Pass), (entries.Value, exits.Value, obj.Global<ulong>("lastReturn").Value));
        }

        // The kernel takes no replacement of a function it traces: once the tracing programs are off it.
        DetachSettle.Settle(() => filter.TestRun(packet), () => entries.Value);
        DetachSettle.Settle(() => filter.TestRun(packet), () => exits.Value);
        using (var replacement = new FreplaceProgram(obj.Programs["Drop"]).Attach())
        {
            Assert.Equal("Filter", replacement.Function);
            Assert.Equal((uint)Nbpf.Kernel.XdpAction.Drop, filter.TestRun(packet));
            Assert.Equal(1ul, obj.Global<ulong>("replaced").Value);
        }

        DetachSettle.Until(() => filter.TestRun(packet) == (uint)Nbpf.Kernel.XdpAction.Pass, "the program was still replaced");
    }

    // ------------------------------------------------------------ raw_tp.w

    [KernelFact(ProgType = BpfProgType.RawTracepointWritable)]
    public void A_writable_raw_tracepoint_program_changes_the_buffer_the_tracepoint_hands_it()
    {
        using var obj = BpfObject.Load(ObjectOf("FailTestRuns"), ForWatchedThread());
        var pass = new XdpProgram(obj.Programs["Pass"]);
        var packet = new byte[64];
        Exception? RunOnWatched() => OnWatchedThread(() => Record.Exception(() => pass.TestRun(packet)));

        using (var attachment = new RawTracepointProgram(obj.Programs["Fail"]).Attach())
        {
            Assert.Equal("bpf_test_finish", attachment.Name);
            Assert.Equal(28, Assert.IsType<BpfException>(RunOnWatched()).Errno); // ENOSPC, which the program wrote
            Assert.Equal((uint)Nbpf.Kernel.XdpAction.Pass, pass.TestRun(packet)); // any other thread's run
        }

        Eventually(() => RunOnWatched() is null, "the program still changes the errno after detaching");
    }

    // ------------------------------------------------------------ fmod_ret

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void A_fmod_ret_program_refuses_what_the_function_would_allow_until_detached()
    {
        using var obj = BpfObject.Load(ObjectOf("RefuseOpenByReturn"), ForWatchedThread());
        using (var attachment = new TracingProgram(obj.Programs["Open"]).Attach())
        {
            Assert.Equal(TracingAttachType.ModifyReturn, attachment.AttachType);
            Assert.Equal(EPERM, OnWatchedThread(TryOpen));
            Assert.Equal(0, TryOpen()); // any other thread
        }

        Assert.Equal(0, OnWatchedThread(TryOpen));
        Assert.Equal(1ul, obj.Maps["refused"].AsTyped<uint, ulong>()[0u]);
    }

    // ------------------------------------------------------------ lsm

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true)]
    public void Lsm_programs_refuse_and_count_at_their_hooks_until_detached()
    {
        using var obj = BpfObject.Load(ObjectOf("RefuseOpenByHook"), ForWatchedThread());
        var asked = obj.Maps["asked"].AsTyped<uint, ulong>();
        using (var count = new LsmProgram(obj.Programs["Count"]).Attach())
        using (var freed = new LsmProgram(obj.Programs["Freed"]).Attach())
        {
            Assert.Equal(0, OnWatchedThread(TryOpen));
            Assert.True(asked[0u] >= 1);

            // Each program of a hook runs until one refuses, so the refusing one is attached after the counting one has been seen to run.
            using var refuse = new LsmProgram(obj.Programs["Open"]).Attach();
            Assert.Equal((TracingAttachType.Lsm, "file_open"), (refuse.AttachType, refuse.Function));
            Assert.Equal(EACCES, OnWatchedThread(TryOpen));
            Assert.Equal(0, TryOpen());
        }

        Assert.Equal(0, OnWatchedThread(TryOpen));
    }

    // ------------------------------------------------------------ lsm_cgroup

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true, MinKernel = "6.0")]
    public void An_lsm_cgroup_program_refuses_the_binds_of_its_cgroup_until_detached()
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(ObjectOf("RefuseBind"));
        var program = new CgroupProgram(obj.Programs["Bind"]);
        // A socket made and bound by a process of the cgroup: the kernel takes the cgroup of a socket hook from the socket or from the task, by hook and version.
        Exception? BindInside() => cgroup.Inside(() =>
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            return Record.Exception(() => socket.Bind(new IPEndPoint(IPAddress.Loopback, 0)));
        });

        using var outside = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        using (var attachment = program.Attach(cgroup.Path))
        {
            Assert.Equal(CgroupAttachType.LsmCgroup, attachment.AttachType);
            var refused = Assert.IsType<SocketException>(BindInside());
            Assert.Equal(SocketError.AccessDenied, refused.SocketErrorCode);
            outside.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        }

        Assert.Null(BindInside());
        Assert.Equal(1ul, obj.Maps["refused"].AsTyped<uint, ulong>()[0u]);
    }

    // ------------------------------------------------------------ iterators

    /// <summary>The lines of one walk of <c>TaskIterator</c>, and the thread group of those of this process: the kernel's ids, which in a container are not ours.</summary>
    private static (List<string> Ours, List<string> Others, string Group) Walk(IteratorAttachment iterator)
    {
        var lines = iterator.ReadAllText().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("end ", lines[^1]);
        var ours = lines.Where(l => l.StartsWith("task ", StringComparison.Ordinal)).ToList();
        Assert.True(ours.Count > 1, "the runtime has more threads than one");
        var group = Assert.Single(ours.Select(l => l.Split(' ')[2]).Distinct());
        Assert.Contains($"task {group} {group}", ours); // its main thread
        return (ours, [.. lines.Where(l => l.StartsWith("other ", StringComparison.Ordinal))], group);
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void A_task_iterator_writes_a_line_for_each_task()
    {
        using var obj = BpfObject.Load(ObjectOf("TaskIterator"));
        using var iterator = new IteratorProgram(obj.Programs["Tasks"]).Attach();

        var first = Walk(iterator);
        Assert.NotEmpty(first.Others);
        // Each read walks again.
        Assert.Equal(first.Group, Walk(iterator).Group);
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void A_task_iterator_can_be_bound_to_one_process_where_the_kernel_can_do_that()
    {
        using var obj = BpfObject.Load(ObjectOf("TaskIterator"));
        var program = new IteratorProgram(obj.Programs["Tasks"]);
        var options = new IteratorOptions { ProcessId = Environment.ProcessId };
        if (!KernelReleaseGate.Has("6.1", KernelAnswers.UnionHasMember("bpf_iter_link_info", "task")))
        {
            Assert.Equal("6.1", Assert.Throws<BpfFeatureUnsupportedException>(() => program.Attach(options)).MinimumKernel);
            return;
        }

        using var iterator = program.Attach(options);
        Assert.Empty(Walk(iterator).Others);

        Assert.Throws<ArgumentException>(() => program.Attach(new IteratorOptions { CgroupOrder = CgroupIteratorOrder.SelfOnly }));
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void Map_iterators_walk_a_maps_elements_and_the_maps()
    {
        using var obj = BpfObject.Load(ObjectOf("MapIterators"));
        var totals = obj.Maps["totals"].AsTyped<uint, ulong>();
        for (uint key = 1; key <= 3; key++)
            totals[key] = key * 10;

        var program = new IteratorProgram(obj.Programs["Entries"]);
        Assert.Throws<ArgumentException>(() => program.Attach()); // which map?
        using (var elements = program.Attach(obj.Maps["totals"].Handle))
        {
            var records = elements.ReadAll<EntryRecord>();
            Assert.Equal([0u, 1u, 2u], records.Select(r => r.Number));
            Assert.Equal([(1u, 10ul), (2u, 20ul), (3u, 30ul)], records.Select(r => (r.Key, r.Value)).Order());
            // The program doubled each value as it went.
            Assert.Equal([20ul, 40ul, 60ul], elements.ReadAll<EntryRecord>().Select(r => r.Value).Order());
        }

        using var maps = new IteratorProgram(obj.Programs["Maps"]).Attach();
        var text = maps.ReadAllText();
        Assert.Contains("map ", text);
        Assert.Contains("(struct bpf_map)", text);
    }

    // ------------------------------------------------------------ syscall

    [KernelFact(ProgType = BpfProgType.Syscall)]
    public void A_syscall_program_gets_and_gives_back_its_context_and_may_call_bpf()
    {
        using var obj = BpfObject.Load(ObjectOf("Syscalls"));
        var add = new SyscallProgram(obj.Programs["Add"]);

        var context = new SyscallSum { Left = 40, Right = 2, Cleared = 99 };
        Assert.Equal(7, add.Run(ref context));
        Assert.Equal((42ul, 1u, 0u), (context.Sum, context.Marked, context.Cleared));
        Assert.True(context.MapFd > 0, $"the program's map: {context.MapFd}");
        try
        {
            Assert.Contains("map_type:\t2\n", File.ReadAllText($"/proc/self/fdinfo/{context.MapFd}"));
        }
        finally
        {
            close(context.MapFd);
        }

        Assert.Equal(3, new SyscallProgram(obj.Programs["Nothing"]).Run());
        Assert.Equal(-2, new SyscallProgram(obj.Programs["Refuses"]).Run()); // signed, as the program returned it
        Assert.Equal(EINVAL, Assert.Throws<BpfException>(() => add.Run()).Errno); // no context for a program that uses one
    }

    // ------------------------------------------------------------ perf_event

    [KernelTheory(ProgType = BpfProgType.PerfEvent)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void A_perf_event_program_samples_the_cpu_clock_on_every_cpu(PerfEventAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(ObjectOf("ClockSamples"), ForWatchedThread());
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        using var attachment = new PerfEventProgram(obj.Programs["Sample"]).Attach(PerfEventOptions.CpuClock(2000), mechanism);
        Assert.Equal(Environment.ProcessorCount, attachment.EventCount);
        // A link for each CPU: no one link holds the attachment.
        if (attachment.EventCount > 1)
            Assert.Throws<InvalidOperationException>(() => attachment.Pin(Pin()));
        Assert.NotEqual(PerfEventAttachMechanism.Auto, attachment.Mechanism);

        var spun = 0L;
        OnWatchedThread(() =>
        {
            Eventually(() =>
            {
                for (var i = 0; i < 1_000_000; i++)
                    spun += i;
                return seen[0u] >= 3 && seen[4u] != 0;
            }, $"no samples of the watched thread (spun {spun})");
            return 0;
        });
        Assert.NotEqual(0ul, seen[1u]);
        Assert.NotEqual(0ul, seen[2u]);
        Assert.NotEqual(0ul, seen[3u]);
    }

    // ------------------------------------------------------------ struct_ops

    private const int Tcp = 6, TcpCongestion = 13;

    /// <summary>Sends data over a loopback connection that uses the congestion control <paramref name="name"/>.</summary>
    private static void SendWith(string name)
    {
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(1);
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.SetRawSocketOption(Tcp, TcpCongestion, Encoding.ASCII.GetBytes(name));
        client.Connect(listener.LocalEndPoint!);
        using var server = listener.Accept();

        var chosen = new byte[16];
        var length = client.GetRawSocketOption(Tcp, TcpCongestion, chosen);
        Assert.Equal(name, Encoding.ASCII.GetString(chosen, 0, length).TrimEnd('\0'));

        var block = new byte[4096];
        for (var i = 0; i < 64; i++)
        {
            client.Send(block);
            for (var read = 0; read < block.Length;)
                read += server.Receive(block);
        }
    }

    /// <summary>Whether a socket can choose the congestion control: that it is registered.</summary>
    private static bool CanChoose(string name)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            socket.SetRawSocketOption(Tcp, TcpCongestion, Encoding.ASCII.GetBytes(name));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    [KernelFact(ProgType = BpfProgType.StructOps)]
    public void A_congestion_control_is_registered_used_and_unregistered()
    {
        using var obj = BpfObject.Load(ObjectOf("CongestionControl"));
        var control = Assert.Single(obj.StructOps).Value;
        Assert.Equal(("Nbpf", "tcp_congestion_ops", false), (control.Name, control.Structure, control.RequiresLink));
        var calls = obj.Maps["calls"].AsTyped<uint, ulong>();
        // The struct the kernel keeps such a link in. (BPF_LINK_TYPE_STRUCT_OPS is listed before there is one: 6.1 has it.)
        var links = KernelReleaseGate.Has("6.4", KernelAnswers.HasStruct("bpf_struct_ops_link"));

        using (var registered = control.Attach())
        {
            Assert.Equal(links ? StructOpsAttachMechanism.Link : StructOpsAttachMechanism.Map, registered.Mechanism);
            SendWith("nbpf_test");
            Assert.True(calls[0u] >= 1, "init did not run");
            Assert.True(calls[1u] >= 1, "cong_avoid did not run");
            Assert.Equal(EEXIST, Assert.Throws<BpfException>(() => control.Attach()).Errno);
        }

        Eventually(() => !CanChoose("nbpf_test"), "the congestion control is still registered");

        // The map alone registers on every kernel with struct_ops; a link only where there are links.
        using (var byMap = control.Attach(StructOpsAttachMechanism.Map))
        {
            Assert.Equal((StructOpsAttachMechanism.Map, false), (byMap.Mechanism, byMap.DetachesOnProcessExit));
            Assert.True(CanChoose("nbpf_test"));
        }

        Eventually(() => !CanChoose("nbpf_test"), "the congestion control is still registered");
        if (!links)
            Assert.Equal("6.4", Assert.Throws<BpfFeatureUnsupportedException>(() => control.Attach(StructOpsAttachMechanism.Link)).MinimumKernel);
    }

    // ------------------------------------------------------------ pinned

    private static string Pin() => Path.Combine(BpfFs.DefaultPath, $"nbpf-test-{Guid.NewGuid():N}");

    [KernelFact(ProgType = BpfProgType.Tracing, Pinning = true)]
    public void A_pinned_iterator_is_read_like_a_file()
    {
        using var obj = BpfObject.Load(ObjectOf("TaskIterator"));
        var pin = Pin();
        try
        {
            using (var iterator = new IteratorProgram(obj.Programs["Tasks"]).Attach())
            {
                iterator.Pin(pin);
                Assert.False(iterator.DetachesOnProcessExit);
            }

            Assert.Contains("\nend ", File.ReadAllText(pin));
        }
        finally
        {
            File.Delete(pin);
        }
    }

    [KernelFact(ProgType = BpfProgType.StructOps, MinKernel = "6.4", Pinning = true)]
    public void A_pinned_struct_ops_link_keeps_the_implementation_registered()
    {
        using var obj = BpfObject.Load(ObjectOf("CongestionControl"));
        var pin = Pin();
        try
        {
            using (var registered = Assert.Single(obj.StructOps).Value.Attach())
            {
                Assert.Throws<InvalidOperationException>(() => registered.Update(obj.Programs.Values.First()));
                registered.Pin(pin);
                Assert.False(registered.DetachesOnProcessExit);
            }

            Assert.True(CanChoose("nbpf_test"));
            BpfFs.Unpin(pin);
            Eventually(() => !CanChoose("nbpf_test"), "the congestion control is still registered");
        }
        finally
        {
            File.Delete(pin);
        }
    }

    [KernelFact(ProgType = BpfProgType.StructOps, MinKernel = "6.12", SchedExt = true)]
    public void A_sched_ext_scheduler_runs_the_tasks_that_ask_for_it_until_detached()
    {
        using var obj = BpfObject.Load(ObjectOf("PartialScheduler"));
        var calls = obj.Maps["calls"].AsTyped<uint, ulong>();
        const int SchedNormal = 0, SchedExt = 7;

        using (var registered = obj.StructOps["Scheduler"].Attach())
        {
            Eventually(() => File.ReadAllText("/sys/kernel/sched_ext/state").Trim() == "enabled", "the scheduler was not enabled");
            Assert.Equal("nbpf_partial", File.ReadAllText("/sys/kernel/sched_ext/root/ops").Trim());
            Assert.Equal(1ul, calls[0u]);

            Exception? failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    Assert.Equal(0, sched_setscheduler(0, SchedExt, 0));
                    for (var i = 0; i < 20; i++)
                        Thread.Sleep(1); // each wake starts it running again
                    sched_setscheduler(0, SchedNormal, 0);
                }
                catch (Exception e)
                {
                    failed = e;
                }
            });
            thread.Start();
            thread.Join();
            Assert.Null(failed);
            Assert.True(calls[1u] >= 1, "the thread of the SCHED_EXT class was not seen running");
        }

        Eventually(() => File.ReadAllText("/sys/kernel/sched_ext/state").Trim() == "disabled", "the scheduler is still enabled");
    }
}
