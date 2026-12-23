using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

// The helpers only tracing, hook, syscall and struct_ops programs may call (issue #73), each where the host can see what it did. The iterator helpers, bpf_sys_bpf
// and bpf_perf_prog_read_value are in TracingHooks.cs, which the program types' tests run.

/// <summary>A name of at most 31 characters and its terminating zero, eight to a field.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct KernelName
{
    public ulong Part0;
    public ulong Part1;
    public ulong Part2;
    public ulong Part3;
}

/// <summary>The context of <see cref="TypeFinder"/>: the name and kind of a type, and the id the kernel's BTF gives it, or an error.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TypeLookup
{
    public KernelName Name;
    public uint Kind;
    public long Id;
}

/// <summary>A syscall program that looks a type up in the kernel's BTF (<c>bpf_btf_find_by_name_kind</c>).</summary>
[BpfObject(License = "GPL")]
public static partial class TypeFinder
{
    [Syscall]
    public static int Find(ref TypeLookup context)
    {
        KernelName name = default;
        name.Part0 = context.Name.Part0;
        name.Part1 = context.Name.Part1;
        name.Part2 = context.Name.Part2;
        name.Part3 = context.Name.Part3;
        context.Id = Bpf.BtfFindByNameKind(ref name, context.Kind, 0);
        return 0;
    }
}

/// <summary>Room for a <c>struct perf_branch_entry</c>.</summary>
[InlineArray(3)]
public struct BranchEntry
{
    private ulong _first;
}

/// <summary>
/// Asks for the branch records of samples that interrupted the test's thread (<c>bpf_read_branch_records</c>). Slots of <c>answers</c>: 0 what the helper answered for
/// the records, 1 for their size, 2 how many samples asked.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class BranchRecords
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(3)] static ArrayMap<uint, long> answers;

    private static void Store(uint slot, long value)
    {
        var entry = answers.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [PerfEvent]
    public static int Sample(PerfEventContext ctx)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;

        BranchEntry entry = default;
        Store(0, Bpf.ReadBranchRecords(ctx, ref entry, default));
        Store(1, Bpf.ReadBranchRecords(ctx, ref entry, ReadBranchRecordsFlags.GetBranchRecordsSize));
        var count = answers.Lookup(2);
        if (!count.IsNull)
            Atomic.Add(ref count.Value, 1);
        return 0;
    }
}

/// <summary>What the test's thread executes runs as a set-user-ID program would, with <c>AT_SECURE</c> (<c>bpf_bprm_opts_set</c>).</summary>
[BpfObject(License = "GPL")]
public static partial class SecureExec
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(1)] static ArrayMap<uint, long> answers;

    [Lsm("bprm_creds_for_exec")]
    public static int Mark(KPtr<Vmlinux.LinuxBinprm> bprm)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;

        var answer = answers.Lookup(0);
        if (!answer.IsNull)
            answer.Value = Vmlinux.BprmOptsSet(bprm, BprmOptsSetFlags.BprmSecureexec) + 1;
        return 0;
    }
}

/// <summary>Room for the longest digest IMA computes.</summary>
[InlineArray(8)]
public struct FileDigest
{
    private ulong _first;
}

/// <summary>What IMA knows of the inode of a file the test's thread executes (<c>bpf_ima_inode_hash</c>): the helper's answer and the digest it gave.</summary>
[BpfObject(License = "GPL")]
public static partial class MeasuredExecutions
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(1)] static ArrayMap<uint, long> answers;
    [MaxEntries(1)] static ArrayMap<uint, FileDigest> digests;

    [Lsm("bprm_creds_for_exec", Sleepable = true)]
    public static int Execute(KPtr<Vmlinux.LinuxBinprm> bprm)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;

        var answer = answers.Lookup(0);
        var digest = digests.Lookup(0);
        if (!answer.IsNull && !digest.IsNull)
            answer.Value = Vmlinux.ImaInodeHash(bprm.File.FInode, ref digest.Value);
        return 0;
    }
}

/// <summary>
/// A congestion control that acknowledges once more whenever it may grow its window (<c>bpf_tcp_send_ack</c>). Slots of <c>seen</c>: 0 how often it did, 1 what the
/// helper answered last, plus one, 2 the segments the socket sent while in the helper.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class AckingCongestionControl
{
    [MaxEntries(3)] static ArrayMap<uint, long> seen;

    [StructOps("tcp_congestion_ops")]
    public static class Acker
    {
        public const string Name = "nbpf_acker";

        [StructOpsMember]
        public static void CongAvoid(KPtr<Vmlinux.TcpSock> tp, uint ack, uint acked)
        {
            var before = tp.SegsOut;
            var answer = Bpf.TcpSendAck(tp, tp.RcvNxt);
            var sent = tp.SegsOut - before;

            var entry = seen.Lookup(0);
            if (!entry.IsNull)
                Atomic.Add(ref entry.Value, 1);
            entry = seen.Lookup(1);
            if (!entry.IsNull)
                entry.Value = answer + 1;
            entry = seen.Lookup(2);
            if (!entry.IsNull)
                Atomic.Add(ref entry.Value, sent);
        }

        [StructOpsMember]
        public static uint Ssthresh(KPtr<Vmlinux.TcpSock> tp) => tp.SndCwnd > 2 ? tp.SndCwnd : 2;

        [StructOpsMember]
        public static uint UndoCwnd(KPtr<Vmlinux.TcpSock> tp) => tp.SndCwnd;
    }
}
