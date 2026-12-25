using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>What the kernel says of a BTF that is loaded in it (<c>struct bpf_btf_info</c>): a program's or map's, a module's, or the kernel's own.</summary>
public sealed record BpfBtfInfo
{
    private const int NameRoom = 64;

    /// <summary>The BTF's id.</summary>
    public required uint Id { get; init; }

    /// <summary>The size of its data, in bytes.</summary>
    public required uint Size { get; init; }

    /// <summary>"vmlinux" or a module's name, for the BTF of the kernel's; empty for one a process loaded (5.11).</summary>
    public string Name { get; init; } = "";

    /// <summary>True for the BTF of the kernel or a module (5.11).</summary>
    public bool IsKernel { get; init; }

    /// <summary>The ids of the BTF there is now (needs CAP_SYS_ADMIN, Linux 5.4).</summary>
    public static IReadOnlyList<uint> ListIds() => KernelObjects.ListIds(KernelObjects.Btf);

    /// <summary>What the kernel says of every BTF there is now, in the order of their ids (needs CAP_SYS_ADMIN, Linux 5.4).</summary>
    public static IReadOnlyList<BpfBtfInfo> List() => KernelObjects.List(KernelObjects.Btf, () => new BpfBtfHandle(), Read);

    /// <summary>Opens the BTF with id <paramref name="id"/> (needs CAP_SYS_ADMIN, Linux 4.18). Disposing the handle gives up this process's hold.</summary>
    public static BpfBtfHandle OpenById(uint id) => KernelObjects.Open(KernelObjects.Btf, id, new BpfBtfHandle());

    /// <summary>What the kernel says of the BTF <paramref name="handle"/> is an fd of.</summary>
    public static unsafe BpfBtfInfo Read(BpfBtfHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        var info = new KernelBtfInfo();
        int filled = KernelObjects.ReadInfo(handle, ref info);
        string name = "";
        // A kernel before 5.11 has a shorter structure, with no room for a name.
        if (filled >= sizeof(KernelBtfInfo))
        {
            var buffer = stackalloc byte[NameRoom];
            var request = new KernelBtfInfo { Name = (ulong)buffer, NameLen = NameRoom };
            KernelObjects.ReadInfoInto(handle, ref request, filled);
            name = ObjectInfo.Name(new ReadOnlySpan<byte>(buffer, NameRoom));
        }

        return new BpfBtfInfo { Id = info.Id, Size = info.BtfSize, Name = name, IsKernel = info.KernelBtf != 0 };
    }

    /// <summary>The BTF itself, which <c>Nbpf.Btf.BtfReader</c> reads (a module's refers to the kernel's).</summary>
    public static unsafe byte[] ReadData(BpfBtfHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        var info = new KernelBtfInfo();
        int filled = KernelObjects.ReadInfo(handle, ref info);
        var data = new byte[info.BtfSize];
        fixed (byte* into = data)
        {
            var request = new KernelBtfInfo { Btf = (ulong)into, BtfSize = info.BtfSize };
            KernelObjects.ReadInfoInto(handle, ref request, filled);
        }

        return data;
    }
}
