using System.Buffers.Binary;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary><c>enum bpf_stack_build_id_status</c>: what a frame of a build id stack is.</summary>
public enum BpfStackBuildIdStatus
{
    /// <summary>No frame: the stack ends before this one.</summary>
    Empty = 0,

    /// <summary>A file's build id and an offset in the file.</summary>
    Valid = 1,

    /// <summary>The kernel could not find the file: an instruction pointer only.</summary>
    Ip = 2,
}

/// <summary>A frame of a user stack recorded with build ids (<c>BPF_F_STACK_BUILD_ID</c>): which binary, and where in it.</summary>
/// <param name="Status">Which of the other two mean something.</param>
/// <param name="BuildId">The binary's 20-byte build id.</param>
/// <param name="OffsetOrIp">The offset in the file (<see cref="BpfStackBuildIdStatus.Valid"/>) or the instruction pointer (<see cref="BpfStackBuildIdStatus.Ip"/>).</param>
public readonly record struct BpfStackFrame(BpfStackBuildIdStatus Status, byte[] BuildId, ulong OffsetOrIp);

/// <summary>
/// The stacks of a stack trace map (<c>BPF_MAP_TYPE_STACK_TRACE</c>): what <c>bpf_get_stackid</c> saved, by the id it returned. The innermost frame is
/// first.
/// </summary>
public sealed unsafe class BpfStackTraceMap
{
    private const uint BuildIdFlag = 1u << 5; // BPF_F_STACK_BUILD_ID
    private const int BuildIdFrameSize = 32;  // struct bpf_stack_build_id: s32 status, u8 build_id[20], u64 offset or ip

    public BpfMapHandle Handle { get; }
    public uint MaxEntries { get; }

    /// <summary>The most frames a stack of this map holds.</summary>
    public int Depth { get; }

    /// <summary>True for a map made with <c>BPF_F_STACK_BUILD_ID</c>, whose stacks are read with <see cref="TryGetBuildIdStack"/>.</summary>
    public bool HasBuildIds { get; }

    private readonly int _valueSize;

    internal BpfStackTraceMap(BpfMapHandle handle, uint valueSize, uint flags, uint maxEntries)
    {
        Handle = handle;
        MaxEntries = maxEntries;
        _valueSize = (int)valueSize;
        HasBuildIds = (flags & BuildIdFlag) != 0;
        Depth = _valueSize / (HasBuildIds ? BuildIdFrameSize : sizeof(ulong));
    }

    /// <summary>The instruction pointers of the stack <paramref name="stackId"/>; false when the map has none (a negative id is the helper's error).</summary>
    public bool TryGetStack(long stackId, out ulong[] instructionPointers)
    {
        if (HasBuildIds)
            throw new InvalidOperationException("This map records build ids: use TryGetBuildIdStack.");

        instructionPointers = [];
        if (Lookup(stackId) is not { } value)
            return false;

        var frames = new List<ulong>(Depth);
        for (var i = 0; i < Depth; i++)
        {
            var ip = BinaryPrimitives.ReadUInt64LittleEndian(value.AsSpan(i * sizeof(ulong)));
            if (ip == 0)
                break;
            frames.Add(ip);
        }

        instructionPointers = frames.ToArray();
        return true;
    }

    /// <summary>The frames of the user stack <paramref name="stackId"/> of a map that records build ids; false when the map has none.</summary>
    public bool TryGetBuildIdStack(long stackId, out BpfStackFrame[] frames)
    {
        if (!HasBuildIds)
            throw new InvalidOperationException("This map records instruction pointers: use TryGetStack.");

        frames = [];
        if (Lookup(stackId) is not { } value)
            return false;

        var found = new List<BpfStackFrame>(Depth);
        for (var i = 0; i < Depth; i++)
        {
            var frame = value.AsSpan(i * BuildIdFrameSize, BuildIdFrameSize);
            var status = (BpfStackBuildIdStatus)BinaryPrimitives.ReadInt32LittleEndian(frame);
            if (status == BpfStackBuildIdStatus.Empty)
                break;
            found.Add(new BpfStackFrame(status, frame.Slice(4, 20).ToArray(), BinaryPrimitives.ReadUInt64LittleEndian(frame[24..])));
        }

        frames = found.ToArray();
        return true;
    }

    /// <summary>Removes a stack, so that its id can be given to another; false when the map has none.</summary>
    public bool Remove(long stackId)
    {
        if (stackId is < 0 or > uint.MaxValue)
            return false;
        var id = (uint)stackId;
        return BpfSyscall.DeleteElem(Handle, &id);
    }

    /// <summary>The ids of the stacks the map holds.</summary>
    public IEnumerable<uint> StackIds => BpfKeys.Of<uint>(Handle);

    private byte[]? Lookup(long stackId)
    {
        if (stackId is < 0 or > uint.MaxValue)
            return null;
        var id = (uint)stackId;
        var value = new byte[_valueSize];
        fixed (byte* bytes = value)
            return BpfSyscall.LookupElem(Handle, &id, bytes) ? value : null;
    }
}
