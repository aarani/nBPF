using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The global variables of a loaded program, read and written by the host while it runs (<c>BpfObject.Global&lt;T&gt;</c>), on a real kernel. The <c>Events</c> fixture counts the frames it
/// looks at in <c>seen</c> (<c>.bss</c>) and sends <c>Tag</c> (<c>.rodata</c>) in every event. Each fact runs twice: with the section mapped into this process, as a kernel from 5.5
/// gives it, and without, as an older one does.
/// </summary>
public class GlobalVariableTests
{
    private static byte[] Frame()
    {
        var frame = new byte[64];
        frame[0] = 5;
        frame[1] = 1;
        return frame;
    }

    private static BpfObject Load(bool mapped) =>
        BpfObject.Load(ObjectWriterTests.WriteObject("Events"), new BpfLoadOptions { DisableGlobalDataMmap = !mapped });

    [KernelTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_host_reads_what_the_program_wrote_and_the_program_reads_what_the_host_wrote(bool mapped)
    {
        using var obj = Load(mapped);
        var seen = obj.Global<ulong>("seen");
        Assert.Equal(mapped, seen.IsMapped);

        Assert.Equal(0ul, seen.Value);
        obj.Programs["Copies"].TestRun(Frame());
        obj.Programs["Copies"].TestRun(Frame());
        Assert.Equal(2ul, seen.Value);        // the program's own increments

        seen.Value = 100;                      // the host's write is what the program adds to
        obj.Programs["Copies"].TestRun(Frame());
        Assert.Equal(101ul, seen.Value);
    }

    [KernelTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_read_only_global_can_be_read_and_not_written(bool mapped)
    {
        using var obj = Load(mapped);
        var tag = obj.Global<ushort>("Tag");

        Assert.Equal((ushort)7, tag.Value);
        Assert.Throws<InvalidOperationException>(() => tag.Value = 8);
    }

    [KernelFact]
    public void A_global_is_asked_for_by_its_name_and_its_size()
    {
        using var obj = Load(mapped: true);

        Assert.Throws<KeyNotFoundException>(() => obj.Global<ulong>("nothing"));
        var wrong = Assert.Throws<ArgumentException>(() => obj.Global<uint>("seen"));
        Assert.Contains("8 bytes", wrong.Message);
    }

    [KernelFact]
    public void A_global_is_not_usable_once_the_object_is_unloaded()
    {
        var obj = Load(mapped: true);
        var seen = obj.Global<ulong>("seen");
        obj.Dispose();

        Assert.Throws<ObjectDisposedException>(() => seen.Value);
    }
}
