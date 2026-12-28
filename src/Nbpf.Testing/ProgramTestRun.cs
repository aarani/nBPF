using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Core;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Testing;

/// <summary>
/// Typed <c>BPF_PROG_TEST_RUN</c>: the kernel runs a loaded program on input the test gives, without attaching it, and hands back the verdict and what the program
/// made of the input. There is a run for each program type the kernel can test-run: XDP, tc (classifiers and actions), socket filters, cgroup_skb, lightweight
/// tunnels (in, out and xmit), flow dissectors, sk_lookup, netfilter, raw tracepoints, fentry, fexit and fmod_ret, and struct_ops
/// (the kernel's <c>bpf_dummy_ops</c> only). Syscall programs have <see cref="SyscallProgram.Run{TContext}(ref TContext)"/>. The kernel runs a program in the
/// network namespace of the calling thread, with loopback as the device unless the context says otherwise.
/// </summary>
public static class ProgramTestRun
{
    private const int EINVAL = 22;
    private const int EthernetHeaderLength = 14;

    // Room beyond the input for what a program adds: more than a program can grow a packet by (a GSO packet is at most 64 KiB).
    private const int DataRoom = 1 << 16;

    // AF_INET and AF_INET6 as Linux numbers them.
    private const uint AfInet = 2, AfInet6 = 10;

    // Before 6.1 the kernel reports of a flow dissector's run only whether it returned BPF_OK, as 1 or 0. The kernel is asked once which it does, with a
    // program that returns BPF_OK, rather than its version: a distribution may have taken the change into an older one.
    private static readonly Lazy<bool> FlowDissectorRunsSayWhetherOk = new(
        () =>
        {
            using var program = BpfProgram.Load(BpfProgType.FlowDissector, [Asm.MovImm(Reg.R0, (int)BpfRetCode.Ok), Asm.Exit()]);
            return program.TestRun(new byte[EthernetHeaderLength]) == 1;
        },
        LazyThreadSafetyMode.PublicationOnly);

    /// <summary>Runs an XDP program on a frame.</summary>
    /// <exception cref="BpfException">The kernel refused the run: a frame shorter than an Ethernet header, or longer than a page for a program without
    /// <c>xdp.frags</c>, or context a kernel before 5.15 does not take.</exception>
    public static XdpRunResult Run(this XdpProgram program, ReadOnlySpan<byte> packet, XdpRunOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        options ??= new XdpRunOptions();
        var metadata = options.Metadata.Span;
        var input = new byte[metadata.Length + packet.Length];
        metadata.CopyTo(input);
        packet.CopyTo(input.AsSpan(metadata.Length));

        var context = new XdpMd
        {
            Data = (uint)metadata.Length,
            DataEnd = (uint)input.Length,
            IngressIfindex = options.IngressIfindex,
            RxQueueIndex = options.RxQueueIndex,
        };
        var asked = metadata.Length > 0 || options.IngressIfindex != 0 || options.RxQueueIndex != 0;
        var run = new BpfTestRunOptions { Data = input, Repeat = Repeats(options.Repeat) };
        if (options.LiveFrames)
        {
            var live = run with
            {
                Context = asked ? Bytes(context) : default,
                Flags = BpfTestRunFlags.XdpLiveFrames,
                BatchSize = checked((uint)options.BatchSize),
            };
            var sent = program.Program.TestRun(live);
            return new XdpRunResult(sent.ReturnValue, sent.DurationNanoseconds, [], []);
        }

        run = run with { DataOutSize = input.Length + DataRoom };
        var withContext = run with { Context = Bytes(context), ContextOutSize = Unsafe.SizeOf<XdpMd>() };
        BpfTestRunResult result;
        try
        {
            result = program.Program.TestRun(withContext);
        }
        catch (BpfException e) when (e.Errno == EINVAL && !asked)
        {
            // A kernel before 5.15 takes no XDP context. EINVAL is said before the program runs, so this run is the first one.
            result = program.Program.TestRun(run);
        }

        var meta = result.Context.Length == Unsafe.SizeOf<XdpMd>() ? (int)MemoryMarshal.Read<XdpMd>(result.Context).Data : 0;
        return new XdpRunResult(result.ReturnValue, result.DurationNanoseconds, result.Data[meta..], result.Data[..meta]);
    }

    /// <summary>Runs a tc classifier on a frame, which it sees from the Ethernet header.</summary>
    public static TcRunResult Run(this TcProgram program, ReadOnlySpan<byte> frame, SkbRunOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        var result = program.Program.RunSkb(frame, options);
        return new TcRunResult(result.ReturnValue, result.DurationNanoseconds, result.Data, result.Context);
    }

