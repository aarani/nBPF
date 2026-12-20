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
    public Packet Packet => new(_frame);
}
