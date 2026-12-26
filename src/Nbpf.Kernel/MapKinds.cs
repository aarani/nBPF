namespace Nbpf.Kernel;

// The maps that are not tables of keys and values. Each is declared as a static field of a [BpfObject] class, like ArrayMap; the bodies are stubs for the compiler.

/// <summary>
/// A perf event array (<c>BPF_MAP_TYPE_PERF_EVENT_ARRAY</c>): one entry per CPU. Programs send records to the host through it (<see cref="Output{TContext,T}"/>,
/// read with <c>BpfObjectMap.AsPerfBuffer&lt;T&gt;()</c>), or read the hardware and software counters the host put in it (<see cref="Read"/>,
/// <c>BpfObjectMap.AsPerfEventArray()</c>). <c>[MaxEntries]</c> may be left out: the loader gives it an entry for each possible CPU.
/// <see cref="RingBuffer"/> is the better way to send events on Linux 5.8 and later.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_PERF_EVENT_ARRAY/"/>
public sealed class PerfEventArray
{
    private PerfEventArray() { }

    /// <summary>
    /// Sends <paramref name="data"/> to the buffer of a CPU, by default the running one (<c>bpf_perf_event_output</c>). <paramref name="ctx"/> is the program's
    /// context. In XDP and tc programs, the bits of <see cref="PerfEventFlags.CtxlenMask"/> ask for that many bytes of the packet after the record. The result is
    /// negative when the record was not taken.
    /// </summary>
    [HelperStub("perf_event_output", "1,0,3,2,s2")]
    public long Output<TContext, T>(TContext ctx, in T data, PerfEventFlags flags = PerfEventFlags.CurrentCpu)
        where TContext : allows ref struct where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>
    /// <see cref="Output{TContext,T}"/> from a tracing program that has a <c>struct sk_buff</c> (<c>bpf_skb_output</c>, Linux 5.5): the bytes of
    /// <see cref="PerfEventFlags.CtxlenMask"/> come from that packet.
    /// </summary>
    [HelperStub("skb_output", "1,0,3,2,s2")]
    public long SkbOutput<TSkb, T>(KPtr<TSkb> skb, in T data, PerfEventFlags flags = PerfEventFlags.CurrentCpu)
        where TSkb : struct where T : unmanaged => throw KernelOnly.Exception();

    /// <summary><see cref="SkbOutput{TSkb,T}"/> for a tracing program that has a <c>struct xdp_buff</c> (<c>bpf_xdp_output</c>, Linux 5.6).</summary>
    [HelperStub("xdp_output", "1,0,3,2,s2")]
    public long XdpOutput<TXdp, T>(KPtr<TXdp> xdp, in T data, PerfEventFlags flags = PerfEventFlags.CurrentCpu)
        where TXdp : struct where T : unmanaged => throw KernelOnly.Exception();

    /// <summary>
    /// The count of the counter the host put at <paramref name="index"/>, by default the running CPU's (<c>bpf_perf_event_read</c>). The counter has to belong to the
    /// running CPU. A value in the last 4095 of the range is a negative error; <see cref="ReadValue"/> tells the two apart.
    /// </summary>
    [HelperStub("perf_event_read", "0,1")]
    public ulong Read(PerfEventFlags index = PerfEventFlags.CurrentCpu) => throw KernelOnly.Exception();

    /// <summary>The count and the times of the counter at <paramref name="index"/> (<c>bpf_perf_event_read_value</c>, Linux 4.15). 0, or a negative error.</summary>
    [HelperStub("perf_event_read_value", "0,1,2,s2")]
    public long ReadValue(PerfEventFlags index, ref BpfPerfEventValue value) => throw KernelOnly.Exception();
}

/// <summary>
/// The stacks programs took (<c>BPF_MAP_TYPE_STACK_TRACE</c>): <see cref="GetStackId{TContext}"/> stores the current stack and returns its id, which a
/// program can count by; the host reads the frames with <c>BpfObjectMap.AsStackTrace()</c>. Declared with the number of different stacks it keeps,
/// <c>[MaxEntries(1024)] static StackTraceMap stacks;</c>, and <c>[StackDepth]</c> for how many frames of each. With <c>[MapFlags(MapCreateFlags.StackBuildId)]</c>
/// user stacks are kept as build ids and offsets in the files.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_STACK_TRACE/"/>
public sealed class StackTraceMap
{
    private StackTraceMap() { }

