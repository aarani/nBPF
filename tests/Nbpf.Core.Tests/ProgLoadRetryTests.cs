using System.Text;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// A BPF_PROG_LOAD that gets no verdict, EAGAIN from a signal above all, without a kernel: <see cref="BpfSyscall.ProgLoadHook"/> answers in the syscall's
/// place, on this thread alone, so nothing here is loaded.
/// </summary>
public class ProgLoadRetryTests
{
    private const int EINTR = 4, EAGAIN = 11, ENOMEM = 12, EACCES = 13, EINVAL = 22, ENOSPC = 28;

    /// <summary>A probe closes the program it loads: this is no descriptor of the process, so closing it does nothing.</summary>
    private const int NoSuchFd = int.MaxValue;

    [Fact]
    public void A_load_is_made_again_while_it_answers_EAGAIN()
    {
        var answers = new Queue<int>([-EAGAIN, -EAGAIN, 7]);

        Assert.Equal(7, BpfSyscall.RetryWhileInterrupted(answers.Dequeue));
        Assert.Empty(answers);
    }

    [Fact]
    public void The_attempts_stop_at_libbpfs_limit()
    {
        int attempts = 0;

        Assert.Equal(-EAGAIN, BpfSyscall.RetryWhileInterrupted(() => { attempts++; return -EAGAIN; }));
        Assert.Equal(5, attempts);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-EACCES)]
    [InlineData(-EINVAL)]
    [InlineData(-EINTR)]
    public void Any_other_answer_is_returned_at_once(int answer)
    {
        int attempts = 0;

        Assert.Equal(answer, BpfSyscall.RetryWhileInterrupted(() => { attempts++; return answer; }));
        Assert.Equal(1, attempts);
    }

    [Fact]
    public void Every_load_goes_through_the_retry()
    {
        int attempts = 0;

        Answering(_ => ++attempts < 3 ? -EAGAIN : -EACCES, () =>
            Assert.Equal(-EACCES, BpfSyscall.TryLoadProgram(BpfProgType.SocketFilter, [Asm.Exit()], "GPL", name: null, out _, withLog: false)));

        Assert.Equal(3, attempts);
    }

    [LinuxFact]
    public void A_helper_probe_that_stays_interrupted_is_an_exception_and_is_not_cached()
    {
        var kernel = new KernelFeatures();
        int loads = 0, answer = -EAGAIN;

        // Only the helper probe asks for a log; the load that finds the program type does not.
        Answering(log =>
        {
            if (log.Length == 0)
                return NoSuchFd;
            loads++;
            "R1 !read_ok\n"u8.CopyTo(log);
            return answer;
        }, () =>
        {
            var interrupted = Assert.Throws<BpfException>(() => kernel.HasHelper(BpfProgType.SocketFilter, 1));
            Assert.Equal(EAGAIN, interrupted.Errno);
            Assert.Contains("probing helper #1", interrupted.Message);
            Assert.Contains("all 5 attempts", interrupted.Message);
            Assert.Equal(5, loads);

            answer = -EACCES;
            Assert.True(kernel.HasHelper(BpfProgType.SocketFilter, 1));
            Assert.Equal(6, loads);
        });
    }

    [LinuxTheory]
    [InlineData(-EINTR, "processed 0 insns\n")]
    [InlineData(-ENOMEM, "processed 0 insns\n")]
    [InlineData(-ENOSPC, "processed 0 insns\n")] // an errno the verifier does not answer a helper call with
    [InlineData(-EINVAL, "")] // refused before the verifier said anything
    public void A_helper_probe_the_verifier_did_not_judge_is_an_exception_and_is_not_cached(int answer, string says)
    {
        var kernel = new KernelFeatures();
        int loads = 0;

        Answering(log =>
        {
            if (log.Length == 0)
                return NoSuchFd;
            loads++;
            Encoding.ASCII.GetBytes(says, log);
            return answer;
        }, () =>
        {
            Assert.Equal(-answer, Assert.Throws<BpfException>(() => kernel.HasHelper(BpfProgType.SocketFilter, 221)).Errno);
            Assert.Throws<BpfException>(() => kernel.HasHelper(BpfProgType.SocketFilter, 221));
            Assert.Equal(2, loads);
        });
    }

    [LinuxTheory]
    [InlineData(-EACCES, "R1 !read_ok\nprocessed 1 insns\n", true)]
    [InlineData(-EINVAL, "invalid func unknown#221\nprocessed 1 insns\n", false)]
    public void The_verifiers_refusal_says_whether_the_helper_is_there(int answer, string says, bool there)
    {
        var kernel = new KernelFeatures();

        Answering(log =>
        {
            if (log.Length == 0)
                return NoSuchFd;
            Encoding.ASCII.GetBytes(says, log);
            return answer;
        }, () => Assert.Equal(there, kernel.HasHelper(BpfProgType.SocketFilter, 221)));
    }

    [LinuxFact]
    public void No_probe_answers_from_a_load_that_stays_interrupted()
    {
        var kernel = new KernelFeatures();
        Func<bool>[] probes =
        [
            () => kernel.HasProgramType(BpfProgType.SocketFilter),
            () => kernel.HasProgramType(BpfProgType.Tracing),
            () => kernel.HasProgramType(BpfProgType.Lsm),
            () => kernel.HasProgramType(BpfProgType.Ext),
            () => kernel.HasProgramType(BpfProgType.StructOps),
            () => kernel.HasHook(BpfProgType.CgroupSockAddr, CgroupAttachType.Inet4Connect),
            () => kernel.HasAttachTarget(BpfProgType.Tracing, BpfAttachType.TraceFexit),
            () => kernel.HasAttachFeature(BpfAttachFeature.KprobeMulti),
            () => kernel.HasAttachFeature(BpfAttachFeature.XdpFrags),
            () => kernel.HasAttachFeature(BpfAttachFeature.Tcx),
            () => kernel.HasAttachFeature(BpfAttachFeature.Netkit),
            () => kernel.HasAttachFeature(BpfAttachFeature.ModuleKfunc),
        ];

        foreach (var probe in probes)
        {
            int loads = 0, answer = -EAGAIN;
            Answering(_ => { loads++; return answer; }, () =>
            {
                Assert.Equal(EAGAIN, Assert.Throws<BpfException>(() => probe()).Errno);
                Assert.Throws<BpfException>(() => probe());
                Assert.Equal(10, loads);

                answer = -EINVAL;
                Assert.False(probe());
                Assert.Equal(11, loads);
            });
        }
    }

    [LinuxFact]
    public void A_hook_is_not_called_missing_because_its_probe_was_interrupted() =>
        Answering(_ => -EAGAIN, () => Assert.Equal(EAGAIN, Assert.Throws<BpfException>(
            () => CgroupAttachment.MissingHook(BpfProgType.CgroupSock, (uint)CgroupAttachType.InetSockRelease, EINVAL)).Errno));

    /// <summary>Runs <paramref name="test"/> with <paramref name="answer"/> in the place of BPF_PROG_LOAD; it is given the log buffer.</summary>
    private static void Answering(Func<byte[], int> answer, Action test)
    {
        BpfSyscall.ProgLoadHook = (log, _) => answer(log);
        try
        {
            test();
        }
        finally
        {
            BpfSyscall.ProgLoadHook = null;
        }
    }
}
