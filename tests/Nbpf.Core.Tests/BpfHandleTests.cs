using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>What <see cref="BpfFdHandle.Fd"/> hands out over a handle's life. Any fd will
/// do, so no bpf(2) is needed.</summary>
public class BpfHandleTests
{
    [LinuxFact]
    public void Disposed_handle_refuses_to_give_out_its_fd()
    {
        using var handle = OpenHandle(out int fd);
        Assert.Equal(fd, handle.Fd);

        handle.Dispose();

        Assert.Throws<ObjectDisposedException>(() => handle.Fd);
    }

    [Fact]
    public void Handle_that_was_never_set_has_no_fd()
    {
        using var handle = new BpfProgHandle();

        Assert.Throws<ObjectDisposedException>(() => handle.Fd);
    }

    // A BPF_PROG_ATTACH cgroup attachment detaches with a program the caller may have disposed.
    [LinuxFact]
    public void Disposed_handle_keeps_its_fd_while_a_reference_is_held()
    {
        using var handle = OpenHandle(out int fd);
        bool added = false;
        handle.DangerousAddRef(ref added);

        handle.Dispose();
        Assert.Equal(fd, handle.Fd);

        handle.DangerousRelease();
        Assert.Throws<ObjectDisposedException>(() => handle.Fd);
    }

    private static BpfProgHandle OpenHandle(out int fd)
    {
        var file = File.OpenHandle("/dev/null");
        fd = (int)file.DangerousGetHandle();
        var handle = new BpfProgHandle();
        handle.SetFd(fd);
        file.SetHandleAsInvalid(); // the BPF handle owns the fd now
        return handle;
    }
}
