using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary><c>enum perf_hw_id</c>: the hardware events a counter can count.</summary>
public enum PerfHardwareEvent : ulong
{
    CpuCycles = 0,
    Instructions = 1,
    CacheReferences = 2,
    CacheMisses = 3,
    BranchInstructions = 4,
    BranchMisses = 5,
    BusCycles = 6,
    StalledCyclesFrontend = 7,
    StalledCyclesBackend = 8,
    RefCpuCycles = 9,
}

/// <summary><c>enum perf_sw_ids</c>: the software events a counter can count.</summary>
public enum PerfSoftwareEvent : ulong
{
    CpuClock = 0,
    TaskClock = 1,
    PageFaults = 2,
    ContextSwitches = 3,
    CpuMigrations = 4,
    PageFaultsMinor = 5,
    PageFaultsMajor = 6,
    AlignmentFaults = 7,
    EmulationFaults = 8,
    Dummy = 9,
    BpfOutput = 10,
    CgroupSwitches = 11,
}

/// <summary>
/// The entries of a perf event array (<c>BPF_MAP_TYPE_PERF_EVENT_ARRAY</c>): perf events, one for a CPU as a rule, that programs read counters from
/// (<c>bpf_perf_event_read</c>). To receive what programs write with <c>bpf_perf_event_output</c>, use <see cref="ObjectFile.BpfObjectMap.AsPerfBuffer{TEvent}"/>.
/// An entry stays until it is removed or the map is closed, whether or not the perf event's descriptor is.
/// </summary>
public sealed unsafe class BpfPerfEventArray
{
    public BpfMapHandle Handle { get; }
    public uint MaxEntries { get; }

    internal BpfPerfEventArray(BpfMapHandle handle, uint maxEntries)
    {
        Handle = handle;
        MaxEntries = maxEntries;
    }

    /// <summary>Puts the perf event <paramref name="perfEvent"/> is a descriptor of at <paramref name="index"/>.</summary>
    public void Set(uint index, SafeHandle perfEvent)
    {
        using var fd = new BpfFd(perfEvent);
        Set(index, fd.Value);
    }

    private void Set(uint index, int fd) => BpfSyscall.UpdateElem(Handle, &index, &fd, MapUpdateFlags.Any);

    /// <summary>Empties <paramref name="index"/>; false when it was empty already.</summary>
    public bool Remove(uint index) => BpfSyscall.DeleteElem(Handle, &index);

    /// <summary>Opens a counter of <paramref name="hardware"/> events on every online CPU and puts each at its CPU's index.</summary>
    public void OpenCounters(PerfHardwareEvent hardware) => OpenCounters(PerfEvent.TypeHardware, (ulong)hardware);

    /// <summary>Opens a counter of <paramref name="software"/> events on every online CPU and puts each at its CPU's index.</summary>
    public void OpenCounters(PerfSoftwareEvent software) => OpenCounters(PerfEvent.TypeSoftware, (ulong)software);

    private void OpenCounters(uint type, ulong config)
    {
        foreach (var cpu in PerfEvent.OnlineCpus())
        {
            if ((uint)cpu >= MaxEntries)
                continue;
            using var counter = PerfEvent.OpenCounter(type, config, cpu);
            Set((uint)cpu, counter.Fd);
        }
    }
}
