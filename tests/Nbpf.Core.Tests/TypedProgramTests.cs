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
