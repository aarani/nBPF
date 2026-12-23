using System.Buffers.Binary;
using System.Net.Sockets;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A socket filter or a reuseport program attached to a socket with a socket option. It belongs to the socket, which <see cref="Dispose"/> takes it off;
/// closing the socket ends it too.
/// </summary>
public sealed class SocketAttachment : BpfAttachment
{
    private const int SolSocket = 1, SoDetachFilter = 27, SoAttachBpf = 50, SoAttachReuseportEbpf = 52, SoDetachReuseportBpf = 68;

    private readonly Socket _socket;
    private readonly int _detachOption;
    private bool _detached;

    internal override BpfLinkHandle? LinkHandle => null;

    private protected override string WhyNotPinnable =>
        "A program attached to a socket is no bpf_link and has nothing to pin: it belongs to the socket. Pin the program itself (BpfProgram.Pin) to attach it again elsewhere.";

    private SocketAttachment(Socket socket, int detachOption)
    {
        _socket = socket;
        _detachOption = detachOption;
    }

    internal static SocketAttachment Attach(BpfProgram program, Socket socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        var (attach, detach) = program.Type == BpfProgType.SkReuseport ? (SoAttachReuseportEbpf, SoDetachReuseportBpf) : (SoAttachBpf, SoDetachFilter);
        Span<byte> fd = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(fd, program.Handle.Fd);
        try
        {
            socket.SetRawSocketOption(SolSocket, attach, fd);
        }
        catch (SocketException refused)
        {
            throw new BpfException(
                program.Type == BpfProgType.SkReuseport
                    ? $"SO_ATTACH_REUSEPORT_EBPF failed ({refused.SocketErrorCode}): the socket must have SO_REUSEPORT set (and, for TCP, be listening)."
                    : $"SO_ATTACH_BPF failed ({refused.SocketErrorCode}).",
                refused.NativeErrorCode);
        }

        return new SocketAttachment(socket, detach);
    }

    public override void Dispose()
    {
        if (_detached)
            return;
        _detached = true;
        try
        {
            Span<byte> ignored = stackalloc byte[4];
            _socket.SetRawSocketOption(SolSocket, _detachOption, ignored);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            // The socket is closed, or another program has been attached in this one's place and detached since; before 5.3 a reuseport program ends with its group only.
        }
    }
}
