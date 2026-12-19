using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Nbpf.Kernel;

/// <summary>
/// A bounds-checked cursor over packet bytes. <c>TryRead</c> copies a header out of the
/// packet if it is entirely there; <c>RefAt</c> reads in place. The compiler lowers
/// both to a comparison against <c>data_end</c> placed right next to the access it
/// guards, which is the shape the verifier accepts.
/// </summary>
public readonly ref struct Packet
{
    private readonly Span<byte> _bytes;

    internal Packet(Span<byte> bytes) => _bytes = bytes;

    /// <summary>The number of bytes in the packet.</summary>
    public int Length => _bytes.Length;

    /// <summary>True when a <typeparamref name="T"/> fits at <paramref name="offset"/>.</summary>
    public bool Has<T>(int offset) where T : unmanaged =>
        offset >= 0 && offset <= _bytes.Length - Unsafe.SizeOf<T>();

    /// <summary>Reads a <typeparamref name="T"/> from the start of the packet, if it is all there.</summary>
    public bool TryRead<T>(out T value) where T : unmanaged => TryRead(0, out value);

    /// <summary>Reads a <typeparamref name="T"/> at <paramref name="offset"/>, if it is all there.</summary>
    public bool TryRead<T>(int offset, out T value) where T : unmanaged
    {
        if (Has<T>(offset))
        {
            value = MemoryMarshal.Read<T>(_bytes.Slice(offset));
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// A reference to the <typeparamref name="T"/> at <paramref name="offset"/>, for in-place
    /// reads and writes. The compiler will require a dominating <see cref="Has{T}"/> check;
    /// on the host an out-of-range offset throws.
    /// </summary>
    public ref T RefAt<T>(int offset) where T : unmanaged =>
        ref MemoryMarshal.AsRef<T>(_bytes.Slice(offset, Unsafe.SizeOf<T>()));
}