    /// <summary>
    /// Runs a socket filter on a frame, whose Ethernet header says the protocol; the program, and <see cref="PacketRunResult.Data"/>, start at the network header.
    /// </summary>
    public static SocketFilterRunResult Run(this SocketFilterProgram program, ReadOnlySpan<byte> frame, SkbRunOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        var result = program.Program.RunSkb(frame, options);
        return new SocketFilterRunResult(result.ReturnValue, result.DurationNanoseconds, result.Data, result.Context);
    }

    /// <summary>
    /// Runs a cgroup_skb program on a frame, whose Ethernet header says the protocol; the program, and <see cref="PacketRunResult.Data"/>, start at the network header.
    /// </summary>
    /// <exception cref="InvalidOperationException">The cgroup program is not a cgroup_skb one; the kernel has no test run for the others.</exception>
    public static CgroupSkbRunResult Run(this CgroupProgram program, ReadOnlySpan<byte> frame, SkbRunOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Program.Type != BpfProgType.CgroupSkb)
            throw new InvalidOperationException($"Only cgroup_skb programs of the cgroup programs can be test-run; this one is {program.Program.Type}.");
        var result = program.Program.RunSkb(frame, options);
        return new CgroupSkbRunResult(result.ReturnValue, result.DurationNanoseconds, result.Data, result.Context);
    }

    /// <summary>
    /// Runs an lwt_in, lwt_out or lwt_xmit program on a frame, whose Ethernet header says the protocol; the program, and <see cref="PacketRunResult.Data"/>,
    /// start at the network header.
    /// </summary>
    /// <exception cref="InvalidOperationException">The program is an lwt_seg6local one, which the kernel has no test run for.</exception>
    public static LwtRunResult Run(this LwtProgram program, ReadOnlySpan<byte> frame, SkbRunOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Program.Type == BpfProgType.LwtSeg6Local)
            throw new InvalidOperationException("The kernel has no test run for lwt_seg6local programs.");
        var result = program.Program.RunSkb(frame, options);
        return new LwtRunResult(result.ReturnValue, result.DurationNanoseconds, result.Data, result.Context);
    }

    /// <summary>
    /// Runs any program that sees a socket buffer: a tc classifier or action, a socket filter, cgroup_skb, or lightweight tunnel program. The frame starts with
    /// its Ethernet header; <see cref="PacketRunResult.Data"/> does for tc programs, and starts at the network header for the others, as what they see does.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="SkbRunOptions.LinearLength"/> is less than an Ethernet header or more than the frame.</exception>
    /// <exception cref="BpfException">The kernel refused the run: a frame shorter than an Ethernet header, or something in the options that this kernel or this
    /// program type does not take (EINVAL).</exception>
    public static SkbRunResult RunSkb(this BpfProgram program, ReadOnlySpan<byte> frame, SkbRunOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        var fromIp = program.Type switch
        {
            BpfProgType.SchedCls or BpfProgType.SchedAct => false,
            BpfProgType.SocketFilter or BpfProgType.CgroupSkb or BpfProgType.LwtIn or BpfProgType.LwtOut or BpfProgType.LwtXmit => true,
            _ => throw new InvalidOperationException($"A {program.Type} program does not run on a socket buffer."),
        };
        options ??= new SkbRunOptions();
        if (options.LinearLength is { } linear && (linear < EthernetHeaderLength || linear > frame.Length))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), linear, $"The linear part is at least the {EthernetHeaderLength} bytes of the Ethernet header and at most the {frame.Length} of the frame.");
        }
        var given = options.Context ?? new SkbContext();
        var context = new UapiSkBuff
        {
            Mark = given.Mark,
            Priority = given.Priority,
            IngressIfindex = given.IngressIfindex,
            Ifindex = given.Ifindex,
            Tstamp = given.Tstamp,
            WireLen = given.WireLen,
            GsoSegs = given.GsoSegs,
            GsoSize = given.GsoSize,
            Hwtstamp = given.Hwtstamp,
            // All of the frame is what a kernel does without being told, and every kernel takes that.
            DataEnd = options.LinearLength is { } part && part < frame.Length ? (uint)part : 0,
        };
        for (var i = 0; i < 5; i++)
            context.Cb[i] = given.Cb[i];

        var result = program.TestRun(new BpfTestRunOptions
        {
            Data = frame.ToArray(),
            DataOutSize = frame.Length + DataRoom,
            Context = Bytes(context),
            ContextOutSize = Unsafe.SizeOf<UapiSkBuff>(),
            Repeat = Repeats(options.Repeat),
            Flags = options.ChecksumComplete ? BpfTestRunFlags.SkbChecksumComplete : BpfTestRunFlags.None,
        });
        // For a program that sees no link-layer header the kernel puts one of zeros back in front of the packet.
        var data = fromIp ? result.Data[EthernetHeaderLength..] : result.Data;
        return new SkbRunResult(result.ReturnValue, result.DurationNanoseconds, data, fromIp, Read(result.Context));
    }

    /// <summary>Runs a flow dissector on a frame: the kernel asks it about what follows the Ethernet header.</summary>
    public static FlowDissectorRunResult Run(
        this FlowDissectorProgram program, ReadOnlySpan<byte> frame, BpfFlowDissectorFlags flags = BpfFlowDissectorFlags.None, int repeat = 1)
    {
        ArgumentNullException.ThrowIfNull(program);
        // The context is the flow keys, of which only the flags are the caller's.
        var context = new BpfFlowKeysLayout { Flags = (uint)flags };
        var result = program.Program.TestRun(new BpfTestRunOptions
        {
            Data = frame.ToArray(),
            DataOutSize = Unsafe.SizeOf<BpfFlowKeysLayout>(),
            Context = flags == BpfFlowDissectorFlags.None ? default : Bytes(context),
            Repeat = Repeats(repeat),
        });
        var bytes = new byte[Unsafe.SizeOf<BpfFlowKeysLayout>()];
        result.Data.CopyTo(bytes, 0);
        var returned = result.ReturnValue;
        if (FlowDissectorRunsSayWhetherOk.Value)
            returned = (uint)(returned == 1 ? BpfRetCode.Ok : BpfRetCode.Drop);
        return new FlowDissectorRunResult(returned, result.DurationNanoseconds, MemoryMarshal.Read<BpfFlowKeysLayout>(bytes));
    }

    /// <summary>Asks an sk_lookup program about a lookup (Linux 5.13 for the test run).</summary>
    public static SkLookupRunResult Run(this SkLookupProgram program, SkLookupInput lookup, int repeat = 1)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(lookup);
        var family = lookup.Local.AddressFamily;
        if (lookup.Remote.AddressFamily != family || family is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
            throw new ArgumentException("The two ends of a lookup are both IPv4 or both IPv6.", nameof(lookup));
        var context = new BpfSkLookup
        {
            Family = family == AddressFamily.InterNetwork ? AfInet : AfInet6,
            Protocol = (uint)lookup.Protocol,
            RemotePort = (ushort)lookup.Remote.Port,
            LocalPort = (uint)lookup.Local.Port,
            IngressIfindex = lookup.IngressIfindex,
        };
        // The addresses are in network byte order, as their bytes are.
        if (family == AddressFamily.InterNetwork)
        {
            lookup.Remote.Address.TryWriteBytes(MemoryMarshal.AsBytes(new Span<uint>(ref context.RemoteIp4)), out _);
            lookup.Local.Address.TryWriteBytes(MemoryMarshal.AsBytes(new Span<uint>(ref context.LocalIp4)), out _);
        }
        else
        {
            lookup.Remote.Address.TryWriteBytes(MemoryMarshal.AsBytes((Span<uint>)context.RemoteIp6), out _);
            lookup.Local.Address.TryWriteBytes(MemoryMarshal.AsBytes((Span<uint>)context.LocalIp6), out _);
        }

        var result = program.Program.TestRun(new BpfTestRunOptions
        {
            Context = Bytes(context),
            ContextOutSize = Unsafe.SizeOf<BpfSkLookup>(),
            Repeat = Repeats(repeat),
        });
        var after = new byte[Unsafe.SizeOf<BpfSkLookup>()];
        result.Context.CopyTo(after, 0);
        return new SkLookupRunResult(result.ReturnValue, result.DurationNanoseconds, MemoryMarshal.Read<BpfSkLookup>(after).Cookie);
    }

    /// <summary>
    /// Runs a netfilter program as at <paramref name="hook"/> on an IP packet, given as an Ethernet frame (Linux 6.4 for the test run). The protocol family is the
    /// frame's unless <paramref name="family"/> says. At the local-out hook, where the kernel has no link-layer header, the program is given what follows it.
    /// </summary>
    public static NetfilterRunResult Run(
        this NetfilterProgram program, ReadOnlySpan<byte> frame, NetfilterHook hook, NetfilterFamily? family = null, int repeat = 1)
    {
        ArgumentNullException.ThrowIfNull(program);
        var parsed = ParsedPacket.Parse(frame);
        var protocolFamily = family ?? (parsed.IPv6 is not null ? NetfilterFamily.IPv6 : NetfilterFamily.IPv4);
        var data = frame;
        if (hook == NetfilterHook.LocalOut)
        {
            var linkLayer = EthernetHeaderLength + parsed.Vlans.Count * 4;
            if (parsed.Ethernet is null || frame.Length < linkLayer)
                throw new ArgumentException("The frame holds no IP packet.", nameof(frame));
            data = frame[linkLayer..];
        }

        var state = new NfHookState { Hook = (byte)hook, Pf = (byte)protocolFamily };
        var result = program.Program.TestRun(new BpfTestRunOptions { Data = data.ToArray(), Context = Bytes(state), Repeat = Repeats(repeat) });
        return new NetfilterRunResult(result.ReturnValue, result.DurationNanoseconds);
    }

    /// <summary>
    /// Runs a raw tracepoint program with <paramref name="args"/> as the tracepoint's arguments (at most twelve), at least as many as it reads (Linux 5.10).
    /// Writable raw tracepoint programs have no test run.
    /// </summary>
    public static ProgramRunResult Run(this RawTracepointProgram program, params ReadOnlySpan<ulong> args)
    {
        ArgumentNullException.ThrowIfNull(program);
        return RunArguments(program.Program, args, BpfTestRunFlags.None, 0);
    }

    /// <summary>Runs a raw tracepoint program on a CPU of the test's choice.</summary>
    public static ProgramRunResult RunOnCpu(this RawTracepointProgram program, int cpu, params ReadOnlySpan<ulong> args)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentOutOfRangeException.ThrowIfNegative(cpu);
        return RunArguments(program.Program, args, BpfTestRunFlags.RunOnCpu, (uint)cpu);
    }

    /// <summary>
    /// The test run of an fentry, fexit or fmod_ret program: the kernel calls its test functions (<c>bpf_fentry_test1</c> and the others, or for fmod_ret
    /// <c>bpf_modify_return_test</c>), and the programs attached to them run. So attach the program first; this does not run one that is not attached.
    /// </summary>
    public static TracingRunResult Run(this TracingProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var kind = program.Program.TracingTarget?.AttachType;
        if (kind is not (null or TracingAttachType.Fentry or TracingAttachType.Fexit or TracingAttachType.ModifyReturn))
            throw new InvalidOperationException($"The kernel has a test run for fentry, fexit and fmod_ret programs; this one is {kind}.");
        return new TracingRunResult(program.Program.TestRunTracing());
    }

    /// <summary>
    /// Runs a struct_ops program of the kernel's <c>bpf_dummy_ops</c>, the only struct_ops the kernel test-runs (Linux 5.16), with the operation's arguments,
    /// as many as its prototype has, each as 64 bits.
    /// </summary>
    public static ProgramRunResult RunStructOps(this BpfProgram program, params ReadOnlySpan<ulong> args)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.StructOps)
            throw new InvalidOperationException($"RunStructOps is for struct_ops programs; this one is {program.Type}.");
        return RunArguments(program, args, BpfTestRunFlags.None, 0);
    }

    /// <summary>
    /// Runs a <c>bpf_dummy_ops</c> operation whose first argument points at its state: <paramref name="state"/> is copied to the kernel, and what the
    /// program wrote to it is in it afterwards. <paramref name="args"/> are the arguments after the first.
    /// </summary>
    public static unsafe ProgramRunResult RunStructOps<TState>(this BpfProgram program, ref TState state, params ReadOnlySpan<ulong> args)
        where TState : unmanaged
    {
        var all = new ulong[args.Length + 1];
        args.CopyTo(all.AsSpan(1));
        fixed (TState* at = &state)
        {
            all[0] = (ulong)at;
            return program.RunStructOps(all);
        }
    }

    private static ProgramRunResult RunArguments(BpfProgram program, ReadOnlySpan<ulong> args, BpfTestRunFlags flags, uint cpu)
    {
        var result = program.TestRun(new BpfTestRunOptions { Context = MemoryMarshal.AsBytes(args).ToArray(), Flags = flags, Cpu = cpu });
        return new ProgramRunResult(result.ReturnValue, result.DurationNanoseconds);
    }

    private static uint Repeats(int repeat)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(repeat);
        return (uint)repeat;
    }

    private static byte[] Bytes<T>(in T value)
        where T : unmanaged
        => MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in value)).ToArray();

    private static SkbContext Read(byte[] bytes)
    {
        // An older kernel's structure is shorter: what it does not have stays zero.
        var whole = new byte[Unsafe.SizeOf<UapiSkBuff>()];
        bytes.CopyTo(whole, 0);
        var context = MemoryMarshal.Read<UapiSkBuff>(whole);
        var cb = new uint[5];
        for (var i = 0; i < 5; i++)
            cb[i] = context.Cb[i];
        return new SkbContext
        {
            Mark = context.Mark,
            Priority = context.Priority,
            IngressIfindex = context.IngressIfindex,
            Ifindex = context.Ifindex,
            Cb = cb,
            Tstamp = context.Tstamp,
            WireLen = context.WireLen,
            GsoSegs = context.GsoSegs,
            GsoSize = context.GsoSize,
            Hwtstamp = context.Hwtstamp,
        };
    }
}
