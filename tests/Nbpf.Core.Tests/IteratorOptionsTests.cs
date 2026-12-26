using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// What <see cref="IteratorOptions"/> tells a cgroup iterator and a task iterator to walk (Fixtures/iter-walk.bpf.c). The options are members of a union the kernel
/// reads at fixed offsets (union bpf_iter_link_info), so each is given a value whose effect shows: a wrong offset walks something else.
/// </summary>
public class IteratorOptionsTests
{
    private const long PidfdOpen = 434; // the same number on x86_64 and arm64

    private static readonly byte[] Object = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "iter-walk.bpf.o"));

    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static extern long Syscall(long number, int pid, uint flags);

    [DllImport("libc")]
    private static extern int close(int fd);

    [StructLayout(LayoutKind.Sequential)]
    private struct WalkedTask
    {
        public int Pid;
        public int Tgid;
    }

    [IteratorFact(Cgroup2 = true)]
    public void A_cgroup_iterator_walks_from_the_cgroup_it_is_given_in_the_order_it_is_given()
    {
        using var obj = BpfObject.Load(Object);
        var program = obj.Programs["walk_cgroups"];
        using var cgroup = TestCgroup.Create();
        var child = Path.Combine(cgroup.Path, "child");
        Directory.CreateDirectory(child);
        try
        {
            ulong[] Walk(IteratorOptions options)
            {
                using var iterator = program.AttachIterator(options);
                return iterator.ReadAll<ulong>();
            }

            // Descendants, parents first, is what is walked when no order is given.
            var walked = Walk(new IteratorOptions { CgroupPath = cgroup.Path });
            Assert.Equal(2, walked.Length);
            var (parentId, childId) = (walked[0], walked[1]);
            Assert.NotEqual(parentId, childId);

            Assert.Equal([childId, parentId], Walk(new IteratorOptions { CgroupPath = cgroup.Path, CgroupOrder = CgroupIteratorOrder.DescendantsPost }));
            Assert.Equal([parentId], Walk(new IteratorOptions { CgroupPath = cgroup.Path, CgroupOrder = CgroupIteratorOrder.SelfOnly }));
            Assert.Equal([childId], Walk(new IteratorOptions { CgroupPath = child, CgroupOrder = CgroupIteratorOrder.SelfOnly }));
            Assert.Equal([childId], Walk(new IteratorOptions { CgroupId = childId, CgroupOrder = CgroupIteratorOrder.SelfOnly }));

            var up = Walk(new IteratorOptions { CgroupId = childId, CgroupOrder = CgroupIteratorOrder.AncestorsUp });
            Assert.True(up.Length >= 3, $"the child, the test's cgroup and at least the one above: {up.Length}");
            Assert.Equal([childId, parentId], up[..2]);
        }
        finally
        {
            Directory.Delete(child);
        }
    }

    [IteratorFact(Cgroup2 = true)]
    public void A_cgroup_iterator_walks_the_immediate_children_from_7_0()
    {
        using var obj = BpfObject.Load(Object);
        var program = obj.Programs["walk_cgroups"];
        using var cgroup = TestCgroup.Create();
        var child = Path.Combine(cgroup.Path, "child");
        var grandchild = Path.Combine(child, "grandchild");
        Directory.CreateDirectory(grandchild);
        try
        {
            ulong[] Walk(string path, CgroupIteratorOrder order)
            {
                using var iterator = program.AttachIterator(new IteratorOptions { CgroupPath = path, CgroupOrder = order });
                return iterator.ReadAll<ulong>();
            }

            var childId = Assert.Single(Walk(child, CgroupIteratorOrder.SelfOnly));
            if (KernelReleaseGate.Has("7.0", KernelAnswers.Lists("bpf_cgroup_iter_order", "BPF_CGROUP_ITER_CHILDREN")))
            {
                // Neither the cgroup it starts at nor what is below a child.
                Assert.Equal([childId], Walk(cgroup.Path, CgroupIteratorOrder.Children));
            }
            else
            {
                var refused = Assert.Throws<BpfFeatureUnsupportedException>(() => Walk(cgroup.Path, CgroupIteratorOrder.Children));
                Assert.Equal("7.0", refused.MinimumKernel);
            }
        }
        finally
        {
            Directory.Delete(grandchild);
            Directory.Delete(child);
        }
    }

    [IteratorFact]
    public void A_task_iterator_walks_the_threads_of_the_process_a_pidfd_refers_to()
    {
        using var obj = BpfObject.Load(Object);
        var program = obj.Programs["walk_tasks"];
        WalkedTask[] Walk(IteratorOptions options)
        {
            using var iterator = program.AttachIterator(options);
            return iterator.ReadAll<WalkedTask>();
        }

        var fd = (int)Syscall(PidfdOpen, Environment.ProcessId, 0);
        Assert.True(fd >= 0, $"pidfd_open: errno {Marshal.GetLastPInvokeError()}");
        try
        {
            // The kernel's own ids, which in a container are not ours: one process's threads, its main one among them, and the same process as by its id.
            var walked = Walk(new IteratorOptions { PidFd = fd });
            Assert.True(walked.Length > 1, $"the runtime has more threads than one: {walked.Length}");
            var process = Assert.Single(walked.Select(t => t.Tgid).Distinct());
            Assert.Contains(walked, t => t.Pid == process);
            Assert.Equal(process, Assert.Single(Walk(new IteratorOptions { ProcessId = Environment.ProcessId }).Select(t => t.Tgid).Distinct()));
        }
        finally
        {
            close(fd);
        }
    }
}

/// <summary>A fact about the cgroup iterator and the task iterator's parameters, both of which came with Linux 6.1.</summary>
internal sealed class IteratorFactAttribute : FactAttribute
{
    public bool Cgroup2 { get; set; }

    public override string? Skip
    {
        get => base.Skip
            ?? KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.Tracing, cgroup2: Cgroup2)
            ?? (KernelReleaseGate.IsOlderThan("6.1") ? "the cgroup iterator and the task iterator's parameters need Linux 6.1" : null);
        set => base.Skip = value;
    }
}
