using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The M10 tracer bullet: the first program that reads kernel memory. Each sys_enter_getpgid in the host's own
/// process stores the running thread's <c>task_struct.pid</c> and <c>tgid</c> in a map. The offsets of those two
/// fields differ between kernels (2264 and 2268 on Ubuntu's 5.4, 2464 and 2468 on its 6.8), so the same object
/// is only right where the loader's CO-RE relocation has corrected them. The host sets <c>TargetTgid</c> (a
/// .rodata value) to its own process id, so no other process's getpgid is counted.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TaskPid
{
    static readonly int TargetTgid = 0;
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int Run(TracepointContext ctx)
    {
        var task = Bpf.CurrentTask();
        if (task.Tgid != TargetTgid)
            return 0;

        var pid = seen.Lookup(0);
        if (!pid.IsNull)
            pid.Value = (ulong)task.Pid;

        var tgid = seen.Lookup(1);
        if (!tgid.IsNull)
            tgid.Value = (ulong)task.Tgid;

        return 0;
    }
}
