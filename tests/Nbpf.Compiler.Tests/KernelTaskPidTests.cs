using System.Runtime.InteropServices;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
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

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void The_fields_read_through_the_task_agree_with_the_kernels_own_pid_and_tgid()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TaskPid"));
        Assert.Equal("tracepoint/syscalls/sys_enter_getpgid", obj.Programs["Run"].SectionName);
        using var attachment = obj.Programs["Run"].AttachTracepoint();

        const int Calls = 5;
        for (var i = 0; i < Calls; i++)
            getpgid(0);

        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var calls = counts[0u];
        var agreed = counts[1u];
        var led = counts[2u];
        var weighed = counts[3u];

        // Any process's call counts, so there may be more than ours; every one of them has to agree.
        Assert.True(calls >= Calls, $"expected at least {Calls} calls, saw {calls}");
        Assert.Equal(calls, agreed);

        // A pointer followed (task.GroupLeader) and a field read through it: the leader of a thread group has the group's id as its pid.
        Assert.Equal(calls, led);

        // Two embedded structures in a row (task.Se.Load): their addresses are only arithmetic, relocated, and the weight is read at the end.
        // A normal thread and its group's leader weigh the same, and a wrong address would not read the same non-zero value twice.
        Assert.Equal(calls, weighed);
    }
}
