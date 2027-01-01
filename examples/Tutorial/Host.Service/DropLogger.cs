using System.Buffers.Binary;
using System.Net;
using Nbpf.Extensions.Hosting;

namespace Service;

// The handler of the ring buffer's events. It is a service of the host, so it can ask for others in its constructor.
internal sealed partial class DropLogger(ILogger<DropLogger> logger) : IBpfEventHandler<DroppedDatagram>
{
    public ValueTask HandleAsync(DroppedDatagram datagram, CancellationToken cancellationToken)
    {
        // The program read the address as a number; an IPAddress takes its bytes in the order they were on the wire.
        var source = new IPEndPoint(new IPAddress(BinaryPrimitives.ReverseEndianness(datagram.Source)), datagram.SourcePort);
        Dropped(source, datagram.Port);
        return ValueTask.CompletedTask;
    }

    [LoggerMessage(LogLevel.Information, "Dropped a datagram from {Source} to port {Port}")]
    private partial void Dropped(IPEndPoint source, ushort port);
}
