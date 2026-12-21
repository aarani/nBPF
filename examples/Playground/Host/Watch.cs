using System.Diagnostics;
using System.Text;
using Nbpf.Core.Native;
using Playground.Kernel;

namespace Playground.Host;

/// <summary>
/// The tracing half: attaches the <c>Sched</c> programs (a tracepoint for exec, a kprobe and a kretprobe for every new process and thread) and the
/// <c>Hypervisor</c> tracepoints, gives the scheduler something to see by starting a few processes, and reports what they saw after
/// a while. Whatever the kernel lacks is skipped with a reason, since a kernel without tracing, or a host that runs no virtual machines,
/// is not an error.
/// </summary>
static class Watch
{
    public static void Run(TimeSpan duration)
    {
        var attachments = new List<IDisposable>();
        using var sched = Skeletons.TryLoad("Sched", () => SchedSkeleton.Load());
        using var kvm = Skeletons.TryLoad("Hypervisor", () => HypervisorSkeleton.Load());

        try
        {
            var schedAttached = false;
            if (sched is not null)
            {
                // Each program is the kind its section says, so Attach() needs no name: the tracepoint, or the function, is in the section.
                var before = attachments.Count;
                Attach(attachments, "Exec (tracepoint sched:sched_process_exec)", () => sched.Exec.Attach());
                Attach(attachments, "CloneEnter (kprobe kernel_clone)", () => sched.CloneEnter.Attach());
                Attach(attachments, "CloneReturn (kretprobe kernel_clone)", () => sched.CloneReturn.Attach());
                schedAttached = attachments.Count > before;
            }

            var kvmAttached = false;
            if (kvm is not null)
            {
                if (!File.Exists("/dev/kvm")) Console.WriteLine("  (no /dev/kvm here: nothing will run a guest, so expect empty counts)");
                var before = attachments.Count;
                Attach(attachments, "Entry (tracepoint kvm:kvm_entry)", () => kvm.Entry.Attach());
                Attach(attachments, "Exit (tracepoint kvm:kvm_exit)", () => kvm.Exit.Attach());
                Attach(attachments, "UserspaceExit (tracepoint kvm:kvm_userspace_exit)", () => kvm.UserspaceExit.Attach());
                kvmAttached = attachments.Count > before; // a kernel without KVM has no such tracepoints
            }

            if (attachments.Count == 0) return;

            var execs = new List<ExecEvent>();
            var clones = new List<CloneEvent>();
            using var stop = new CancellationTokenSource();
            var consumers = new List<Task>();
            if (schedAttached)
            {
                // The ring buffers are typed (BpfRingBuf<ExecEvent>, BpfRingBuf<CloneEvent>), and the skeleton disposes them with the object.
                consumers.Add(Task.Run(() => sched!.Execs.Consume((scoped ref readonly ExecEvent e) => { lock (execs) execs.Add(e); }, stop.Token)));
                consumers.Add(Task.Run(() => sched!.Clones.Consume((scoped ref readonly CloneEvent e) => { lock (clones) clones.Add(e); }, stop.Token)));
            }

            Console.WriteLine($"  watching for {duration.TotalSeconds:0.#} s, starting a few processes meanwhile");
            var until = DateTime.UtcNow + duration;
            while (DateTime.UtcNow < until)
            {
                Process.Start(new ProcessStartInfo("/bin/true") { UseShellExecute = false })?.WaitForExit();
                Thread.Sleep(250);
            }

            stop.Cancel();
            Task.WaitAll(consumers.ToArray());

            if (schedAttached) ReportSched(sched!, execs, clones);
            if (kvmAttached) ReportKvm(kvm!);
        }
        finally
        {
            foreach (var a in attachments) a.Dispose();
        }
    }

    static void Attach(List<IDisposable> attachments, string what, Func<IDisposable> attach)
    {
        try
        {
            attachments.Add(attach());
            Console.WriteLine($"  attached {what}");
        }
        catch (Exception e) when (e is BpfException or IOException or ArgumentException)
        {
            Console.WriteLine($"  {what}: cannot attach ({e.Message.Split('\n')[0]})");
        }
    }

    static void ReportSched(SchedSkeleton sched, List<ExecEvent> execs, List<CloneEvent> clones)
    {
        lock (execs)
        {
            Console.WriteLine($"  exec events: {execs.Count}");
            foreach (var e in execs.Take(5))
                Console.WriteLine($"    pid {e.Pid} (parent {e.Parent}) is now '{Comm(e.Comm)}', {e.Mappings} mappings, at {e.Time / 1_000_000_000.0:0.000} s since boot");
        }

        lock (clones)
        {
            Console.WriteLine($"  clone events (processes and threads): {clones.Count}, {sched.CloneFailures} failed");
            foreach (var e in clones.Take(5))
                Console.WriteLine($"    '{Comm(e.Comm)}' ({e.Parent}) cloned {e.Child} in {e.Nanos / 1000.0:0.0} us");
            if (clones.Count > 0)
            {
                var sorted = clones.Select(f => f.Nanos).Order().ToList();
                Console.WriteLine($"    kernel_clone took {sorted[sorted.Count / 2] / 1000.0:0.0} us at the median, {sorted[^1] / 1000.0:0.0} us at worst");
            }
        }

        Console.WriteLine($"  still waiting for their return: {sched.CloneStarted.Enumerate().Count()} clone(s)");
    }

    static void ReportKvm(HypervisorSkeleton kvm)
    {
        var exits = kvm.Exits.Enumerate().ToDictionary(p => p.Key, p => p.Value);

        if (exits.Count == 0) { Console.WriteLine("  kvm: no vCPU left its guest while watching"); return; }

        Console.WriteLine($"  kvm: {"vcpu thread",12} {"exits",9} {"to userspace",13} {"in guest",10}");
        foreach (var (tid, count) in exits.OrderByDescending(p => p.Value).Take(10))
        {
            kvm.UserspaceExits.TryGetValue(tid, out var us);
            Console.WriteLine($"       {tid,12} {count,9} {us,13} {kvm.GuestNanos[tid] / 1e6,7:0.0} ms   ({ThreadName(tid)})");
        }

        var buckets = Enumerable.Range(0, 40).Select(i => (Bucket: i, Count: kvm.RunLength[(uint)i])).Where(b => b.Count > 0).ToList();
        var widest = buckets.Max(b => b.Count);
        Console.WriteLine("  guest run lengths:");
        foreach (var (bucket, count) in buckets)
            Console.WriteLine($"    {Humanize(1UL << bucket),8} .. {new string('#', (int)(count * 40 / widest)),-40} {count}");
    }

    static string Comm(ulong comm) => Encoding.ASCII.GetString(BitConverter.GetBytes(comm)).TrimEnd('\0');

    static string ThreadName(uint tid)
    {
        try { return File.ReadAllText($"/proc/{tid}/comm").Trim(); } catch (IOException) { return "gone"; }
    }

    static string Humanize(ulong nanos) => nanos switch
    {
        < 1_000 => $"{nanos} ns",
        < 1_000_000 => $"{nanos / 1_000} us",
        < 1_000_000_000 => $"{nanos / 1_000_000} ms",
        _ => $"{nanos / 1_000_000_000} s",
    };
}
