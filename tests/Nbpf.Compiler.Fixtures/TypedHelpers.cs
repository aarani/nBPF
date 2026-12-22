using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Helpers that take memory and kernel objects, one of each kind: a buffer and its size from a <c>ref</c> or <c>in</c> argument (<c>skb_store_bytes</c>,
/// <c>probe_read_user_str</c>, <c>get_stack</c>), a value the helper writes back (<c>check_mtu</c>), and a kernel pointer a helper returns
/// (<c>get_current_task_btf</c>). Slots of <c>seen</c>: 0 the word read back out of the packet, 1 the MTU of the loopback device, 2 the bytes of the path opened, NUL
/// included, 3 whether there was a user stack, 4 whether the task's <c>tgid</c> is the process's, 5 whether the probed function's address was given.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TypedHelpers
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(16)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, PathBytes> paths;

    private static bool IsTheThread()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction Rewrite(SkBuffContext skb)
    {
        ulong word = 0x1122334455667788;
        Bpf.SkbStoreBytes(skb, 16, in word, default);
        ulong back = 0;
        Bpf.SkbLoadBytesRelative(skb, 16, ref back, 0);
        Store(0, back);

        uint mtu = 0;
        Bpf.CheckMtu(skb, 1, ref mtu, 0, default);
        Store(1, mtu);
        return TcAction.Ok;
    }

    [Tracepoint("syscalls", "sys_enter_openat")]
    public static int OnOpen(Tracepoints.Syscalls.SysEnterOpenat ctx)
    {
        if (!IsTheThread())
            return 0;

        PathBytes name = default;
        var copied = Bpf.ProbeReadUserStr(ref name, ctx.Filename);
        if (copied <= 0 || name.A != 0x70626E2F706D742F) // "/tmp/nbp"
            return 0;

        paths.Update(0, in name);
        Store(2, (ulong)copied);
        PathBytes stack = default;
        Store(3, Bpf.GetStack(ctx, ref stack, GetStackFlags.UserStack) > 0 ? 1UL : 0);
        return 0;
    }

    [Fentry("bpf_fentry_test1")]
    public static int OnTest(FentryContext ctx)
    {
        if (!IsTheThread())
            return 0;

        Store(4, Vmlinux.GetCurrentTaskBtf().Tgid == (int)(Bpf.GetCurrentPidTgid() >> 32) ? 1UL : 0);
        Store(5, Bpf.GetFuncIp(ctx) != 0 ? 1UL : 0);

        // The task itself, written out from the kernel's BTF: it starts "(struct task_struct){".
        PathBytes printed = default;
        var needed = Vmlinux.SnprintfBtf(ref printed, Vmlinux.GetCurrentTaskBtf(), 0);
        Store(10, needed > 64 ? 1UL : 0);
        Store(11, printed.A);

        // Format strings are literals; snprintf writes into a buffer on the stack.
        PathBytes text = default;
        Store(6, (ulong)Bpf.Snprintf(ref text, "%d-%d-%s", 40, 2, (long)0));
        Store(7, (ulong)Bpf.Snprintf(ref text, "%d.%d.%d.%d.%d.%d", 1, 2, 3, 4, 5, 6));
        Store(8, (ulong)Bpf.Snprintf(ref text, "helpers")); // a format with no values
        Store(9, Bpf.TracePrintk("nbpf helpers %d %d %d\n", 1, 2, 3) > 0 ? 1UL : 0);
        return 0;
    }
}

/// <summary>What a callback adds up as it goes.</summary>
public struct Total
{
    public ulong Sum;
}

/// <summary>
/// A function the kernel calls back: <c>bpf_for_each_map_elem</c> over a map's elements. Slots of <c>seen</c>: 2 how many elements were visited, 3 the sum of their
/// keys and values.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TypedCallbacks
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(4)] static HashMap<uint, ulong> values;

    private static long Visit(ref uint key, ref ulong value, ref Total total)
    {
        total.Sum += key + value;
        return 0;
    }

    [Tc]
    public static TcAction Run(SkBuffContext skb)
    {
        values.Update(1, 100UL);
        values.Update(2, 200UL);
        Total each = default;
        var visited = values.ForEach(Visit, ref each);
        Store(2, (ulong)visited);
        Store(3, each.Sum);
        return TcAction.Ok;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }
}

/// <summary>The IPv4 form of <c>struct bpf_sock_tuple</c>, in network byte order.</summary>
public struct Ipv4Tuple
{
    public uint SourceAddress, DestinationAddress;
    public ushort SourcePort, DestinationPort;
}

/// <summary>
/// A socket found by its addresses (<c>bpf_sk_lookup_tcp</c>), read through its handle once it is checked, and released. Slots of <c>seen</c>: 0 its port, 1 its
/// state, 2 whether its TCP state had a congestion window.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TypedSockets
{
    static readonly ushort ListenPort = 0; // network byte order

    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Find(SkBuffContext skb)
    {
        Ipv4Tuple tuple = default;
        tuple.DestinationAddress = 0x0100007F; // 127.0.0.1
        tuple.DestinationPort = ListenPort;
        var sock = Bpf.SkLookupTcp(skb, in tuple, ulong.MaxValue /* BPF_F_CURRENT_NETNS */, 0);
        if (sock.IsNull)
            return TcAction.Ok;

        Store(0, sock.SrcPort);
        Store(1, sock.State);
        var tcp = Bpf.TcpSock(sock);
        if (!tcp.IsNull)
            Store(2, tcp.SndCwnd > 0 ? 1UL : 0);
        Bpf.SkRelease(sock);
        return TcAction.Ok;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }
}

/// <summary>A map value with a lock and a timer in it.</summary>
public struct TimerState
{
    public BpfSpinLock Lock;
    public BpfTimer Timer;
    public ulong Runs;
    public ulong Fired;
}

/// <summary>A value changed under its spin lock, and a timer set up in it, whose callback counts that it ran.</summary>
[BpfObject(License = "GPL")]
public static partial class TypedTimers
{
    [MaxEntries(1)] static ArrayMap<uint, TimerState> states;

    private static long Fire(ref uint key, ref TimerState value)
    {
        value.Fired += 1;
        return 0;
    }

    [Tc]
    public static TcAction Start(SkBuffContext skb)
    {
        var state = states.Lookup(0);
        if (state.IsNull)
            return TcAction.Ok;

        ref var s = ref state.Value;
        Bpf.SpinLock(ref s.Lock);
        s.Runs += 1;
        Bpf.SpinUnlock(ref s.Lock);

        if (states.InitTimer(ref s.Timer, 1) == 0) // CLOCK_MONOTONIC
        {
            states.SetTimerCallback(ref s.Timer, Fire);
            Bpf.TimerStart(ref s.Timer, 1_000_000, default);
        }

        return TcAction.Ok;
    }
}
