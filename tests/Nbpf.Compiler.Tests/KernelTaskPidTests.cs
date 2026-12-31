using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// M10's tracer bullet on a real kernel. <c>TaskPid</c> is compiled once, with the field offsets of one kernel
/// (Ubuntu 6.8's), and has to read <c>task_struct.pid</c> and <c>tgid</c> correctly on whichever kernel runs it: the
/// loader's CO-RE relocation is what makes the same object right on 5.15 and 6.8, where the offsets differ. A wrong
/// offset would read some other field of the task, so the values the test compares with are the evidence.
/// </summary>
public class KernelTaskPidTests
{
    [DllImport("libc")]
    private static extern int getpgid(int pid);

    /// <summary>The first 8 bytes of this thread's comm, as a little-endian number: what the program reads through <c>task.Comm(i)</c>.</summary>
    private static long ThreadComm()
    {
        var bytes = File.ReadAllBytes("/proc/thread-self/comm");
        var name = bytes.TakeWhile(b => b != (byte)'\n').Take(8).ToArray();
        var word = new byte[8];
        name.CopyTo(word, 0);
        return BitConverter.ToInt64(word);
    }

    /// <summary>Whether the running kernel has a member of <c>task_struct</c> (<c>vtime</c> needs virtual CPU accounting; <c>user_dumpable</c> is newer than 5.15).</summary>
    private static bool KernelHasTaskMember(string member) =>
        KernelBtf.TryLoadVmlinux(out var btf)
        && btf.Types.OfType<IBtfStruct>().Any(t => t.Name == "task_struct" && t.Members.Any(m => m.Name == member));

    [DllImport("libc")]
    private static extern int sched_setscheduler(int pid, int policy, ref int param);

    private const int SchedOther = 0, SchedResetOnFork = 0x40000000;

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void The_fields_read_through_the_task_agree_with_the_kernels_own_pid_and_tgid()
    {
        var hasVtime = KernelHasTaskMember("vtime");
        // A bit-field that is set on a live thread: SCHED_RESET_ON_FORK is a flag this thread can put on itself, and it is task.SchedResetOnFork.
        var priority = 0;
        Assert.Equal(0, sched_setscheduler(0, SchedOther | SchedResetOnFork, ref priority));
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("TaskPid"),
            new BpfLoadOptions
            {
                Constants = new Dictionary<string, long>
                {
                    ["EnumCheck"] = hasVtime ? 1 : 0,
                    ["ExpectedComm"] = ThreadComm(),
                },
            });
        Assert.Equal("tracepoint/syscalls/sys_enter_getpgid", obj.Programs["Run"].SectionName);
        using var attachment = obj.Programs["Run"].AttachTracepoint();

        const int Calls = 5;
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var program = obj.Programs["Run"];
        ProbeRuns.Count(
            () =>
            {
                for (var i = 0; i < Calls; i++)
                    getpgid(0);
            },
            ProbeCount.AtLeast(program, "calls", () => counts[0u], Calls),
            ProbeCount.AtLeast(program, "calls from a thread named like this one", () => counts[5u], Calls),
            ProbeCount.AtLeast(program, "reads of sched_reset_on_fork == 1", () => counts[7u], Calls),
            ProbeCount.AtLeast(program, "calls with a mapped mm", () => counts[8u], Calls));

        var calls = counts[0u];
        var agreed = counts[1u];
        var led = counts[2u];
        var weighed = counts[3u];
        var inEnumRange = counts[4u];
        var named = counts[5u];
        var kinds = counts[6u];
        var resetOnFork = counts[7u];
        var mapped = counts[8u];

        // Any process's call counts, so there may be more than ours; every one of them has to agree.
        Assert.True(calls >= Calls, $"expected at least {Calls} calls, saw {calls}");
        Assert.Equal(calls, agreed);

        // A pointer followed (task.GroupLeader) and a field read through it: the leader of a thread group has the group's id as its pid.
        Assert.Equal(calls, led);

        // Two embedded structures in a row (task.Se.Load): their addresses are only arithmetic, relocated, and the weight is read at the end.
        // A normal thread and its group's leader weigh the same, and a wrong address would not read the same non-zero value twice.
        Assert.Equal(calls, weighed);

        // Fields of a structure in another package (Nbpf.Kernel.Types.Mm), reached through a pointer in the core: a live process has mappings.
        Assert.True(mapped >= Calls, $"expected at least {Calls} calls with a mapped mm, saw {mapped}");

        // A bit-field that is set: a wrong shift or unit would read 0. Other threads' calls read their own flag, which is clear, so ours are what counts.
        Assert.True(resetOnFork >= Calls, $"expected at least {Calls} reads of sched_reset_on_fork == 1, saw {resetOnFork}");

        // A void pointer, a bit-field and an element of an array of structures, each read through the task.
        Assert.Equal(calls, kinds);

        // An enum field: where the kernel has the member, every value is one of the enum's; where it has not, the check was off and nothing was counted,
        // and the object loaded all the same, so the kernel accepted the enum-typed member in its BTF.
        Assert.Equal(hasVtime ? calls : 0ul, inEnumRange);

        // An array read one element at a time: the first 8 bytes of this thread's comm, which the host read from /proc, are what the program read through the
        // relocated array. Other processes' calls have other names, so this is a lower bound on the calls, and our own five must all be in it.
        Assert.True(named >= Calls, $"expected at least {Calls} calls from a thread named like this one, saw {named}");
    }

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void A_bit_field_object_is_accepted_by_the_kernel_and_reads_nothing_through_a_null_pointer()
    {
        // sk_buff.pkt_type is a 3-bit field the loader has to find in the kernel's own BTF (nested in unions on newer kernels), and the object's local
        // BTF has a struct with the bit-field flag; the kernel has to accept both. The pointer is null, so what the program stores is 0.
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("SkbBits"));
        using var attachment = obj.Programs["Run"].AttachTracepoint();

        getpgid(0);

        Assert.Equal(0ul, obj.Maps["seen"].AsTyped<uint, ulong>()[0u]);
    }
}
