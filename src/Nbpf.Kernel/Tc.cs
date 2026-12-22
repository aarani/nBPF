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

    /// <summary>A bounds-checked cursor over the packet, from its Ethernet header: the safe way to read it. The same cursor an XDP program has.</summary>
    [ContextPacket(ContextPacketPart.Cursor, 76, 4)]
    public Packet Packet => new(_frame);

    /// <summary>
    /// <c>ctx-&gt;data</c>, the escape hatch for <c>unsafe</c> code that wants raw pointer arithmetic. It lowers to the same code as <see cref="Packet"/>. On the host the
    /// frame must not move while the pointer is in use.
    /// </summary>
    [ContextPacket(ContextPacketPart.Start, 76, 4)]
    public unsafe byte* Data => (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(
        ref System.Runtime.InteropServices.MemoryMarshal.GetReference(_frame));

    /// <summary><c>ctx-&gt;data_end</c>: one past the last byte of the packet.</summary>
    [ContextPacket(ContextPacketPart.End, 76, 4)]
    public unsafe byte* DataEnd => Data + _frame.Length;
}
