using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A network namespace of a test's own: its devices, routes, neighbours and sysctls touch no one else's, and go with it. Nothing is in it but loopback, down.
/// Work in it runs on a thread of its own that has entered it (<c>setns</c> is per thread); a socket made there stays in the namespace whichever thread uses it.
/// </summary>
internal sealed partial class TestNetworkNamespace : IDisposable
{
    private const int CloneNewNet = 0x40000000; // linux/sched.h

    private readonly SafeFileHandle _file;

    public TestNetworkNamespace()
    {
        _file = OnThread(() =>
        {
            Check(unshare(CloneNewNet), "unshare(CLONE_NEWNET)");
            return File.OpenHandle("/proc/thread-self/ns/net", FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        });

        // Set before there are devices, which take them from "default": IPv6 addresses (the link-local ones too) are usable at once, the router forwards,
        // and no packet is dropped for where its source address says it came from.
        Sysctl("net/ipv6/conf/all/disable_ipv6", "0");
        Sysctl("net/ipv6/conf/default/disable_ipv6", "0");
        Sysctl("net/ipv6/conf/default/accept_dad", "0");
        Sysctl("net/ipv6/conf/all/forwarding", "1");
        Sysctl("net/ipv4/ip_forward", "1");
        Sysctl("net/ipv4/conf/all/rp_filter", "0");
        Sysctl("net/ipv4/conf/default/rp_filter", "0");
    }

    /// <summary>The open namespace, as rtnetlink's <c>IFLA_NET_NS_FD</c> takes it.</summary>
    public int Descriptor => (int)_file.DangerousGetHandle();

    public void Sysctl(string name, string value) => Run(() => File.WriteAllText($"/proc/sys/{name}", value));

    public void Run(Action action) => Run(() =>
    {
        action();
        return 0;
    });

    public T Run<T>(Func<T> action) => OnThread(() =>
    {
        Check(setns(Descriptor, CloneNewNet), "setns(CLONE_NEWNET)");
        return action();
    });

    public void Dispose() => _file.Dispose();

    private static T OnThread<T>(Func<T> action)
    {
        T result = default!;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        });
        thread.Start();
        thread.Join();
        failure?.Throw();
        return result;
    }

    private static void Check(int result, string what)
    {
        if (result != 0)
            throw new InvalidOperationException($"{what} failed with errno {Marshal.GetLastPInvokeError()}.");
    }

    [LibraryImport("libc", SetLastError = true)]
    private static partial int unshare(int flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int setns(int fd, int nstype);
}
