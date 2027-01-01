using System.Buffers.Binary;
using System.Net.Sockets;
using Nbpf.Core.Native;
using static Nbpf.Core.Native.NetUapi;

namespace Nbpf.Core;

/// <summary>
/// A socket filter or a reuseport program attached to a socket with a socket option. It belongs to the socket (a reuseport program, to the socket's
/// <c>SO_REUSEPORT</c> group), which <see cref="Dispose"/> takes it off; closing the socket, or the group's last one, ends it too.
/// </summary>
/// <remarks>
/// A socket has one filter and a reuseport group one program. Attaching replaces whatever is there, without saying so, and <see cref="Dispose"/> removes
/// whatever is there at that moment, this program or one that has taken its place since: <c>SO_DETACH_FILTER</c> and <c>SO_DETACH_REUSEPORT_BPF</c> name no
/// program, and the kernel does not say which one is attached. So dispose an attachment before attaching the next one, or not at all once it is replaced.
/// </remarks>
public sealed class SocketAttachment : BpfAttachment
{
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

    internal static SocketAttachment Attach(BpfProgram program, Socket socket, bool reuseport)
    {
        ArgumentNullException.ThrowIfNull(socket);
        var (attach, detach) = reuseport ? (SO_ATTACH_REUSEPORT_EBPF, SO_DETACH_REUSEPORT_BPF) : (SO_ATTACH_BPF, SO_DETACH_FILTER);
        Span<byte> fd = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(fd, program.Handle.Fd);
        try
        {
            socket.SetRawSocketOption(SOL_SOCKET, attach, fd);
        }
        catch (SocketException refused)
        {
            throw new BpfException(
                reuseport
                    ? $"SO_ATTACH_REUSEPORT_EBPF failed ({refused.SocketErrorCode}): the socket must have SO_REUSEPORT set (and, for TCP, be listening)."
                    : $"SO_ATTACH_BPF failed ({refused.SocketErrorCode}).",
                refused.NativeErrorCode);
        }

        return new SocketAttachment(socket, detach);
    }

    /// <summary>The kernel cannot be asked which program a socket has: <see cref="BpfAttachmentState.Unknown"/> until this is disposed.</summary>
    public override BpfAttachmentState QueryState() => _detached ? BpfAttachmentState.Detached : BpfAttachmentState.Unknown;

    /// <summary>Removes the socket's filter or its group's program, whichever one it is by now (see the class's remarks).</summary>
    public override void Dispose()
    {
        if (_detached)
            return;
        _detached = true;
        try
        {
            Span<byte> ignored = stackalloc byte[4];
            _socket.SetRawSocketOption(SOL_SOCKET, _detachOption, ignored);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            // The socket is closed, or another program has been attached in this one's place and detached since; before 5.3 a reuseport program ends with its group only.
        }
    }
}
