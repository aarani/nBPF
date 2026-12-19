namespace Nbpf.Kernel;

/// <summary>What an XDP program returns (<c>enum xdp_action</c>).</summary>
public enum XdpAction
{
    Aborted = 0,
    Drop = 1,
    Pass = 2,
    Tx = 3,
    Redirect = 4,
}

/// <summary>
/// The XDP context, passed by value. In compiled code it is the program's R1 pointer
/// (<c>struct xdp_md *</c>) and nothing else. On the host it wraps a frame, so code
/// that only parses packets can run in an ordinary test.
/// </summary>
public readonly ref struct XdpContext
{
    private readonly Span<byte> _frame;

    /// <summary>Wraps a frame for host-side use.</summary>
    public XdpContext(Span<byte> frame) => _frame = frame;

    /// <summary>A bounds-checked cursor over the frame: the safe way to read a packet.</summary>
    public Packet Packet => new(_frame);

    /// <summary>
    /// <c>ctx-&gt;data</c>, the escape hatch for <c>unsafe</c> code that wants raw pointer
    /// arithmetic. It lowers to the same code as <see cref="Packet"/>. On the host the
    /// frame must not move while the pointer is in use.
    /// </summary>
    public unsafe byte* Data => (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(
        ref System.Runtime.InteropServices.MemoryMarshal.GetReference(_frame));

    /// <summary><c>ctx-&gt;data_end</c>: one past the last byte of the frame.</summary>
    public unsafe byte* DataEnd => Data + _frame.Length;
}