    /// <summary>
    /// Takes the kernel stack of the running code, or its user stack with <see cref="GetStackFlags.UserStack"/>, and returns its id, or a negative error
    /// (<c>bpf_get_stackid</c>). <paramref name="ctx"/> is the program's context. The bits of <see cref="GetStackFlags.SkipFieldMask"/> leave out that many of
    /// the first frames.
    /// </summary>
    [HelperStub("get_stackid", "1,0,2")]
    public long GetStackId<TContext>(TContext ctx, GetStackFlags flags = 0) where TContext : allows ref struct => throw KernelOnly.Exception();
}

/// <summary>
/// An array of cgroups (<c>BPF_MAP_TYPE_CGROUP_ARRAY</c>), which the host fills with <c>BpfObjectMap.AsCgroupArray()</c> and programs test membership of.
/// Declared like <see cref="ProgramArray"/>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_CGROUP_ARRAY/"/>
public sealed class CgroupArray
{
    private CgroupArray() { }

    /// <summary>1 when the running task is in the cgroup at <paramref name="index"/> or below it, 0 when not, negative for an empty entry (<c>bpf_current_task_under_cgroup</c>).</summary>
    [HelperStub("current_task_under_cgroup", "0,1")]
    public long CurrentTaskUnderCgroup(uint index) => throw KernelOnly.Exception();

    /// <summary>1 when the packet's socket is in the cgroup at <paramref name="index"/> or below it, 0 when not, negative for an error (<c>bpf_skb_under_cgroup</c>).</summary>
    [HelperStub("skb_under_cgroup", "1,0,2")]
    public long SkbUnderCgroup(SkBuffContext skb, uint index) => throw KernelOnly.Exception();
}

/// <summary>
/// A device map (<c>BPF_MAP_TYPE_DEVMAP</c>): the interfaces an XDP program can send frames to, by index, which the host fills with
/// <c>BpfObjectMap.AsDevMap()</c>. The value is an interface index (<c>DevMap&lt;uint&gt;</c>), or <see cref="BpfDevmapVal"/> to also run an
/// <c>[XdpDevMap]</c> program on each frame before it goes out (Linux 5.8).
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_DEVMAP/"/>
public sealed class DevMap<TValue> where TValue : unmanaged
{
    private DevMap() { }

    /// <summary>
    /// What an XDP program returns to send the frame out of the interface at <paramref name="key"/> (<c>bpf_redirect_map</c>). When there is none, the result is the
    /// low two bits of <paramref name="flags"/> (an <see cref="XdpAction"/>, by default <see cref="XdpAction.Aborted"/>). <see cref="RedirectFlags.Broadcast"/>
    /// (Linux 5.14) sends a copy to every entry.
    /// </summary>
    [HelperStub("redirect_map", "0,1,2")]
    public XdpAction Redirect(uint key, RedirectFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>The entry at <paramref name="key"/>, to read.</summary>
    public MapValue<TValue> Lookup(uint key) => throw KernelOnly.Exception();
}

/// <summary>A <see cref="DevMap{TValue}"/> with any 32-bit keys, such as interface indexes (<c>BPF_MAP_TYPE_DEVMAP_HASH</c>, Linux 5.4).</summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_DEVMAP_HASH/"/>
public sealed class DevMapHash<TValue> where TValue : unmanaged
{
    private DevMapHash() { }

    /// <summary>See <see cref="DevMap{TValue}.Redirect"/>.</summary>
    [HelperStub("redirect_map", "0,1,2")]
    public XdpAction Redirect(uint key, RedirectFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>The entry at <paramref name="key"/>, to read.</summary>
    public MapValue<TValue> Lookup(uint key) => throw KernelOnly.Exception();
}

/// <summary>
/// A CPU map (<c>BPF_MAP_TYPE_CPUMAP</c>): the CPUs an XDP program can hand frames to, by CPU number, which the host fills with
/// <c>BpfObjectMap.AsCpuMap()</c>. The value is the length of the CPU's queue (<c>CpuMap&lt;uint&gt;</c>), or <see cref="BpfCpumapVal"/> to also run an
/// <c>[XdpCpuMap]</c> program on each frame on that CPU (Linux 5.9).
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_CPUMAP/"/>
public sealed class CpuMap<TValue> where TValue : unmanaged
{
    private CpuMap() { }

