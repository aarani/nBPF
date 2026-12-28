using System.Net;
using System.Net.Sockets;

namespace Nbpf.Testing;

/// <summary>How an XDP program is run.</summary>
public sealed record XdpRunOptions
{
    /// <summary>How many times to run it, each on the packet as the run before left it; the result is the last run's.</summary>
    public int Repeat { get; init; } = 1;

    /// <summary>The interface the packet appears to come in on (<c>ctx-&gt;ingress_ifindex</c>); 0 is loopback. Needs Linux 5.15.</summary>
    public uint IngressIfindex { get; init; }

    /// <summary>The queue of that interface (<c>ctx-&gt;rx_queue_index</c>), which needs <see cref="IngressIfindex"/> too.</summary>
    public uint RxQueueIndex { get; init; }

    /// <summary>Metadata in front of the packet (<c>ctx-&gt;data_meta</c> to <c>ctx-&gt;data</c>): a multiple of four bytes, at most 216. Needs Linux 5.15.</summary>
    public ReadOnlyMemory<byte> Metadata { get; init; }

    /// <summary>
    /// Sends each packet on as the program says (transmitted, redirected, passed up the stack) instead of handing it back, <see cref="Repeat"/> times
    /// (<c>BPF_F_TEST_XDP_LIVE_FRAMES</c>, Linux 5.18): the result then has no packet and no verdict.
    /// </summary>
    public bool LiveFrames { get; init; }

    /// <summary>With <see cref="LiveFrames"/>, how many frames are sent at a time; 0 is the kernel's choice (64).</summary>
    public int BatchSize { get; init; }
}

/// <summary>
/// The fields of <c>struct __sk_buff</c> that a test run takes and gives back. What a kernel does not take it refuses with EINVAL: before 5.10 it takes fewer
/// than these (5.4 takes <see cref="Priority"/> and <see cref="Cb"/>).
/// </summary>
public sealed record SkbContext
{
    private readonly uint[] _cb = new uint[5];

    public uint Mark { get; init; }

    public uint Priority { get; init; }

    public uint IngressIfindex { get; init; }

    /// <summary>The interface of the packet; 0 is loopback. An index above 1 names an interface of this network namespace.</summary>
    public uint Ifindex { get; init; }

    /// <summary>The control buffer, five words.</summary>
    public uint[] Cb
    {
        get => _cb;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Length > 5)
                throw new ArgumentException("cb is five words.", nameof(value));
            value.CopyTo(_cb, 0);
        }
    }

    public ulong Tstamp { get; init; }

    /// <summary>The length on the wire, which GSO may make more than the data; 0 is the data's.</summary>
    public uint WireLen { get; init; }

    public uint GsoSegs { get; init; }

    public uint GsoSize { get; init; }

    public ulong Hwtstamp { get; init; }
}

/// <summary>How a program that sees a socket buffer is run.</summary>
public sealed record SkbRunOptions
{
    /// <summary>How many times to run it, each on the packet as the run before left it; the result is the last run's.</summary>
    public int Repeat { get; init; } = 1;

    /// <summary>The fields of the context to set.</summary>
    public SkbContext? Context { get; init; }

    /// <summary>
    /// How many bytes of the frame are in the linear part, the 14 of the Ethernet header at least; the rest is in fragments, which a program reads with
    /// <c>bpf_skb_load_bytes</c> or <c>bpf_skb_pull_data</c> and not directly. Null for all of it. Keep the IPv4 or IPv6 header of an IP packet in the linear
    /// part: newer kernels refuse the run with EINVAL otherwise. Needs Linux 6.19: an older kernel refuses the run with
    /// EINVAL, as every kernel does for a lightweight tunnel program, which takes no fragments.
    /// </summary>
    public int? LinearLength { get; init; }

    /// <summary>Gives the program a CHECKSUM_COMPLETE packet, and fails the run if the program leaves the checksum wrong (Linux 6.11).</summary>
    public bool ChecksumComplete { get; init; }
}

/// <summary>A lookup an sk_lookup program is asked about: who is connecting, and to what.</summary>
public sealed record SkLookupInput
{
    /// <summary>The other end.</summary>
    public required IPEndPoint Remote { get; init; }

    /// <summary>The address and port looked up, of the same family as <see cref="Remote"/>.</summary>
    public required IPEndPoint Local { get; init; }

    public ProtocolType Protocol { get; init; } = ProtocolType.Tcp;

    /// <summary>The interface it came in on; 0 to leave it unset (kernels before 5.17 take no other).</summary>
    public uint IngressIfindex { get; init; }
}
