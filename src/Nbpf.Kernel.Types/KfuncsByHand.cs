namespace Nbpf.Kernel;

/// <summary>The kfuncs whose signatures say less than what they take: casts, a callback, or a list of values.</summary>
public static partial class Kfuncs
{
    /// <summary>What a tc program's context is inside the kernel (<c>bpf_cast_to_kern_ctx</c>): its <c>sk_buff</c>.</summary>
    [KfuncStub("bpf_cast_to_kern_ctx", "0")]
    public static KPtr<Vmlinux.SkBuff> BpfCastToKernCtx(SkBuffContext ctx) => throw KernelOnly.Exception();

    /// <summary>What an XDP program's context is inside the kernel (<c>bpf_cast_to_kern_ctx</c>): its <c>xdp_buff</c>.</summary>
    [KfuncStub("bpf_cast_to_kern_ctx", "0")]
    public static KPtr<Vmlinux.XdpBuff> BpfCastToKernCtx(XdpContext ctx) => throw KernelOnly.Exception();

    /// <summary>The structure at <paramref name="address"/> in the kernel, to read (<c>bpf_rdonly_cast</c>).</summary>
    [KfuncStub("bpf_rdonly_cast", "0,i0")]
    public static KPtr<T> BpfRdonlyCast<T>(ulong address) where T : struct => throw KernelOnly.Exception();

    /// <summary>What <paramref name="wq"/>, a work queue item in a map value set up with <c>BpfWqInit</c>, runs (<c>bpf_wq_set_callback</c>).</summary>
    [KfuncStub("bpf_wq_set_callback", "0,1,2")]
    public static int BpfWqSetCallback<TKey, TValue>(ref BpfWq wq, TimerCallback<TKey, TValue> callback, uint flags) where TKey : unmanaged where TValue : unmanaged =>
        throw KernelOnly.Exception();

    /// <summary>Runs <paramref name="callback"/> in <paramref name="task"/> as it returns to user space (<c>bpf_task_work_schedule_resume</c>).</summary>
    [KfuncStub("bpf_task_work_schedule_resume", "0,1,2,3")]
    public static int BpfTaskWorkScheduleResume<TMap, TKey, TValue>(KPtr<Vmlinux.TaskStruct> task, ref BpfTaskWork work, TMap map, TimerCallback<TKey, TValue> callback)
        where TMap : class where TKey : unmanaged where TValue : unmanaged => throw KernelOnly.Exception();

    /// <summary>Like <see cref="BpfTaskWorkScheduleResume{TMap,TKey,TValue}"/>, waking the task with a signal (<c>bpf_task_work_schedule_signal</c>).</summary>
    [KfuncStub("bpf_task_work_schedule_signal", "0,1,2,3")]
    public static int BpfTaskWorkScheduleSignal<TMap, TKey, TValue>(KPtr<Vmlinux.TaskStruct> task, ref BpfTaskWork work, TMap map, TimerCallback<TKey, TValue> callback)
        where TMap : class where TKey : unmanaged where TValue : unmanaged => throw KernelOnly.Exception();

    /// <summary>A line in the program's standard output or error stream (1 or 2), which <c>bpftool prog tracelog</c> reads (<c>bpf_stream_vprintk</c>).</summary>
    [KfuncStub("bpf_stream_vprintk", "0,t1,v2,z")]
    public static int BpfStreamVprintk(int streamId, string format) => throw KernelOnly.Exception();

    /// <inheritdoc cref="BpfStreamVprintk(int, string)"/>
    [KfuncStub("bpf_stream_vprintk", "0,t1,v2,z")]
    public static int BpfStreamVprintk(int streamId, string format, long a) => throw KernelOnly.Exception();

    /// <inheritdoc cref="BpfStreamVprintk(int, string)"/>
    [KfuncStub("bpf_stream_vprintk", "0,t1,v2,z")]
    public static int BpfStreamVprintk(int streamId, string format, long a, long b) => throw KernelOnly.Exception();

    /// <inheritdoc cref="BpfStreamVprintk(int, string)"/>
    [KfuncStub("bpf_stream_vprintk", "0,t1,v2,z")]
    public static int BpfStreamVprintk(int streamId, string format, long a, long b, long c) => throw KernelOnly.Exception();
}
