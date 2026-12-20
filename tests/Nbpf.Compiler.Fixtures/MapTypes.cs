using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The maps indexed by a key that are not a plain array or hash. Each packet's first byte is a key, and the program counts it in every map: <c>perCpuArray</c> (slot 0 only,
/// counted for every packet), the hash maps <c>plain</c> (a <c>HashMap</c>, which refuses a new key when it is full), <c>lru</c> (an LRU hash, which makes room), and the per-CPU
/// ones <c>perCpuHash</c> and <c>lruPerCpu</c>. A key's first update stores a 1, and every later packet adds 1 to the copy of the CPU it ran on.
/// </summary>
[BpfObject]
public static partial class MapTypes
{
    [MaxEntries(4)] static PerCpuArrayMap<uint, ulong> perCpuArray;
    [MaxEntries(4)] static HashMap<uint, ulong> plain;
    [MaxEntries(4)] static LruHashMap<uint, ulong> lru;
    [MaxEntries(8)] static PerCpuHashMap<uint, ulong> perCpuHash;
    [MaxEntries(4)] static LruPerCpuHashMap<uint, ulong> lruPerCpu;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte first))
            return XdpAction.Pass;

        uint key = first;
        ulong one = 1;

        var total = perCpuArray.Lookup(0);
        if (!total.IsNull)
            total.Value += 1;

        var inPlain = plain.Lookup(key);
        if (inPlain.IsNull)
            plain.Update(key, in one);
        else
            inPlain.Value += 1;

        var inLru = lru.Lookup(key);
        if (inLru.IsNull)
            lru.Update(key, in one);
        else
            inLru.Value += 1;

        var inPerCpu = perCpuHash.Lookup(key);
        if (inPerCpu.IsNull)
            perCpuHash.Update(key, in one);
        else
            inPerCpu.Value += 1;

        var inLruPerCpu = lruPerCpu.Lookup(key);
        if (inLruPerCpu.IsNull)
            lruPerCpu.Update(key, in one);
        else
            inLruPerCpu.Value += 1;

        return XdpAction.Drop;
    }
}
