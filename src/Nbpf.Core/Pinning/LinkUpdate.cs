using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>BPF_LINK_UPDATE (Linux 5.7): another program in a link's place, with nothing running unattached in between.</summary>
internal static class LinkUpdate
{
    private const int EPERM = 1, ENOENT = 2, EINVAL = 22, ENOLINK = 67;

    internal static void Apply(BpfLinkHandle link, BpfProgram program, BpfProgram? expected)
    {
        ArgumentNullException.ThrowIfNull(program);
        int result = BpfSyscall.TryLinkUpdate(link, program.Handle, expected?.Handle);
        if (result >= 0)
            return;

        int errno = -result;
        throw errno switch
        {
            EPERM when expected is not null => new BpfException(
                "BPF_LINK_UPDATE failed: the link does not run the expected program (or this process has not CAP_BPF or CAP_SYS_ADMIN).", errno),
            EPERM => new BpfPermissionException("BPF_LINK_UPDATE", errno, "Updating a link needs CAP_BPF (5.8+) or CAP_SYS_ADMIN."),
            EINVAL => new BpfException(
                "BPF_LINK_UPDATE failed with EINVAL: the kernel updates cgroup, XDP, TCX, netns, iterator and sockmap links (and this one only " +
                "with a program of the kind it runs), from Linux 5.7. Perf-event, tracing and probe links keep their program: attach the new " +
                "one, then dispose the old attachment.", errno),
            ENOLINK or ENOENT => new BpfException(
                "BPF_LINK_UPDATE failed: the link is attached to nothing any more (its cgroup or interface is gone, or it was detached).", errno),
            _ => BpfSyscall.TranslateError(errno, "BPF_LINK_UPDATE"),
        };
    }
}
