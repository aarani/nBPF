using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// The key and value sizes the kernel does not create a map with, from each map type's <c>map_alloc_check</c> or <c>map_alloc</c> (<c>kernel/bpf/*.c</c>,
/// <c>net/core/sock_map.c</c>), so that an object with one is refused at compile time and not as it loads. Sizes the types fix (4-byte indexes, the 4 or 8
/// bytes of a redirect map's value) are <see cref="MapSurface"/>'s. The limits that depend on the page size are those of x86_64, the architecture the
/// supported kernels are tested on (KERNELS.md).
/// </summary>
internal static class MapLimits
{
    /// <summary><c>KMALLOC_MAX_SIZE</c>.</summary>
    internal const int KmallocMax = 4 << 20;

    /// <summary><c>PCPU_MIN_UNIT_SIZE</c>, which bounds a per-CPU value.</summary>
    internal const int PerCpuValueMax = 32 << 10;

    /// <summary><c>sizeof(struct htab_elem)</c>: a hash map's key and value and this stay under <see cref="KmallocMax"/>.</summary>
    internal const int HashElementHeader = 48;

    /// <summary><c>BPF_LOCAL_STORAGE_MAX_VALUE_SIZE</c>: <c>U16_MAX</c> less <c>sizeof(struct bpf_local_storage_elem)</c>.</summary>
    internal const int LocalStorageValueMax = ushort.MaxValue - 128;

    /// <summary><c>MAX_BPF_STACK</c>, which bounds a sockhash's key.</summary>
    internal const int SockHashKeyMax = 512;

    /// <summary>A trie's key is a 4-byte prefix length and up to <c>LPM_DATA_SIZE_MAX</c> bytes of data (and at least one, which the key's layout makes sure of).</summary>
    internal const int LpmKeyMax = 4 + 256;

    /// <summary>6.0 let an array's value be as large as an <c>int</c>; before it, <see cref="KmallocMax"/>.</summary>
    private static readonly KernelVersion LargeArrayValues = new(6, 0);

    /// <summary>6.13 took the <c>rcu_head</c> out of <c>struct lpm_trie_node</c>, which leaves a value 16 bytes more.</summary>
    private static readonly KernelVersion SmallTrieNodes = new(6, 13);

    /// <summary><c>LPM_VAL_SIZE_MAX</c>.</summary>
    internal static int LpmValueMax(KernelVersion target) => KmallocMax - 256 - (target < SmallTrieNodes ? 40 : 24);

    internal static void Check(BpfObjectModel model, KernelVersion target, DiagnosticBag diagnostics)
    {
        foreach (var map in model.Maps)
        {
            var member = $"{model.Type.FullName}.{map.Name}";
            for (var at = map; at is not null; at = at.Inner)
            {
                if (Refusal(at, target) is { } refusal)
                    diagnostics.Error(DiagnosticCodes.UnsupportedType, $"map '{map.Name}'{(at == map ? "" : ", each of whose inner maps,")} {refusal}", null, member);
            }
        }
    }

    /// <summary>What a message says of the map's sizes when the kernel would not create it, or null.</summary>
    private static string? Refusal(MapInfo map, KernelVersion target)
    {
        // A type with no layout has a message of its own where it is used.
        long? key = !map.HasKey ? null : map.KeyBytes > 0 ? map.KeyBytes : TypeLayouts.Of(map.Key, out _)?.Size;
        long? value = !map.HasValue ? null : map.ValueBytes > 0 ? map.ValueBytes : TypeLayouts.Of(map.Value, out _)?.Size;

        string? KeyOver(long most, string why) => key > most ? $"has keys of {key} bytes: {why} takes at most {most}." : null;
        string? ValueOver(long most, string why) => value > most ? $"has values of {value} bytes: {why} takes at most {most}." : null;

        // The key and the value of a hash map share one element; a map of maps holds the 4 bytes of a map's fd.
        string? HashElement(long valueSize) => key + valueSize >= KmallocMax - HashElementHeader
            ? $"has keys of {key} bytes and values of {valueSize}: the kernel takes less than {KmallocMax - HashElementHeader} bytes of the two together."
            : null;

        // A per-CPU value is rounded up to 8 bytes before it is compared with the limit.
        string? PerCpu() => value is { } size && (size + 7) / 8 * 8 > PerCpuValueMax
            ? $"has values of {size} bytes: a per-CPU value is at most {PerCpuValueMax}."
            : null;

        return map.Kind switch
        {
            MapKind.Hash or MapKind.LruHash => HashElement(value ?? 0),
            MapKind.HashOfMaps => HashElement(4),
            MapKind.PerCpuHash or MapKind.LruPerCpuHash => HashElement(value ?? 0) ?? PerCpu(),
            MapKind.Array when target < LargeArrayValues => ValueOver(KmallocMax, $"an array on a kernel before {LargeArrayValues} (--target-kernel {target})"),
            MapKind.PerCpuArray => PerCpu(),
            MapKind.Queue or MapKind.Stack => ValueOver(KmallocMax, "a queue or a stack"),
            MapKind.BloomFilter => ValueOver(KmallocMax, "a bloom filter"),
            MapKind.LpmTrie => KeyOver(LpmKeyMax, "a trie") ?? ValueOver(LpmValueMax(target), $"a trie on the target kernel ({target})"),
            MapKind.SockHash => KeyOver(SockHashKeyMax, "a sockhash"),
            MapKind.SkStorage or MapKind.InodeStorage or MapKind.TaskStorage or MapKind.CgrpStorage or MapKind.CgroupStorage => ValueOver(LocalStorageValueMax, "a storage map"),
            MapKind.PerCpuCgroupStorage => ValueOver(PerCpuValueMax, "a per-CPU storage map"),
            _ => null,
        };
    }
}
