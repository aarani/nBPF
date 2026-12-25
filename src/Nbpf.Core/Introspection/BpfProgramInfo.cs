using System.Buffers.Binary;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// What the kernel says of a loaded program (<c>struct bpf_prog_info</c>, what <c>bpftool prog show</c> prints). A field the kernel does not have yet
/// is zero.
/// </summary>
public sealed record BpfProgramInfo
{
    /// <summary>The program's id.</summary>
    public required uint Id { get; init; }

    public required BpfProgType Type { get; init; }

    /// <summary>The name it was loaded with, at most 15 characters; empty if none.</summary>
    public required string Name { get; init; }

    /// <summary>The hash of its instructions, 16 hex digits, as <c>bpftool</c> shows it.</summary>
    public required string Tag { get; init; }

    /// <summary>When it was loaded, in time since the machine booted (4.15).</summary>
    public TimeSpan LoadedAfterBoot { get; init; }

    /// <summary>The user id of the process that loaded it (4.15).</summary>
    public uint CreatedByUserId { get; init; }

    /// <summary>The ids of the maps it uses (4.15).</summary>
    public IReadOnlyList<uint> MapIds { get; init; } = [];

    /// <summary>The interface it is offloaded to, 0 for none.</summary>
    public int InterfaceIndex { get; init; }

    public bool GplCompatible { get; init; }

    /// <summary>The length of the instructions after the verifier's rewriting, in bytes.</summary>
    public uint XlatedLength { get; init; }

    /// <summary>The length of the machine code, in bytes; 0 where the JIT is off.</summary>
    public uint JitedLength { get; init; }

    /// <summary>The id of the BTF it was loaded with (5.0), 0 for none.</summary>
    public uint BtfId { get; init; }

    /// <summary>For a program of a kernel function (fentry, LSM and the rest), the function's type id in the BTF it was found in (5.5).</summary>
    public uint AttachBtfId { get; init; }

    /// <summary>The id of the BTF, or the program, <see cref="AttachBtfId"/> is in; 0 for the kernel's own.</summary>
    public uint AttachBtfObjectId { get; init; }

    /// <summary>How many instructions the verifier walked (5.16).</summary>
    public uint VerifiedInstructions { get; init; }

    /// <summary>The time it has run, while run statistics are on (<c>kernel.bpf_stats_enabled</c>, 5.1).</summary>
    public TimeSpan RunTime { get; init; }

    /// <summary>How often it has run, while run statistics are on.</summary>
    public ulong RunCount { get; init; }

    /// <summary>How often it did not run because it was running already on the CPU (5.12).</summary>
    public ulong RecursionMisses { get; init; }

    internal static unsafe BpfProgramInfo Read(BpfProgHandle handle)
    {
        var info = new KernelProgInfo();
        int filled = KernelObjects.ReadInfo(handle, ref info);

        // The kernel counts the maps first and copies their ids into room of the caller's.
        var maps = info.NrMapIds == 0 ? [] : new uint[info.NrMapIds];
        if (maps.Length > 0)
        {
            fixed (uint* ids = maps)
            {
                var request = new KernelProgInfo { NrMapIds = (uint)maps.Length, MapIds = (ulong)ids };
                KernelObjects.ReadInfoInto(handle, ref request, filled);
                if (request.NrMapIds < maps.Length)
                    maps = maps[..(int)request.NrMapIds];
            }
        }

        return new BpfProgramInfo
        {
            Id = info.Id,
            Type = (BpfProgType)info.Type,
            Name = ObjectInfo.Name(new ReadOnlySpan<byte>(info.Name, 16)),
            Tag = Convert.ToHexStringLower(new ReadOnlySpan<byte>(info.Tag, 8)),
            LoadedAfterBoot = Nanoseconds(info.LoadTime),
            CreatedByUserId = info.CreatedByUid,
            MapIds = maps,
            InterfaceIndex = (int)info.Ifindex,
            GplCompatible = info.GplCompatible,
            XlatedLength = info.XlatedProgLen,
            JitedLength = info.JitedProgLen,
            BtfId = info.BtfId,
            AttachBtfId = info.AttachBtfId,
            AttachBtfObjectId = info.AttachBtfObjId,
            VerifiedInstructions = info.VerifiedInsns,
            RunTime = Nanoseconds(info.RunTimeNs),
            RunCount = info.RunCnt,
            RecursionMisses = info.RecursionMisses,
        };
    }

    private static TimeSpan Nanoseconds(ulong nanoseconds) => TimeSpan.FromTicks((long)(nanoseconds / (ulong)TimeSpan.NanosecondsPerTick));
}

public sealed partial class BpfProgram
{
    /// <summary>What the kernel says of this program.</summary>
    public BpfProgramInfo GetInfo() => BpfProgramInfo.Read(Handle);

    /// <summary>The ids of the programs loaded now, by anyone (needs CAP_SYS_ADMIN).</summary>
    public static IReadOnlyList<uint> ListIds() => KernelObjects.ListIds(KernelObjects.Programs);

    /// <summary>What the kernel says of every program loaded now, by anyone, in the order of their ids (needs CAP_SYS_ADMIN).</summary>
    public static IReadOnlyList<BpfProgramInfo> List() =>
        KernelObjects.List(KernelObjects.Programs, () => new BpfProgHandle(), BpfProgramInfo.Read);

    /// <summary>
    /// Opens the loaded program with id <paramref name="id"/> (needs CAP_SYS_ADMIN), for attaching, test-running or putting in a program array. As for a
    /// program opened from a pin (<see cref="Open"/>), pass the <paramref name="sectionName"/> it came from where what it was loaded for matters.
    /// Disposing it gives up this process's hold, and does not unload the program.
    /// </summary>
    /// <exception cref="ArgumentException">The section is one of another program type than the program's.</exception>
    public static BpfProgram OpenById(uint id, string? sectionName = null) =>
        FromHandle(KernelObjects.Open(KernelObjects.Programs, id, new BpfProgHandle()), sectionName, $"The program with id {id}");
}
