using System.Runtime.CompilerServices;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// The memory of one global-data section of an object (<c>.data</c>, <c>.bss</c>, or the frozen <c>.rodata</c>): a single value of an array map, which every global of
/// the section is part of. Where the kernel allows it (5.5, <c>BPF_F_MMAPABLE</c>) the value is mapped into this process, so a read or a write of a global is a
/// memory access that the program, running in the kernel, sees as it happens and that never touches the globals beside it. Where it does not, the value is read and
/// written back whole through the map syscalls, and a write of one global can undo a write the program made to another between the two.
/// </summary>
internal sealed unsafe class GlobalSection : IDisposable
{
    private readonly BpfMapHandle _handle;
    private readonly byte* _mapped;
    private readonly nuint _mappedLength;
    private readonly object _writer = new();
    private volatile bool _disposed;

    /// <summary>The section's size: the value size of its map.</summary>
    internal int Size { get; }

    /// <summary>True when the section is mapped into this process (its reads and writes are plain memory accesses).</summary>
    internal bool IsMapped => _mapped != null;

    /// <summary>True for a section the host may not write (<c>.rodata</c> is frozen after load).</summary>
    internal bool IsReadOnly { get; }

    internal GlobalSection(BpfMapHandle handle, int size, bool readOnly, bool map)
    {
        _handle = handle;
        Size = size;
        IsReadOnly = readOnly;
        if (map)
        {
            var page = Environment.SystemPageSize;
            _mappedLength = (nuint)((size + page - 1) / page * page);
            _mapped = (byte*)Libc.Mmap(_mappedLength, Libc.PROT_READ | (readOnly ? 0 : Libc.PROT_WRITE), handle.Fd, offset: 0);
        }
    }

    /// <summary>Globals in memory somebody else mapped and unmaps: an object's <c>__arena</c> variables, in its arena.</summary>
    internal GlobalSection(byte* mapped, int size)
    {
        _handle = null!; // every access is to the mapping
        Size = size;
        _mapped = mapped;
    }

    internal T Read<T>(int offset) where T : unmanaged
    {
        CheckRange<T>(offset);
        if (_mapped != null)
            return ReadMapped<T>(_mapped + offset);

        var value = new byte[Size];
        LookupWhole(value);
        return Unsafe.ReadUnaligned<T>(ref value[offset]);
    }

    internal void Write<T>(int offset, T value) where T : unmanaged
    {
        CheckRange<T>(offset);
        if (IsReadOnly)
            throw new InvalidOperationException("This global is read-only: it is in a read-only section (.rodata), which is frozen once the object is loaded. Set it before, with BpfLoadOptions.Constants.");
        if (_mapped != null)
        {
            WriteMapped(_mapped + offset, value);
            return;
        }

        lock (_writer)
        {
            var whole = new byte[Size];
            LookupWhole(whole);
            Unsafe.WriteUnaligned(ref whole[offset], value);
            uint key = 0;
            fixed (byte* bytes = whole)
                BpfSyscall.UpdateElem(_handle, &key, bytes, MapUpdateFlags.Any);
        }
    }

    internal void CheckRange<T>(int offset) where T : unmanaged
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (offset < 0 || offset > Size - sizeof(T))
            throw new ArgumentOutOfRangeException(nameof(offset), $"A {typeof(T).Name} at {offset} is outside the section's {Size} bytes.");
    }

    private void LookupWhole(byte[] into)
    {
        uint key = 0;
        fixed (byte* bytes = into)
            if (!BpfSyscall.LookupElem(_handle, &key, bytes))
                throw new InvalidOperationException("The global-data map has no value at index 0.");
    }

    // Aligned values of 1, 2, 4 and 8 bytes are read and written as single volatile accesses, so a host never sees half of a value the program is writing; anything else is copied.
    private static T ReadMapped<T>(byte* at) where T : unmanaged
    {
        if (((nuint)at & (nuint)(sizeof(T) - 1)) == 0)
        {
            switch (sizeof(T))
            {
                case 1: { var v = Volatile.Read(ref *at); return Unsafe.As<byte, T>(ref v); }
                case 2: { var v = Volatile.Read(ref *(ushort*)at); return Unsafe.As<ushort, T>(ref v); }
                case 4: { var v = Volatile.Read(ref *(uint*)at); return Unsafe.As<uint, T>(ref v); }
                case 8: { var v = Volatile.Read(ref *(ulong*)at); return Unsafe.As<ulong, T>(ref v); }
            }
        }
        return Unsafe.ReadUnaligned<T>(at);
    }

    private static void WriteMapped<T>(byte* at, T value) where T : unmanaged
    {
        if (((nuint)at & (nuint)(sizeof(T) - 1)) == 0)
        {
            switch (sizeof(T))
            {
                case 1: Volatile.Write(ref *at, Unsafe.As<T, byte>(ref value)); return;
                case 2: Volatile.Write(ref *(ushort*)at, Unsafe.As<T, ushort>(ref value)); return;
                case 4: Volatile.Write(ref *(uint*)at, Unsafe.As<T, uint>(ref value)); return;
                case 8: Volatile.Write(ref *(ulong*)at, Unsafe.As<T, ulong>(ref value)); return;
            }
        }
        Unsafe.WriteUnaligned(at, value);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_mapped != null && _mappedLength != 0)
            Libc.Munmap(_mapped, _mappedLength);
    }
}