    /// <summary>What an XDP program returns to hand the frame to CPU <paramref name="key"/>; see <see cref="DevMap{TValue}.Redirect"/>.</summary>
    [HelperStub("redirect_map", "0,1,2")]
    public XdpAction Redirect(uint key, RedirectFlags flags = 0) => throw KernelOnly.Exception();
}

/// <summary>
/// A map of AF_XDP sockets (<c>BPF_MAP_TYPE_XSKMAP</c>), which the host fills with <c>BpfObjectMap.AsXskMap()</c>: an XDP program sends a frame to the socket
/// at a key, usually the receive queue's number.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_XSKMAP/"/>
public sealed class XskMap
{
    private XskMap() { }

    /// <summary>
    /// What an XDP program returns to give the frame to the socket at <paramref name="key"/>; when there is none, the low two bits of <paramref name="flags"/>
    /// (<c>bpf_redirect_map</c>).
    /// </summary>
    [HelperStub("redirect_map", "0,1,2")]
    public XdpAction Redirect(uint key, RedirectFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>The socket at <paramref name="key"/> (Linux 5.3): whether there is one, and its receive queue.</summary>
    public MapValue<BpfXdpSock> Lookup(uint key) => throw KernelOnly.Exception();
}

/// <summary>
/// An array of sockets (<c>BPF_MAP_TYPE_SOCKMAP</c>), which the host fills with <c>BpfObjectMap.AsSockMap&lt;uint&gt;()</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_SOCKMAP/"/>
public sealed class SockMap
{
    private SockMap() { }

    /// <summary>
    /// The socket at <paramref name="key"/> (Linux 5.8), with a reference the program must give back with <c>Bpf.SkRelease</c> on every path; check
    /// <see cref="BpfSocket.IsNull"/> first. <c>Bpf.SkAssign</c> takes it.
    /// </summary>
    public BpfSocket Lookup(uint key) => throw KernelOnly.Exception();

    /// <summary>
    /// Takes the socket at <paramref name="key"/> out of the map. True when there was one. From Linux 7.3 the verifier refuses this in XDP, tc, socket filter
    /// and flow dissector programs, and from 7.4 in iterators on anything but <c>sockmap</c>; the compiler warns (NBPF5005), and refuses it for a target that
    /// new. <c>sockops</c>, <c>sk_lookup</c> and <c>sk_reuseport</c> programs may on every kernel.
    /// </summary>
    public bool Delete(uint key) => throw KernelOnly.Exception();

