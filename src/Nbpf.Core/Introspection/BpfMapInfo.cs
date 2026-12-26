using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core
{
    /// <summary>
    /// What the kernel says of a map (<c>struct bpf_map_info</c>, what <c>bpftool map show</c> prints). A field the kernel does not have yet is zero.
    /// </summary>
    public sealed record BpfMapInfo
    {
        /// <summary>The map's id.</summary>
        public required uint Id { get; init; }

        public required BpfMapType Type { get; init; }

        /// <summary>The name it was created with, at most 15 characters; empty if none.</summary>
        public required string Name { get; init; }

        public required uint KeySize { get; init; }

        public required uint ValueSize { get; init; }

        public required uint MaxEntries { get; init; }

        /// <summary>The <c>map_flags</c> it was created with.</summary>
        public uint Flags { get; init; }

        /// <summary>Bloom filter: the number of hashes; arena: the address in user space (5.16).</summary>
        public ulong MapExtra { get; init; }

        /// <summary>The interface it is offloaded to, 0 for none.</summary>
        public int InterfaceIndex { get; init; }

        /// <summary>The id of the BTF that describes its keys and values (4.18), 0 for none.</summary>
        public uint BtfId { get; init; }

        public uint BtfKeyTypeId { get; init; }

        public uint BtfValueTypeId { get; init; }

        /// <summary>For a struct_ops map, the id of the kernel's type of its value (5.6).</summary>
        public uint BtfVmlinuxValueTypeId { get; init; }

        internal static unsafe BpfMapInfo Read(BpfMapHandle handle)
        {
            var info = new KernelMapInfo();
            KernelObjects.ReadInfo(handle, ref info);
            return new BpfMapInfo
            {
                Id = info.Id,
                Type = (BpfMapType)info.Type,
                Name = ObjectInfo.Name(new ReadOnlySpan<byte>(info.Name, 16)),
                KeySize = info.KeySize,
                ValueSize = info.ValueSize,
                MaxEntries = info.MaxEntries,
                Flags = info.MapFlags,
                MapExtra = info.MapExtra,
                InterfaceIndex = (int)info.Ifindex,
                BtfId = info.BtfId,
                BtfKeyTypeId = info.BtfKeyTypeId,
                BtfValueTypeId = info.BtfValueTypeId,
                BtfVmlinuxValueTypeId = info.BtfVmlinuxValueTypeId,
            };
        }
    }
}

namespace Nbpf.Core.ObjectFile
{
    public sealed partial class BpfObjectMap
    {
        /// <summary>What the kernel says of this map.</summary>
        public BpfMapInfo GetInfo() => BpfMapInfo.Read(Handle);

        /// <summary>The ids of the maps there are now, of anyone (needs CAP_SYS_ADMIN).</summary>
        public static IReadOnlyList<uint> ListIds() => KernelObjects.ListIds(KernelObjects.Maps);

        /// <summary>What the kernel says of every map there is now, of anyone, in the order of their ids (needs CAP_SYS_ADMIN).</summary>
        public static IReadOnlyList<BpfMapInfo> List() =>
            KernelObjects.List(KernelObjects.Maps, () => new BpfMapHandle(), BpfMapInfo.Read);

        /// <summary>
        /// Opens the map with id <paramref name="id"/> (needs CAP_SYS_ADMIN), with its type and sizes as the kernel has them, as <see cref="Open(string, BpfMapAccess)"/> does
        /// a pinned one. Dispose it to close the map's fd.
        /// </summary>
        public static BpfObjectMap OpenById(uint id, BpfMapAccess access = BpfMapAccess.ReadWrite)
        {
            if (!Enum.IsDefined(access))
                throw new ArgumentOutOfRangeException(nameof(access), access, "Not a map access.");
            var handle = KernelObjects.Open(KernelObjects.Maps, id, new BpfMapHandle(), (uint)access);
            handle.Access = access;
            return Adopt(handle, pinnedPath: null);
        }
    }
}
