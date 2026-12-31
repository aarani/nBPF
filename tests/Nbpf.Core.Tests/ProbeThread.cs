using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Nbpf.Core.Tests;

/// <summary>
/// The thread a test makes the calls its BPF programs count from, here and in the compiler's tests, and the name (<c>comm</c>) the programs know it
/// by. They cannot filter on this process's id: <c>bpf_get_current_pid_tgid</c> reports the root PID namespace's ids, and tests in a container see
/// its namespace's.
/// </summary>
/// <remarks>
/// The name is made from the source file that creates the instance, so test classes, which run in parallel, do not count each other's calls:
/// there is no name to choose, and none that two of them could share. A test class keeps one instance, in a field of its own.
/// </remarks>
internal sealed class ProbeThread
{
    private const int PR_SET_NAME = 15;

    internal ProbeThread([CallerFilePath] string file = "")
    {
        // 15 bytes, all that a comm holds.
        Name = "nbpf-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(file)))[..10];
        var comm = new byte[16];
        Encoding.ASCII.GetBytes(Name, comm);
        CommLow = BitConverter.ToUInt64(comm, 0);
        CommHigh = BitConverter.ToUInt64(comm, 8);
    }

    /// <summary>The thread's <c>comm</c>.</summary>
    internal string Name { get; }

    /// <summary>The first and second eight bytes of the thread's <c>comm</c>, the name padded with zeroes to sixteen.</summary>
    internal ulong CommLow { get; }

    /// <inheritdoc cref="CommLow"/>
    internal ulong CommHigh { get; }

    [DllImport("libc")]
    private static extern int prctl(int option, string name, ulong a3, ulong a4, ulong a5);

    /// <summary>Makes <paramref name="calls"/> on a new thread of that name, which ends with them, and throws what they threw.</summary>
    internal void Run(Action calls)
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
}
