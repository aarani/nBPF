using Nbpf.Core;
using Nbpf.Core.Maps;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Extensions.Hosting.Tests;

// What Nbpf.SourceGen writes for the fixtures, written out by hand: the fixtures are C, so that these tests run on every kernel the loader does, which the
// C# compiler's output does not. The generator's own output is tested in Nbpf.Compiler.Tests and run by the tutorial's hosted firewall.

/// <summary>hosting.bpf.c: an XDP, a cgroup and a tracepoint program, a per-CPU map and a perf event array.</summary>
public sealed class HostingSkeleton : IBpfSkeleton<HostingSkeleton>
{
    private HostingSkeleton(BpfObject loaded)
    {
        Loaded = loaded;
        Calls = loaded.Maps["calls"].AsPerCpu<uint, ulong>();
        Magic = loaded.Maps["magic"].AsTyped<uint, ulong>();
        Events = loaded.Maps["events"];
    }

    static string IBpfSkeleton<HostingSkeleton>.ObjectName => "Hosting";

    static IReadOnlyList<BpfConstant> IBpfSkeleton<HostingSkeleton>.Constants { get; } = [new BpfConstant("blocked_port", "BlockedPort", TypeCode.UInt16)];

    static HostingSkeleton IBpfSkeleton<HostingSkeleton>.Load(BpfLoadOptions options) =>
        new(BpfObject.Load(Fixtures.Read("hosting.bpf.o"), options));

    public BpfObject Loaded { get; }

    public BpfPerCpuMap<uint, ulong> Calls { get; }

    public BpfMap<uint, ulong> Magic { get; }

    public BpfObjectMap Events { get; }

    public ulong Dropped => Loaded.Global<ulong>("dropped").Value;

    public void Dispose() => Loaded.Dispose();
}

/// <summary>What the events of both fixtures carry.</summary>
public struct CallEvent
{
    public uint Argument;
    public uint Sequence;
}

/// <summary>hosting-ringbuf.bpf.c: a tracepoint program, a ring buffer of one page and the count of what did not fit (Linux 5.8).</summary>
public sealed class HostingRingSkeleton : IBpfSkeleton<HostingRingSkeleton>
{
    private HostingRingSkeleton(BpfObject loaded)
    {
        Loaded = loaded;
        Magic = loaded.Maps["magic"].AsTyped<uint, ulong>();
        Ring = loaded.Maps["ring"].AsRingBuf<CallEvent>();
    }

    static string IBpfSkeleton<HostingRingSkeleton>.ObjectName => "HostingRing";

    static IReadOnlyList<BpfConstant> IBpfSkeleton<HostingRingSkeleton>.Constants { get; } = [];

    static HostingRingSkeleton IBpfSkeleton<HostingRingSkeleton>.Load(BpfLoadOptions options) =>
        new(BpfObject.Load(Fixtures.Read("hosting-ringbuf.bpf.o"), options));

    public BpfObject Loaded { get; }

    public BpfMap<uint, ulong> Magic { get; }

    public BpfRingBuf<CallEvent> Ring { get; }

    public ulong Lost => Loaded.Global<ulong>("lost").Value;

    public void Dispose()
    {
        Ring.Dispose();
        Loaded.Dispose();
    }
}

internal static class Fixtures
{
    internal static byte[] Read(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}

/// <summary>hosting-ringbuf.bpf.c as a class for an object whose ring buffer does not say what it carries: the map itself is the member.</summary>
public sealed class HostingRawRingSkeleton : IBpfSkeleton<HostingRawRingSkeleton>
{
    private HostingRawRingSkeleton(BpfObject loaded) => Loaded = loaded;

    static string IBpfSkeleton<HostingRawRingSkeleton>.ObjectName => "HostingRawRing";

    static IReadOnlyList<BpfConstant> IBpfSkeleton<HostingRawRingSkeleton>.Constants { get; } = [];

    static HostingRawRingSkeleton IBpfSkeleton<HostingRawRingSkeleton>.Load(BpfLoadOptions options) =>
        new(BpfObject.Load(Fixtures.Read("hosting-ringbuf.bpf.o"), options));

    public BpfObject Loaded { get; }

    public BpfObjectMap Ring => Loaded.Maps["ring"];

    public void Dispose() => Loaded.Dispose();
}
