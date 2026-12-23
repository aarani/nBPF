using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The typed programs (<see cref="XdpProgram"/> and the others): a program as the kind it is, which a generated skeleton has its programs as. A wrapper takes a program of its own kind and
/// says so when it is given another, and has the ways of attaching that kind has. The programs here have an empty handle, which is all these checks reach: what they do before any syscall.
/// </summary>
public class TypedProgramTests
{
    private static BpfProgram Of(BpfProgType type, string? section = null) => new(new BpfProgHandle(), type, section);

    [Fact]
    public void Each_kind_takes_a_program_of_its_own_type_and_converts_back_to_it()
    {
        var xdp = Of(BpfProgType.Xdp);
        var typed = new XdpProgram(xdp);
        Assert.Same(xdp, typed.Program);
        BpfProgram back = typed;
        Assert.Same(xdp, back);

        Assert.NotNull(new TcProgram(Of(BpfProgType.SchedCls)));
        Assert.NotNull(new TracepointProgram(Of(BpfProgType.Tracepoint)));
        Assert.NotNull(new KprobeProgram(Of(BpfProgType.Kprobe)));
        Assert.NotNull(new UprobeProgram(Of(BpfProgType.Kprobe))); // a uprobe is a kprobe-type program: the section tells them apart
        Assert.NotNull(new TracingProgram(Of(BpfProgType.Tracing)));
        foreach (var cgroup in new[] { BpfProgType.CgroupSkb, BpfProgType.CgroupSock, BpfProgType.CgroupSockAddr, BpfProgType.CgroupDevice, BpfProgType.CgroupSysctl })
            Assert.NotNull(new CgroupProgram(Of(cgroup)));
        foreach (var raw in new[] { BpfProgType.RawTracepoint, BpfProgType.RawTracepointWritable })
            Assert.NotNull(new RawTracepointProgram(Of(raw)));
        Assert.NotNull(new SyscallProgram(Of(BpfProgType.Syscall)));
        Assert.NotNull(new PerfEventProgram(Of(BpfProgType.PerfEvent)));
        Assert.NotNull(new LsmProgram(Of(BpfProgType.Lsm)));
        Assert.NotNull(new IteratorProgram(Typed(BpfProgType.Tracing, TracingAttachType.Iterator)));
        Assert.NotNull(new CgroupProgram(Typed(BpfProgType.Lsm, TracingAttachType.LsmCgroup)));
    }

    private static BpfProgram Typed(BpfProgType type, TracingAttachType attach) =>
        new(new BpfProgHandle(), type, tracingTarget: new TracingTarget(attach, "x"),
            cgroupAttachType: attach == TracingAttachType.LsmCgroup ? CgroupAttachType.LsmCgroup : null);

    [Fact]
    public void Programs_of_one_type_that_attach_differently_are_told_apart()
    {
        // An iterator is a tracing program, and an lsm_cgroup one an LSM program, with their own ways of attaching.
        Assert.Throws<ArgumentException>(() => new TracingProgram(Typed(BpfProgType.Tracing, TracingAttachType.Iterator)));
        Assert.Throws<ArgumentException>(() => new IteratorProgram(Typed(BpfProgType.Tracing, TracingAttachType.Fentry)));
        Assert.Throws<ArgumentException>(() => new LsmProgram(Typed(BpfProgType.Lsm, TracingAttachType.LsmCgroup)));
        Assert.Throws<ArgumentException>(() => new CgroupProgram(Typed(BpfProgType.Lsm, TracingAttachType.Lsm)));

        Assert.Contains("AttachIterator", Assert.Throws<ArgumentException>(() => Typed(BpfProgType.Tracing, TracingAttachType.Iterator).AttachTracing()).Message);
        Assert.Contains("AttachCgroup", Assert.Throws<ArgumentException>(() => Typed(BpfProgType.Lsm, TracingAttachType.LsmCgroup).AttachTracing()).Message);
        Assert.Throws<ArgumentException>(() => Typed(BpfProgType.Lsm, TracingAttachType.Lsm).AttachCgroup("/sys/fs/cgroup", CgroupAttachType.LsmCgroup));
        Assert.Throws<ArgumentException>(() => Typed(BpfProgType.Tracing, TracingAttachType.Fentry).AttachIterator());
        Assert.Throws<ArgumentException>(() => Of(BpfProgType.Kprobe).AttachRawTracepoint("sys_enter"));
        Assert.Throws<InvalidOperationException>(() => Of(BpfProgType.RawTracepoint, "raw_tp").AttachRawTracepoint());
        Assert.Throws<ArgumentException>(() => Of(BpfProgType.Kprobe).AttachPerfEvent(PerfEventOptions.CpuClock()));
        Assert.Throws<ArgumentException>(() => Of(BpfProgType.PerfEvent).AttachPerfEvent(new PerfEventOptions()));
        Assert.Throws<InvalidOperationException>(() => Of(BpfProgType.Kprobe).RunSyscall());
    }

    [Fact]
    public void A_program_of_another_type_is_refused_with_what_it_is()
    {
        var error = Assert.Throws<ArgumentException>(() => new XdpProgram(Of(BpfProgType.Tracepoint)));
        Assert.Contains("Tracepoint", error.Message);
        Assert.Contains("XDP", error.Message);

        Assert.Throws<ArgumentException>(() => new TcProgram(Of(BpfProgType.Xdp)));
        Assert.Throws<ArgumentException>(() => new TracepointProgram(Of(BpfProgType.Kprobe)));
        Assert.Throws<ArgumentException>(() => new KprobeProgram(Of(BpfProgType.Tracing)));
        Assert.Throws<ArgumentException>(() => new TracingProgram(Of(BpfProgType.Kprobe)));
        Assert.Throws<ArgumentException>(() => new CgroupProgram(Of(BpfProgType.SocketFilter)));
        Assert.Throws<ArgumentNullException>(() => new XdpProgram(null!));
    }

    [Fact]
    public void Attaching_goes_the_way_the_program_does_so_what_it_refuses_it_refuses_too()
    {
        // The same refusals as BpfProgram's, from before any syscall: an interface that is not there, and a section that names no direction.
        var xdp = new XdpProgram(Of(BpfProgType.Xdp));
        var unknown = Assert.Throws<ArgumentException>(() => xdp.Attach("nbpf-missing0"));
        Assert.Contains("nbpf-missing0", unknown.Message);

        var noDirection = new TcProgram(Of(BpfProgType.SchedCls, "tc"));
        Assert.Throws<InvalidOperationException>(() => noDirection.Attach("lo"));

        var noSection = new TracepointProgram(Of(BpfProgType.Tracepoint));
        Assert.Throws<InvalidOperationException>(() => noSection.Attach());
    }
}
