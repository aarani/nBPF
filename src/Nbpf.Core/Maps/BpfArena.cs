using System.Runtime.CompilerServices;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// The memory of an arena map (<c>BPF_MAP_TYPE_ARENA</c>, 6.9): pages shared between this process and the programs of an object, which address them with
/// pointers that are the same on both sides. From <see cref="ObjectFile.BpfObjectMap.AsArena"/>.
///
/// <para>The whole arena is mapped when the object loads. A page is allocated when the program asks for it (<c>bpf_arena_alloc_pages</c>) or when this
/// process first touches it, unless the map was made with <c>BPF_F_SEGV_ON_FAULT</c>, in which case touching a page that nothing allocated ends the
/// process.</para>
/// </summary>
public sealed unsafe class BpfArena : IDisposable
{
    private readonly byte* _base;
    private readonly nuint _length;
    private volatile bool _disposed;

    private BpfArena(byte* at, nuint length)
    {
        _base = at;
        _length = length;
    }

    /// <summary>Where the arena starts, in this process and in the pointers the programs hold.</summary>
    public ulong Address => (ulong)_base;

    /// <summary>The arena's size in bytes: its map's <c>max_entries</c> pages.</summary>
    public ulong Length => _length;

    internal static BpfArena Map(BpfMapHandle handle, uint pages, ulong userAddress)
    {
        var length = (nuint)pages * (nuint)Environment.SystemPageSize;
        // Mapping it is what tells the kernel where the arena is in user space, which has to be settled before a program that uses it is loaded.
        var at = (byte*)Libc.Mmap(length, Libc.PROT_READ | Libc.PROT_WRITE, handle.Fd, offset: 0, address: (void*)userAddress);
        return new BpfArena(at, length);
    }

    /// <summary>The value at <paramref name="pointer"/>, an arena pointer as a program stored it in a map, a global or the arena itself.</summary>
    public ref T Ref<T>(ulong pointer) where T : unmanaged => ref Unsafe.AsRef<T>(At(pointer, (ulong)sizeof(T)));

    /// <summary><paramref name="count"/> values starting at <paramref name="pointer"/>.</summary>
    public Span<T> Span<T>(ulong pointer, int count) where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return new Span<T>(At(pointer, (ulong)count * (ulong)sizeof(T)), count);
    }

    private byte* At(ulong pointer, ulong size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        // A program's pointer can be the whole address or its lower half; an arena is at most 4 GB, so the lower half says where in it.
        ulong offset = unchecked((uint)(pointer - Address));
        if (offset + size > _length)
            throw new ArgumentOutOfRangeException(nameof(pointer), $"0x{pointer:x} ({size} bytes) is not inside the arena's {_length} bytes.");
        return _base + offset;
    }

    /// <summary>Unmaps the arena. An object disposes its own; a reference or span from it must not be used afterwards.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Libc.Munmap(_base, _length);
    }
}
