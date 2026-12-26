using System.Runtime.InteropServices;

namespace Nbpf.Kernel;

/// <summary>
/// The key of an <see cref="LpmTrieMap{TKey,TValue}"/> for an IPv4 prefix: the kernel's <c>struct bpf_lpm_trie_key</c> (a 32-bit prefix length, then the data) with four bytes of data.
/// For a lookup the prefix length is 32 and <see cref="Address"/> the address to match; for an entry it is the length of the prefix and the address whose first bits are it.
/// The address is the four bytes as they are in a packet, in network order, which is how <c>Packet.TryRead</c> reads them.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct Ipv4LpmKey
{
    public uint PrefixLength;
    public uint Address;
}

/// <summary>
/// The key of an <see cref="LpmTrieMap{TKey,TValue}"/> for an IPv6 prefix: a 32-bit prefix length and the sixteen bytes of the address, as two halves in the order they are in
/// a packet (<see cref="AddressHigh"/> holds the first eight bytes). For a lookup the prefix length is 128; for an entry it is the length of the prefix.
/// Each half is its eight bytes as they are in a packet, in network order, which is how <c>Packet.TryRead</c> and <c>MemoryMarshal.Read</c> read them,
/// and not the number those bytes spell.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct Ipv6LpmKey
{
    public uint PrefixLength;
    public ulong AddressHigh;
    public ulong AddressLow;
}
