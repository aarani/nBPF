namespace Nbpf.Kernel;

// TcAction, what a traffic control classifier returns, is generated from the kernel's headers: KernelConstants.g.cs.

/// <summary>
/// The context of a traffic control program, passed by value. In compiled code it is the program's R1 pointer (<c>struct __sk_buff *</c>) and
/// nothing else. On the host it wraps a frame, so code that only parses packets can run in an ordinary test.
/// </summary>
public readonly ref partial struct SkBuffContext
{
    private readonly Span<byte> _frame;

    /// <summary>Wraps a frame for host-side use.</summary>
    public SkBuffContext(Span<byte> frame) => _frame = frame;

    // The members of the packet and of the metadata before it are declared in Contexts.g.cs, with their offsets; here is what they are on the host.

    /// <summary>A bounds-checked cursor over the packet, from its Ethernet header: the safe way to read it. The same cursor an XDP program has.</summary>
    public partial Packet Packet => new(_frame);

    /// <summary>
    /// <c>ctx-&gt;data</c>, the escape hatch for <c>unsafe</c> code that wants raw pointer arithmetic. It lowers to the same code as <see cref="Packet"/>. On the host the
    /// frame must not move while the pointer is in use.
    /// </summary>
    public unsafe partial byte* Data => (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(
        ref System.Runtime.InteropServices.MemoryMarshal.GetReference(_frame));

    /// <summary><c>ctx-&gt;data_end</c>: one past the last byte of the packet.</summary>
    public unsafe partial byte* DataEnd => Data + _frame.Length;

    // A frame on the host has no metadata: it is empty, and ends where the packet starts.
    public partial Packet Metadata => new(default);

    public unsafe partial byte* DataMeta => Data;
}
