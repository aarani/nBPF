using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Keys an LPM trie cannot have: one without a prefix length first, and one whose data would not be at byte 4.</summary>
[BpfObject]
public static partial class LpmKeys
{
    public struct NoPrefix
    {
        public ulong Address; // the first field is a 64-bit one, not a 32-bit prefix length
        public uint Other;
    }

    public struct Padded
    {
        public uint PrefixLength;
        public ulong Address; // naturally aligned, so at byte 8
    }

    [MaxEntries(4)] static LpmTrieMap<NoPrefix, uint> first;
    [MaxEntries(4)] static LpmTrieMap<Padded, uint> second;
}
