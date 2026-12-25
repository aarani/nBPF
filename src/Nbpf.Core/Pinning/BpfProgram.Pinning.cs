using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core;

public sealed partial class BpfProgram
{
    /// <summary>Pins the program at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>), which keeps it loaded. It does not attach it.</summary>
    public void Pin(string path) => BpfFs.Pin(Handle, path);

    /// <summary>
    /// Opens the program pinned at <paramref name="path"/>: to attach it, test-run it or put it in a program array. The kernel says what type it is, but
    /// not what it was loaded for, so pass the <paramref name="sectionName"/> it came from where that matters: what a cgroup hook or an fentry/fexit
    /// program attaches to, and what <c>Attach</c> methods without arguments read. A kprobe or uprobe session program is told apart without it.
    /// </summary>
    /// <exception cref="ArgumentException">The section is one of another program type than the pinned program's.</exception>
    public static BpfProgram Open(string path, string? sectionName = null) =>
        FromHandle(BpfFs.Get(path, BpfObjectKind.Program, new BpfProgHandle()), sectionName, $"The program pinned at '{path}'");

    /// <summary>A program nBPF did not load, of which it knows the handle and, if the caller says, the section. Takes the handle over.</summary>
    private static BpfProgram FromHandle(BpfProgHandle handle, string? sectionName, string what)
    {
        try
        {
            var type = BpfProgramInfo.Read(handle).Type;
            if (sectionName is null)
                return new BpfProgram(handle, type) { LoadedForMulti = null };

            if (ProgSections.TryResolve(sectionName, out var expected) && expected != type)
                throw new ArgumentException($"{what} is a {type} program, and section '{sectionName}' is a {expected} one.", nameof(sectionName));
            return new BpfProgram(
                handle, type, sectionName,
                type is BpfProgType.Tracing or BpfProgType.Lsm ? TracingAttachment.ParseSection(sectionName) : null,
                CgroupAttachment.ParseSection(sectionName)) { LoadedForMulti = null };
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The attach type of a session program, or null. It is what the program was loaded for or, for one from a pin, of which neither
    /// <c>bpf_prog_info</c> nor fdinfo says that, what the kernel takes a link of: only a session program's session link gets as far as looking
    /// for the function or the file, and there is none of either here, so nothing is attached.
    /// </summary>
    internal BpfAttachType? FindSessionAttach()
    {
        const int ESRCH = 3, EBADF = 9;
        if (SessionAttach is not null || LoadedForMulti is not null)
            return SessionAttach;
        if (BpfSyscall.TryCreateKprobeMultiLink(Handle, ["nbpf_no_such_function"], default, returnProbe: false, BpfAttachType.TraceKprobeSession) == -ESRCH)
            return BpfAttachType.TraceKprobeSession;
        // "/" is no file to probe.
        return BpfSyscall.TryCreateUprobeMultiLink(Handle, "/", [0], default, default, returnProbe: false, pid: 0, BpfAttachType.TraceUprobeSession) == -EBADF
            ? BpfAttachType.TraceUprobeSession
            : null;
    }
}
