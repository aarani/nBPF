using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>A walk over a map's keys (BPF_MAP_GET_NEXT_KEY).</summary>
internal static unsafe class BpfKeys
{
    internal static IEnumerable<TKey> Of<TKey>(BpfMapHandle map) where TKey : unmanaged
    {
        for (var more = Next(map, default(TKey), first: true, out var key); more; more = Next(map, key, first: false, out key))
            yield return key;
    }

    private static bool Next<TKey>(BpfMapHandle map, TKey previous, bool first, out TKey next) where TKey : unmanaged
    {
        fixed (TKey* into = &next)
            return BpfSyscall.GetNextKey(map, first ? null : &previous, into);
    }
}