    /// <summary>
    /// The verdict of an <c>sk_skb</c> program that sends what it was given to the socket at <paramref name="key"/> (<c>bpf_sk_redirect_map</c>): <c>Pass</c>, or <c>Drop</c>
    /// when there is none. With <see cref="RedirectFlags.Ingress"/> it goes to what that socket receives, otherwise to what it sends.
    /// </summary>
    [HelperStub("sk_redirect_map", "1,0,2,3")]
    public SkAction Redirect(SkBuffContext ctx, uint key, RedirectFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>
    /// The same for an <c>sk_msg</c> program (<c>bpf_msg_redirect_map</c>): the message goes to the socket at <paramref name="key"/>. <c>Pass</c>, or <c>Drop</c> when
    /// there is none.
    /// </summary>
    [HelperStub("msg_redirect_map", "1,0,2,3")]
    public SkAction Redirect(SkMsgContext ctx, uint key, RedirectFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>Puts the socket of a <c>sockops</c> program's connection into the map at <paramref name="key"/> (<c>bpf_sock_map_update</c>): 0, or a negative errno.</summary>
    [HelperStub("sock_map_update", "1,0,2,3")]
    public long Update(SockOpsContext ctx, in uint key, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();
}

/// <summary>A hash map of sockets (<c>BPF_MAP_TYPE_SOCKHASH</c>): <see cref="SockMap"/> with keys of any type.</summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_SOCKHASH/"/>
public sealed class SockHash<TKey> where TKey : unmanaged
{
    private SockHash() { }

    /// <summary>See <see cref="SockMap.Lookup"/>.</summary>
    public BpfSocket Lookup(scoped in TKey key) => throw KernelOnly.Exception();

    /// <summary>Takes the socket at <paramref name="key"/> out of the map. True when there was one. See <see cref="SockMap.Delete(uint)"/> for which programs may.</summary>
    public bool Delete(in TKey key) => throw KernelOnly.Exception();

    /// <summary>See <see cref="SockMap.Redirect(SkBuffContext, uint, RedirectFlags)"/> (<c>bpf_sk_redirect_hash</c>).</summary>
    [HelperStub("sk_redirect_hash", "1,0,2,3")]
    public SkAction Redirect(SkBuffContext ctx, in TKey key, RedirectFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>See <see cref="SockMap.Redirect(SkMsgContext, uint, RedirectFlags)"/> (<c>bpf_msg_redirect_hash</c>).</summary>
    [HelperStub("msg_redirect_hash", "1,0,2,3")]
    public SkAction Redirect(SkMsgContext ctx, in TKey key, RedirectFlags flags = 0) => throw KernelOnly.Exception();

    /// <summary>See <see cref="SockMap.Update"/> (<c>bpf_sock_hash_update</c>).</summary>
    [HelperStub("sock_hash_update", "1,0,2,3")]
    public long Update(SockOpsContext ctx, in TKey key, MapUpdateFlags flags = MapUpdateFlags.Any) => throw KernelOnly.Exception();
}

/// <summary>
/// An array of the sockets of a <c>SO_REUSEPORT</c> group (<c>BPF_MAP_TYPE_REUSEPORT_SOCKARRAY</c>, Linux 4.19), which a reuseport program chooses the
/// receiving socket from. Declared as <c>[MaxEntries(16)] static ReusePortSockArray workers;</c>; the host puts the sockets in with
/// <c>BpfObjectMap.AsSockMap&lt;uint&gt;()</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_REUSEPORT_SOCKARRAY/"/>
public sealed class ReusePortSockArray
{
    private ReusePortSockArray() { }

    /// <summary>
    /// Has a <c>sk_reuseport</c> program's packet go to the socket at <paramref name="key"/> (<c>bpf_sk_select_reuseport</c>): 0, or a negative errno, in which case
    /// the program may pass it to the kernel's own choice. The socket has to be of the reuseport group the program is attached to.
    /// </summary>
    [HelperStub("sk_select_reuseport", "1,0,2,3")]
    public long Select(SkReuseportContext ctx, in uint key, ulong flags = 0) => throw KernelOnly.Exception();
}

/// <summary>
/// Storage that belongs to sockets (<c>BPF_MAP_TYPE_SK_STORAGE</c>, Linux 5.2): one value for each socket that asked for one, freed with the socket. Declared
/// with no size, <c>static SkStorage&lt;Stats&gt; stats;</c>. The host reads it by file descriptor with <c>BpfObjectMap.AsStorage&lt;T&gt;()</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_SK_STORAGE/"/>
public sealed class SkStorage<TValue> where TValue : unmanaged
{
    private SkStorage() { }

    /// <summary>The socket's value, or a missing one when it has none (<c>bpf_sk_storage_get</c>).</summary>
    [HelperStub("sk_storage_get", "0,1,#0,#0")]
    public MapValue<TValue> Get(scoped BpfSocket sk) => throw KernelOnly.Exception();

    /// <summary>The socket's value, made zeroed when it has none; missing only when it cannot be made.</summary>
    [HelperStub("sk_storage_get", "0,1,#0,#1")]
    public MapValue<TValue> GetOrCreate(scoped BpfSocket sk) => throw KernelOnly.Exception();

    /// <summary>The socket's value, made a copy of <paramref name="initial"/> when it has none.</summary>
    [HelperStub("sk_storage_get", "0,1,2,#1")]
    public MapValue<TValue> GetOrCreate(scoped BpfSocket sk, scoped in TValue initial) => throw KernelOnly.Exception();

    /// <summary>Removes the socket's value: 0, or a negative error (<c>bpf_sk_storage_delete</c>).</summary>
    [HelperStub("sk_storage_delete", "0,1")]
    public long Delete(BpfSocket sk) => throw KernelOnly.Exception();

    /// <summary><see cref="Get(BpfSocket)"/> for a kernel socket pointer (<c>KPtr&lt;Vmlinux.Sock&gt;</c>).</summary>
    [HelperStub("sk_storage_get", "0,1,#0,#0")]
    public MapValue<TValue> Get<TSock>(KPtr<TSock> sk) where TSock : struct => throw KernelOnly.Exception();

    /// <summary><see cref="GetOrCreate(BpfSocket)"/> for a kernel socket pointer.</summary>
    [HelperStub("sk_storage_get", "0,1,#0,#1")]
    public MapValue<TValue> GetOrCreate<TSock>(KPtr<TSock> sk) where TSock : struct => throw KernelOnly.Exception();

    /// <summary><see cref="GetOrCreate(BpfSocket, in TValue)"/> for a kernel socket pointer.</summary>
    [HelperStub("sk_storage_get", "0,1,2,#1")]
    public MapValue<TValue> GetOrCreate<TSock>(KPtr<TSock> sk, scoped in TValue initial) where TSock : struct => throw KernelOnly.Exception();

    /// <summary><see cref="Delete(BpfSocket)"/> for a kernel socket pointer.</summary>
    [HelperStub("sk_storage_delete", "0,1")]
    public long Delete<TSock>(KPtr<TSock> sk) where TSock : struct => throw KernelOnly.Exception();
}

/// <summary>
/// Storage that belongs to inodes (<c>BPF_MAP_TYPE_INODE_STORAGE</c>, Linux 5.10), declared like <see cref="SkStorage{TValue}"/>. The kernel lets LSM programs use it.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_INODE_STORAGE/"/>
public sealed class InodeStorage<TValue> where TValue : unmanaged
{
    private InodeStorage() { }

    /// <summary>The inode's value, or a missing one (<c>bpf_inode_storage_get</c>). The inode is a <c>KPtr&lt;Vmlinux.Inode&gt;</c>.</summary>
    [HelperStub("inode_storage_get", "0,1,#0,#0")]
    public MapValue<TValue> Get<TInode>(KPtr<TInode> inode) where TInode : struct => throw KernelOnly.Exception();

    /// <summary>The inode's value, made zeroed when it has none.</summary>
    [HelperStub("inode_storage_get", "0,1,#0,#1")]
    public MapValue<TValue> GetOrCreate<TInode>(KPtr<TInode> inode) where TInode : struct => throw KernelOnly.Exception();

    /// <summary>The inode's value, made a copy of <paramref name="initial"/> when it has none.</summary>
    [HelperStub("inode_storage_get", "0,1,2,#1")]
    public MapValue<TValue> GetOrCreate<TInode>(KPtr<TInode> inode, scoped in TValue initial) where TInode : struct => throw KernelOnly.Exception();

    /// <summary>Removes the inode's value (<c>bpf_inode_storage_delete</c>).</summary>
    [HelperStub("inode_storage_delete", "0,1")]
    public long Delete<TInode>(KPtr<TInode> inode) where TInode : struct => throw KernelOnly.Exception();
}

/// <summary>
/// Storage that belongs to tasks (<c>BPF_MAP_TYPE_TASK_STORAGE</c>, Linux 5.11 for tracing programs), declared like <see cref="SkStorage{TValue}"/>. The task is a
/// <c>KPtr&lt;Vmlinux.TaskStruct&gt;</c>; the running one is <c>Vmlinux.GetCurrentTaskBtf()</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_TASK_STORAGE/"/>
public sealed class TaskStorage<TValue> where TValue : unmanaged
{
    private TaskStorage() { }

    /// <summary>The task's value, or a missing one (<c>bpf_task_storage_get</c>).</summary>
    [HelperStub("task_storage_get", "0,1,#0,#0")]
    public MapValue<TValue> Get<TTask>(KPtr<TTask> task) where TTask : struct => throw KernelOnly.Exception();

    /// <summary>The task's value, made zeroed when it has none.</summary>
    [HelperStub("task_storage_get", "0,1,#0,#1")]
    public MapValue<TValue> GetOrCreate<TTask>(KPtr<TTask> task) where TTask : struct => throw KernelOnly.Exception();

    /// <summary>The task's value, made a copy of <paramref name="initial"/> when it has none.</summary>
    [HelperStub("task_storage_get", "0,1,2,#1")]
    public MapValue<TValue> GetOrCreate<TTask>(KPtr<TTask> task, scoped in TValue initial) where TTask : struct => throw KernelOnly.Exception();

    /// <summary>Removes the task's value (<c>bpf_task_storage_delete</c>).</summary>
    [HelperStub("task_storage_delete", "0,1")]
    public long Delete<TTask>(KPtr<TTask> task) where TTask : struct => throw KernelOnly.Exception();
}

/// <summary>
/// Storage that belongs to cgroups (<c>BPF_MAP_TYPE_CGRP_STORAGE</c>, Linux 6.2), declared like <see cref="SkStorage{TValue}"/>. The cgroup is a
/// <c>KPtr&lt;Vmlinux.Cgroup&gt;</c>, such as <c>Vmlinux.GetCurrentTaskBtf().Cgroups.DflCgrp</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_CGRP_STORAGE/"/>
public sealed class CgrpStorage<TValue> where TValue : unmanaged
{
    private CgrpStorage() { }

    /// <summary>The cgroup's value, or a missing one (<c>bpf_cgrp_storage_get</c>).</summary>
    [HelperStub("cgrp_storage_get", "0,1,#0,#0")]
    public MapValue<TValue> Get<TCgroup>(KPtr<TCgroup> cgroup) where TCgroup : struct => throw KernelOnly.Exception();

    /// <summary>The cgroup's value, made zeroed when it has none.</summary>
    [HelperStub("cgrp_storage_get", "0,1,#0,#1")]
    public MapValue<TValue> GetOrCreate<TCgroup>(KPtr<TCgroup> cgroup) where TCgroup : struct => throw KernelOnly.Exception();

    /// <summary>The cgroup's value, made a copy of <paramref name="initial"/> when it has none.</summary>
    [HelperStub("cgrp_storage_get", "0,1,2,#1")]
    public MapValue<TValue> GetOrCreate<TCgroup>(KPtr<TCgroup> cgroup, scoped in TValue initial) where TCgroup : struct => throw KernelOnly.Exception();

    /// <summary>Removes the cgroup's value (<c>bpf_cgrp_storage_delete</c>).</summary>
    [HelperStub("cgrp_storage_delete", "0,1")]
    public long Delete<TCgroup>(KPtr<TCgroup> cgroup) where TCgroup : struct => throw KernelOnly.Exception();
}

/// <summary>
/// The legacy cgroup storage (<c>BPF_MAP_TYPE_CGROUP_STORAGE</c>): one value for each cgroup a program is attached to, for programs attached to cgroups.
/// Declared with no size. The host's keys are <see cref="BpfCgroupStorageKey"/>. <see cref="CgrpStorage{TValue}"/> replaces it on Linux 6.2 and later.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_CGROUP_STORAGE/"/>
public sealed class CgroupStorage<TValue> where TValue : unmanaged
{
    private CgroupStorage() { }

    /// <summary>The value of the cgroup the program runs for (<c>bpf_get_local_storage</c>). It always exists.</summary>
    [HelperStub("get_local_storage", "0,#0")]
    public MapValue<TValue> Get() => throw KernelOnly.Exception();
}

/// <summary><see cref="CgroupStorage{TValue}"/> with a copy of the value for each CPU (<c>BPF_MAP_TYPE_PERCPU_CGROUP_STORAGE</c>).</summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_PERCPU_CGROUP_STORAGE/"/>
public sealed class PerCpuCgroupStorage<TValue> where TValue : unmanaged
{
    private PerCpuCgroupStorage() { }

    /// <summary>The running CPU's value of the cgroup the program runs for.</summary>
    [HelperStub("get_local_storage", "0,#0")]
    public MapValue<TValue> Get() => throw KernelOnly.Exception();
}

/// <summary>
/// The result of a lookup in a map of maps: a map, or nothing. Check <see cref="IsNull"/> before <see cref="Map"/>, which has the operations of its type.
/// </summary>
public readonly ref struct InnerMap<TMap> where TMap : class
{
    /// <summary>True when the outer map had no inner map at the key.</summary>
    public bool IsNull => throw KernelOnly.Exception();

    /// <summary>The inner map.</summary>
    public TMap Map => throw KernelOnly.Exception();
}

/// <summary>
/// An array of maps (<c>BPF_MAP_TYPE_ARRAY_OF_MAPS</c>). The inner maps are all of the type and shape of <typeparamref name="TInner"/> (a map type of this
/// namespace), whose size <c>[InnerMaxEntries]</c> gives; the host makes them and puts them in with <c>BpfObjectMap.AsMapOfMaps&lt;uint&gt;()</c>:
/// <c>[MaxEntries(16)] [InnerMaxEntries(1024)] static ArrayOfMaps&lt;HashMap&lt;uint, ulong&gt;&gt; tenants;</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_ARRAY_OF_MAPS/"/>
public sealed class ArrayOfMaps<TInner> where TInner : class
{
    private ArrayOfMaps() { }

    /// <summary>The inner map at <paramref name="index"/>.</summary>
    public InnerMap<TInner> Lookup(uint index) => throw KernelOnly.Exception();
}

/// <summary>A hash map of maps (<c>BPF_MAP_TYPE_HASH_OF_MAPS</c>): <see cref="ArrayOfMaps{TInner}"/> with keys of any type.</summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_HASH_OF_MAPS/"/>
public sealed class HashOfMaps<TKey, TInner> where TKey : unmanaged where TInner : class
{
    private HashOfMaps() { }

    /// <summary>The inner map at <paramref name="key"/>.</summary>
    public InnerMap<TInner> Lookup(scoped in TKey key) => throw KernelOnly.Exception();
}

/// <summary>
/// A bloom filter (<c>BPF_MAP_TYPE_BLOOM_FILTER</c>, Linux 5.16): a set that answers "maybe" or "no", in little memory. Declared with the number of values it
/// is sized for and, with <c>[BloomHashes]</c>, the number of hash functions (5 by default): <c>[MaxEntries(10000)] static BloomFilter&lt;ulong&gt; seen;</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_BLOOM_FILTER/"/>
public sealed class BloomFilter<T> where T : unmanaged
{
    private BloomFilter() { }

    /// <summary>Adds <paramref name="value"/> to the set (<c>bpf_map_push_elem</c>).</summary>
    public bool Add(in T value) => throw KernelOnly.Exception();

    /// <summary>False when <paramref name="value"/> was never added; true when it probably was (<c>bpf_map_peek_elem</c>).</summary>
    public bool MayContain(in T value) => throw KernelOnly.Exception();
}

/// <summary>
/// What <see cref="UserRingBuffer.Drain{TContext}"/> runs for each record: <paramref name="record"/> is read with <c>Bpf.DynptrRead</c>. It returns 0 to go on to
/// the next, or 1 to stop. Give a static method by name.
/// </summary>
[BpfCallback(0)]
public delegate long UserRecordCallback<TContext>(ref BpfDynptr record, ref TContext context) where TContext : unmanaged;

/// <summary>
/// A ring buffer from the host to the programs (<c>BPF_MAP_TYPE_USER_RINGBUF</c>, Linux 6.1): the host writes records with
/// <c>BpfObjectMap.AsUserRingBuf()</c> and a program takes them out with <see cref="Drain{TContext}"/>. Declared like <see cref="RingBuffer"/>, with its size
/// in bytes.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_USER_RINGBUF/"/>
public sealed class UserRingBuffer
{
    private UserRingBuffer() { }

    /// <summary>
    /// Calls <paramref name="callback"/> for each record the host has sent, until it returns 1 (<c>bpf_user_ringbuf_drain</c>). The result is how many records
    /// were taken out, or a negative error.
    /// </summary>
    [HelperStub("user_ringbuf_drain", "0,1,2,3")]
    public long Drain<TContext>(UserRecordCallback<TContext> callback, ref TContext context, RingbufFlags flags = 0) where TContext : unmanaged => throw KernelOnly.Exception();
}

/// <summary>
/// An arena (<c>BPF_MAP_TYPE_ARENA</c>, Linux 6.9): pages of memory that programs and the host share, holding any structures, linked by their addresses.
/// Declared with its size in pages, <c>[MaxEntries(16)] static Arena memory;</c>. A program reaches the memory at an address with <see cref="Ref{T}"/>;
/// fields marked <c>[ArenaGlobal]</c> are variables in it. The host reads and writes it through <c>BpfObjectMap.AsArena()</c>, which takes the same addresses.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/map-type/BPF_MAP_TYPE_ARENA/"/>
public sealed class Arena
{
    private Arena() { }

    /// <summary>
    /// What is at <paramref name="address"/> in the arena. A page that is not allocated reads as zero and ignores writes, so no check is needed for the access
    /// itself; an address of 0 means nothing only by the program's own convention.
    /// </summary>
    public ref T Ref<T>(ulong address) where T : unmanaged => throw KernelOnly.Exception();
}
