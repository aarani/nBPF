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
    /// program attaches to, and what <c>Attach</c> methods without arguments read.
    /// </summary>
    /// <exception cref="ArgumentException">The section is one of another program type than the pinned program's.</exception>
    public static BpfProgram Open(string path, string? sectionName = null)
    {
        var handle = BpfFs.Get(path, BpfObjectKind.Program, new BpfProgHandle());
        try
        {
            var type = BpfProgInfo.Read(handle).Type;
            if (sectionName is null)
                return new BpfProgram(handle, type) { LoadedForMulti = null };

            if (ProgSections.TryResolve(sectionName, out var expected) && expected != type)
                throw new ArgumentException(
                    $"The program pinned at '{path}' is a {type} program, and section '{sectionName}' is a {expected} one.", nameof(sectionName));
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
}
