using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Nbpf.Core.Tests;

/// <summary>
/// The thread the multi-probe tests make their calls from, here and in the compiler's tests, and the name (<c>comm</c>) their BPF programs know it
/// by. They cannot filter on this process's id: <c>bpf_get_current_pid_tgid</c> reports the root PID namespace's ids, and tests in a container see
/// its namespace's.
/// </summary>
internal static class ProbeThread
{
    private const int PR_SET_NAME = 15;
    private const string Name = "nbpf-probed";

    /// <summary>The first and second eight bytes of the thread's <c>comm</c>, the name padded with zeroes to sixteen.</summary>
    internal static readonly ulong CommLow = Comm(0), CommHigh = Comm(8);

    [DllImport("libc")]
    private static extern int prctl(int option, string name, ulong a3, ulong a4, ulong a5);

    /// <summary>Makes <paramref name="calls"/> on a new thread of that name, which ends with them, and throws what they threw.</summary>
    internal static void Run(Action calls)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (prctl(PR_SET_NAME, Name, 0, 0, 0) != 0)
                    throw new InvalidOperationException("prctl(PR_SET_NAME) failed.");
                calls();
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

    private static ulong Comm(int at)
    {
        var comm = new byte[16];
        Encoding.ASCII.GetBytes(Name, comm);
        return BitConverter.ToUInt64(comm, at);
    }
}
