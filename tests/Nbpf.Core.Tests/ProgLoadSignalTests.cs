using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>Program loads that signals interrupt, in the kernel: the verifier gives up with EAGAIN when one is pending on the loading thread.</summary>
public class ProgLoadSignalTests
{
    private const int SIGWINCH = 28, EAGAIN = 11, EACCES = 13;

    [DllImport("libc")]
    private static extern nuint pthread_self();

    [DllImport("libc")]
    private static extern int pthread_kill(nuint thread, int signal);

    /// <summary>
    /// Each load gets one signal, sent while the verifier is at work on it, so at most one of its attempts is interrupted and the load succeeds only
    /// because it is made again. A signal that comes too late interrupts nothing, which is why there are several loads, signalled at different points.
    /// </summary>
    [LinuxFact]
    [SupportedOSPlatform("linux")]
    public void A_load_a_signal_interrupts_is_made_again()
    {
        // Instructions in a line, each of which every verifier walks: a loop would not do, as from 7.4 a bounded one is not walked turn by turn.
        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 0), .. Enumerable.Repeat(Asm.AddImm(Reg.R0, 1), 100_000), Asm.Exit()];
        BpfProgram Load() => BpfProgram.Load(BpfProgType.SocketFilter, insns);

        // A signal nothing handles is dropped, and never pending.
        using var handled = PosixSignalRegistration.Create(PosixSignal.SIGWINCH, _ => { });
        using (Load()) { } // the first load of a process does more than load
        var clock = Stopwatch.StartNew();
        using (Load()) { }
        var whole = clock.Elapsed;

        var loading = pthread_self();
        int interrupted = 0;
        BpfSyscall.ProgLoadHook = (_, load) =>
        {
            var result = load();
            if (result == -EAGAIN)
                interrupted++;
            return result;
        };
        try
        {
            for (var i = 0; i < 50 && interrupted < 3; i++)
            {
                var delay = whole * (i % 10 + 1) / 20; // from a twentieth of what a load takes to half of it
                var signaller = new Thread(() =>
                {
                    var waited = Stopwatch.StartNew();
                    while (waited.Elapsed < delay)
                        Thread.SpinWait(100);
                    pthread_kill(loading, SIGWINCH);
                });
                signaller.Start();
                using (Load()) { }
                signaller.Join();
            }
        }
        finally
        {
            BpfSyscall.ProgLoadHook = null;
        }

        Assert.True(interrupted > 0, $"No load was interrupted, of loads that take {whole.TotalMilliseconds} ms.");
    }

    [LinuxFact]
    public void A_load_that_stays_interrupted_says_so_and_is_no_rejection()
    {
        MemlockLimit.EnsureRaised(); // it probes with a load of its own, which must not meet the hook
        int loads = 0, first = -EAGAIN;
        BpfSyscall.ProgLoadHook = (log, _) =>
        {
            loads++;
            if (log.Length == 0)
                return first;
            "0: R1=ctx() R10=fp0\n"u8.CopyTo(log); // a log that stops where the signal did
            return -EAGAIN;
        };
        try
        {
            Check(expectedLoads: 5);
            // Refused, and then interrupted every time it is asked again for the log.
            first = -EACCES;
            Check(expectedLoads: 1 + 5);
        }
        finally
        {
            BpfSyscall.ProgLoadHook = null;
        }

        void Check(int expectedLoads)
        {
            loads = 0;
            // Exactly BpfException: no BpfVerifierException, which would blame the program.
            var e = Assert.Throws<BpfException>(() => BpfProgram.Load(BpfProgType.SocketFilter, [Asm.Exit()]));
            Assert.Equal(EAGAIN, e.Errno);
            Assert.Equal("BPF_PROG_LOAD (SocketFilter) failed with EAGAIN: signals interrupted all 5 attempts to load the program.", e.Message);
            Assert.Equal(expectedLoads, loads);
        }
    }
}
