namespace Nbpf.Kernel;

/// <summary>What a traffic control classifier returns (<c>TC_ACT_*</c> of the kernel's <c>pkt_cls.h</c>).</summary>
public enum TcAction
{
    /// <summary>Not decided: the next classifier of the chain looks at the packet (<c>TC_ACT_UNSPEC</c>).</summary>
    Unspec = -1,

    /// <summary>Let the packet through (<c>TC_ACT_OK</c>).</summary>
    Ok = 0,

    /// <summary>Start the classification again from the first classifier (<c>TC_ACT_RECLASSIFY</c>).</summary>
    Reclassify = 1,

    /// <summary>Drop the packet (<c>TC_ACT_SHOT</c>).</summary>
    Shot = 2,

    /// <summary>Continue with the next action in the pipeline (<c>TC_ACT_PIPE</c>).</summary>
    Pipe = 3,

    /// <summary>The program took the packet: the kernel does not touch it again (<c>TC_ACT_STOLEN</c>).</summary>
    Stolen = 4,

    /// <summary>The packet was queued (<c>TC_ACT_QUEUED</c>).</summary>
    Queued = 5,

    /// <summary>Run the action again (<c>TC_ACT_REPEAT</c>).</summary>
    Repeat = 6,

    /// <summary>The packet is redirected, by <c>bpf_redirect</c> or one of its relatives (<c>TC_ACT_REDIRECT</c>).</summary>
    Redirect = 7,
}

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
