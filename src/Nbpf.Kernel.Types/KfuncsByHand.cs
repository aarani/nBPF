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
    [KfuncStub("bpf_stream_vprintk", "0,t1,V2,z")]
    public static int BpfStreamVprintk(int streamId, string format) => throw KernelOnly.Exception();

    /// <inheritdoc cref="BpfStreamVprintk(int, string)"/>
    [KfuncStub("bpf_stream_vprintk", "0,t1,V2,z")]
    public static int BpfStreamVprintk(int streamId, string format, long a) => throw KernelOnly.Exception();

    /// <inheritdoc cref="BpfStreamVprintk(int, string)"/>
    [KfuncStub("bpf_stream_vprintk", "0,t1,V2,z")]
    public static int BpfStreamVprintk(int streamId, string format, long a, long b) => throw KernelOnly.Exception();

    /// <inheritdoc cref="BpfStreamVprintk(int, string)"/>
    [KfuncStub("bpf_stream_vprintk", "0,t1,V2,z")]
    public static int BpfStreamVprintk(int streamId, string format, long a, long b, long c) => throw KernelOnly.Exception();

    // ---- kprobe and uprobe sessions: the two runs of one call, on entry and on return

    /// <summary>Whether the session program is running on return from the function, rather than on entry to it (<c>bpf_session_is_return</c>, Linux 6.12).</summary>
    [KfuncStub("bpf_session_is_return", "0")]
    public static bool BpfSessionIsReturn(KprobeContext ctx) => throw KernelOnly.Exception();

    /// <summary>Eight bytes the entry run of a session writes and its return run reads (<c>bpf_session_cookie</c>, Linux 6.12); never null, though it is checked like a map value.</summary>
    [KfuncStub("bpf_session_cookie", "0")]
    public static MapValue<ulong> BpfSessionCookie(scoped KprobeContext ctx) => throw KernelOnly.Exception();

    // ---- sched_ext's messages, C's scx_bpf_error, scx_bpf_dump and scx_bpf_exit: a literal format and its arguments

    /// <summary>Ejects the scheduler with a message, for a state it cannot go on from (<c>scx_bpf_error_bstr</c>). The format is a literal, as for <c>bpf_printk</c>.</summary>
    [KfuncStub("scx_bpf_error_bstr", "w0,V1,z")]
    public static void ScxBpfError(string format) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfError(string)"/>
    [KfuncStub("scx_bpf_error_bstr", "w0,V1,z")]
    public static void ScxBpfError(string format, long a) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfError(string)"/>
    [KfuncStub("scx_bpf_error_bstr", "w0,V1,z")]
    public static void ScxBpfError(string format, long a, long b) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfError(string)"/>
    [KfuncStub("scx_bpf_error_bstr", "w0,V1,z")]
    public static void ScxBpfError(string format, long a, long b, long c) => throw KernelOnly.Exception();

    /// <summary>Adds a line to the dump the kernel takes of a failing scheduler, from its <c>dump</c> operations (<c>scx_bpf_dump_bstr</c>). The format is a literal, as for <c>bpf_printk</c>.</summary>
    [KfuncStub("scx_bpf_dump_bstr", "w0,V1,z")]
    public static void ScxBpfDump(string format) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfDump(string)"/>
    [KfuncStub("scx_bpf_dump_bstr", "w0,V1,z")]
    public static void ScxBpfDump(string format, long a) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfDump(string)"/>
    [KfuncStub("scx_bpf_dump_bstr", "w0,V1,z")]
    public static void ScxBpfDump(string format, long a, long b) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfDump(string)"/>
    [KfuncStub("scx_bpf_dump_bstr", "w0,V1,z")]
    public static void ScxBpfDump(string format, long a, long b, long c) => throw KernelOnly.Exception();

    /// <summary>Ejects the scheduler with a code of its own and a message (<c>scx_bpf_exit_bstr</c>). The format is a literal, as for <c>bpf_printk</c>.</summary>
    [KfuncStub("scx_bpf_exit_bstr", "0,w1,V2,z")]
    public static void ScxBpfExit(long exitCode, string format) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfExit(long, string)"/>
    [KfuncStub("scx_bpf_exit_bstr", "0,w1,V2,z")]
    public static void ScxBpfExit(long exitCode, string format, long a) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfExit(long, string)"/>
    [KfuncStub("scx_bpf_exit_bstr", "0,w1,V2,z")]
    public static void ScxBpfExit(long exitCode, string format, long a, long b) => throw KernelOnly.Exception();

    /// <inheritdoc cref="ScxBpfExit(long, string)"/>
    [KfuncStub("scx_bpf_exit_bstr", "0,w1,V2,z")]
    public static void ScxBpfExit(long exitCode, string format, long a, long b, long c) => throw KernelOnly.Exception();

    // ---- allocated objects (the verifier tracks each: it has to be dropped, or put in a list, a tree or a kptr)

    /// <summary>A new object of <typeparamref name="T"/>, or null when there is no memory (<c>bpf_obj_new</c>, Linux 6.2). Its fields start at zero.</summary>
    [KfuncStub("bpf_obj_new_impl", "l0,#0")]
    public static MapValue<T> BpfObjNew<T>() where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Frees an object the program owns (<c>bpf_obj_drop</c>).</summary>
    [KfuncStub("bpf_obj_drop_impl", "0,#0")]
    public static void BpfObjDrop<T>(MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>A new per-CPU object of <typeparamref name="T"/>, or null (<c>bpf_percpu_obj_new</c>, Linux 6.6).</summary>
    [KfuncStub("bpf_percpu_obj_new_impl", "l0,#0")]
    public static PercpuPtr<T> BpfPercpuObjNew<T>() where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Frees a per-CPU object (<c>bpf_percpu_obj_drop</c>).</summary>
    [KfuncStub("bpf_percpu_obj_drop_impl", "0,#0")]
    public static void BpfPercpuObjDrop<T>(PercpuPtr<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>One more reference to an object with a <see cref="BpfRefcount"/> field (<c>bpf_refcount_acquire</c>, Linux 6.4).</summary>
    [KfuncStub("bpf_refcount_acquire_impl", "0,#0")]
    public static MapValue<T> BpfRefcountAcquire<T>(MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    // ---- linked lists (hold the spin lock of the value the head is in)

    /// <summary>Puts an object at the front of the list, which takes it (<c>bpf_list_push_front</c>, Linux 6.2). 0, or an error when it is in one already.</summary>
    [KfuncStub("bpf_list_push_front_impl", "0,N1,#0,#0", Node = "bpf_list_node")]
    public static int BpfListPushFront<T>(ref BpfListHead<T> head, MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Puts an object at the back of the list, which takes it (<c>bpf_list_push_back</c>).</summary>
    [KfuncStub("bpf_list_push_back_impl", "0,N1,#0,#0", Node = "bpf_list_node")]
    public static int BpfListPushBack<T>(ref BpfListHead<T> head, MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Takes the first object out of the list, which the program then owns; null when the list is empty (<c>bpf_list_pop_front</c>).</summary>
    [KfuncStub("bpf_list_pop_front", "0", Node = "bpf_list_node")]
    public static MapValue<T> BpfListPopFront<T>(scoped ref BpfListHead<T> head) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Takes the last object out of the list; null when it is empty (<c>bpf_list_pop_back</c>).</summary>
    [KfuncStub("bpf_list_pop_back", "0", Node = "bpf_list_node")]
    public static MapValue<T> BpfListPopBack<T>(scoped ref BpfListHead<T> head) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The first object of the list, to read while the lock is held; it stays in the list (<c>bpf_list_front</c>, Linux 6.16).</summary>
    [KfuncStub("bpf_list_front", "0", Node = "bpf_list_node")]
    public static MapValue<T> BpfListFront<T>(scoped ref BpfListHead<T> head) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The last object of the list, which stays in it (<c>bpf_list_back</c>, Linux 6.16).</summary>
    [KfuncStub("bpf_list_back", "0", Node = "bpf_list_node")]
    public static MapValue<T> BpfListBack<T>(scoped ref BpfListHead<T> head) where T : unmanaged => throw KernelOnly.Exception();

    // ---- red-black trees (hold the spin lock of the value the root is in)

    /// <summary>Puts an object in the tree, which takes it, ordered by <paramref name="less"/> (<c>bpf_rbtree_add</c>, Linux 6.3).</summary>
    [KfuncStub("bpf_rbtree_add_impl", "0,N1,2,#0,#0", Node = "bpf_rb_node")]
    public static int BpfRbtreeAdd<T>(ref BpfRbRoot<T> root, MapValue<T> obj, RbLess<T> less) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The least object in the tree, which stays in it; null when the tree is empty (<c>bpf_rbtree_first</c>).</summary>
    [KfuncStub("bpf_rbtree_first", "0", Node = "bpf_rb_node")]
    public static MapValue<T> BpfRbtreeFirst<T>(scoped ref BpfRbRoot<T> root) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The object at the root of the tree (<c>bpf_rbtree_root</c>, Linux 6.16).</summary>
    [KfuncStub("bpf_rbtree_root", "0", Node = "bpf_rb_node")]
    public static MapValue<T> BpfRbtreeRoot<T>(scoped ref BpfRbRoot<T> root) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The object below <paramref name="obj"/> on the left (<c>bpf_rbtree_left</c>, Linux 6.16).</summary>
    [KfuncStub("bpf_rbtree_left", "0,N1", Node = "bpf_rb_node")]
    public static MapValue<T> BpfRbtreeLeft<T>(scoped ref BpfRbRoot<T> root, scoped MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>The object below <paramref name="obj"/> on the right (<c>bpf_rbtree_right</c>, Linux 6.16).</summary>
    [KfuncStub("bpf_rbtree_right", "0,N1", Node = "bpf_rb_node")]
    public static MapValue<T> BpfRbtreeRight<T>(scoped ref BpfRbRoot<T> root, scoped MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>Takes <paramref name="obj"/> out of the tree, which the program then owns; null when it is not in it (<c>bpf_rbtree_remove</c>).</summary>
    [KfuncStub("bpf_rbtree_remove", "0,N1", Node = "bpf_rb_node")]
    public static MapValue<T> BpfRbtreeRemove<T>(scoped ref BpfRbRoot<T> root, MapValue<T> obj) where T : unmanaged => throw KernelOnly.Exception();
}
