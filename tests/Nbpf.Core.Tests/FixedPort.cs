using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Nbpf.Core.Tests;

/// <summary>
/// Binds the fixed UDP ports the attach tests use (each fixture program names its port). On 6.1 in CI a
/// theory's second row twice found the port its first row had used still in use, and the cause is not
/// known; closing a socket should release a UDP port at once. So a bind that is refused as in use is
/// retried for a short while, and if it stays refused the failure says what holds the port.
/// </summary>
internal static class FixedPort
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public static void Bind(Socket socket, EndPoint at)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                socket.Bind(at);
                return;
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                if (clock.Elapsed < Patience)
                {
                    Thread.Sleep(50);
                    continue;
                }

                string udp = File.Exists("/proc/net/udp") ? File.ReadAllText("/proc/net/udp") : "(no /proc/net/udp)";
                throw new InvalidOperationException(
                    $"{at} stayed in use for {Patience.TotalSeconds} s. /proc/net/udp:\n{udp}", e);
            }
        }
    }

    public static UdpClient UdpReceiver(IPEndPoint at)
    {
        var client = new UdpClient(at.AddressFamily);
        try
        {
            Bind(client.Client, at);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
