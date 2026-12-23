using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>An entry of a device map: the interface frames go out of, and the id of the program that runs on them first, or 0.</summary>
public readonly record struct BpfDevMapEntry(int InterfaceIndex, uint ProgramId);

/// <summary>An entry of a CPU map: the frames queued for the CPU, and the id of the program that runs on them there, or 0.</summary>
public readonly record struct BpfCpuMapEntry(uint QueueSize, uint ProgramId);

/// <summary>
/// The interfaces of a device map (<c>BPF_MAP_TYPE_DEVMAP</c>, keys below <see cref="MaxEntries"/>, or <c>DEVMAP_HASH</c>, 5.4, any keys), which XDP
/// programs send frames to with <c>bpf_redirect_map</c>. A map whose values are 8 bytes (5.8) can also run a program on each frame before it goes out: an
/// XDP program in section <c>xdp/devmap</c>.
/// </summary>
public sealed unsafe class BpfDevMap
{
    public BpfMapHandle Handle { get; }
    public BpfMapType Type { get; }
    public uint MaxEntries { get; }
    private readonly uint _valueSize;

    internal BpfDevMap(BpfMapHandle handle, BpfMapType type, uint valueSize, uint maxEntries)
    {
        Handle = handle;
        Type = type;
        MaxEntries = maxEntries;
        _valueSize = valueSize;
    }

    /// <summary>Sends what is redirected to <paramref name="key"/> out of <paramref name="interfaceName"/>, through <paramref name="program"/> when one is given.</summary>
    public void Set(uint key, string interfaceName, BpfProgram? program = null) => Set(key, NetworkInterfaces.IndexOf(interfaceName), program);

    /// <summary>Sends what is redirected to <paramref name="key"/> out of the interface <paramref name="interfaceIndex"/>.</summary>
    public void Set(uint key, int interfaceIndex, BpfProgram? program = null)
    {
        // struct bpf_devmap_val { __u32 ifindex; union { int fd; __u32 id; } bpf_prog; }
        var value = stackalloc int[2] { interfaceIndex, Program(program, _valueSize) };
        BpfSyscall.UpdateElem(Handle, &key, value, MapUpdateFlags.Any);
    }

    internal static int Program(BpfProgram? program, uint valueSize)
    {
        if (program is null)
            return 0;
        if (valueSize != 8)
            throw new InvalidOperationException("This map's values have no room for a program: declare them with 8 bytes.");
        return program.Handle.Fd;
    }

    public bool TryGetValue(uint key, out BpfDevMapEntry entry)
    {
        var value = stackalloc uint[2];
        value[1] = 0;
        var found = BpfSyscall.LookupElem(Handle, &key, value);
        entry = found ? new BpfDevMapEntry((int)value[0], value[1]) : default;
        // An unset index of a device map has an empty value on some kernels rather than none.
        return found && entry.InterfaceIndex != 0;
    }

    public bool Remove(uint key) => BpfSyscall.DeleteElem(Handle, &key);

    /// <summary>The keys that are set.</summary>
    public IEnumerable<uint> Keys => BpfKeys.Of<uint>(Handle).Where(key => TryGetValue(key, out _));
}

/// <summary>
/// The CPUs of a CPU map (<c>BPF_MAP_TYPE_CPUMAP</c>, 4.15), keyed by CPU number: an XDP program sends a frame to one with <c>bpf_redirect_map</c>, and
/// the network stack carries on with it there. A map whose values are 8 bytes (5.9) can run a program on the frame on that CPU first: an XDP program in
/// section <c>xdp/cpumap</c>.
/// </summary>
public sealed unsafe class BpfCpuMap
{
    public BpfMapHandle Handle { get; }
    public uint MaxEntries { get; }
    private readonly uint _valueSize;

    internal BpfCpuMap(BpfMapHandle handle, uint valueSize, uint maxEntries)
    {
        Handle = handle;
        MaxEntries = maxEntries;
        _valueSize = valueSize;
    }

    /// <summary>Makes <paramref name="cpu"/> a target with a queue of <paramref name="queueSize"/> frames.</summary>
    public void Set(uint cpu, uint queueSize, BpfProgram? program = null)
    {
        // struct bpf_cpumap_val { __u32 qsize; union { int fd; __u32 id; } bpf_prog; }
        var value = stackalloc int[2] { checked((int)queueSize), BpfDevMap.Program(program, _valueSize) };
        BpfSyscall.UpdateElem(Handle, &cpu, value, MapUpdateFlags.Any);
    }

    public bool TryGetValue(uint cpu, out BpfCpuMapEntry entry)
    {
        var value = stackalloc uint[2];
        value[1] = 0;
        var found = BpfSyscall.LookupElem(Handle, &cpu, value);
        entry = found ? new BpfCpuMapEntry(value[0], value[1]) : default;
        return found;
    }

    public bool Remove(uint cpu) => BpfSyscall.DeleteElem(Handle, &cpu);
}

/// <summary>
/// The AF_XDP sockets of an XSK map (<c>BPF_MAP_TYPE_XSKMAP</c>, 4.18), keyed as the program chooses, usually by receive queue: an XDP program sends a
/// frame to one with <c>bpf_redirect_map</c>. The socket has to be bound to the interface and queue the frame came in on. An entry cannot be read back.
/// </summary>
public sealed unsafe class BpfXskMap
{
    public BpfMapHandle Handle { get; }
    public uint MaxEntries { get; }

    internal BpfXskMap(BpfMapHandle handle, uint maxEntries)
    {
        Handle = handle;
        MaxEntries = maxEntries;
    }

    /// <summary>Puts the bound AF_XDP socket <paramref name="socket"/> is a descriptor of at <paramref name="key"/>.</summary>
    public void Set(uint key, SafeHandle socket)
    {
        using var fd = new BpfFd(socket);
        var value = fd.Value;
        BpfSyscall.UpdateElem(Handle, &key, &value, MapUpdateFlags.Any);
    }

    public bool Remove(uint key) => BpfSyscall.DeleteElem(Handle, &key);
}
