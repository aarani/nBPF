using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Nbpf.Core.Tests;

/// <summary>Runs code the kernel will refuse rtnetlink changes to.</summary>
internal static class NetAdmin
{
    private const uint LINUX_CAPABILITY_VERSION_3 = 0x20080522;
    private const uint CAP_NET_ADMIN = 1u << 12;

    /// <summary>Runs <paramref name="action"/> on a thread of its own that has no
    /// CAP_NET_ADMIN in its effective set (capabilities are per thread).</summary>
    public static void Without(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                uint[] header = [LINUX_CAPABILITY_VERSION_3, 0]; // pid 0: this thread
                var data = new uint[6]; // effective, permitted, inheritable; twice
                Check(capget(header, data));
                data[0] &= ~CAP_NET_ADMIN;
                Check(capset(header, data));
                action();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        });
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static void Check(int result)
    {
        if (result != 0)
            throw new InvalidOperationException($"capget/capset failed with errno {Marshal.GetLastPInvokeError()}.");
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int capget(uint[] header, uint[] data);

    [DllImport("libc", SetLastError = true)]
    private static extern int capset(uint[] header, uint[] data);
}
