using Nbpf.Btf;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.SourceGen;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// <c>RingBuffer&lt;TEvent&gt;</c>: the ring buffer that carries one kind of event. <c>TypedEvents</c> is the <c>Events</c> fixture with the buffer declared that way, so the two
/// have to give the same object apart from the names: the same instructions, the same map. Only the type of the field differs, and what it buys is in the C# compiler (sending
/// anything but a <c>PacketEvent</c> into it is an error at the line) and in the host being able to know what the buffer carries.
/// </summary>
public class TypedRingBufferTests
{
    private static IElfObject Elf(string fixture) => ElfReader.Read(ObjectWriterTests.WriteObject(fixture));

    [Fact]
    public void A_typed_buffer_gives_the_same_programs_as_the_untyped_one()
    {
        var untyped = Elf("Events");
        var typed = Elf("TypedEvents");

        var code = untyped.Sections.Where(s => s.Name.StartsWith("xdp", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(code);
        Assert.True(code.Sum(s => s.Data.Length) > 0, string.Join(", ", untyped.Sections.Select(s => s.Name)));
        foreach (var section in code)
            Assert.Equal(section.Data, Assert.Single(typed.Sections, s => s.Name == section.Name).Data);
    }

    [Fact]
    public void A_typed_buffer_is_the_same_map_the_kernel_is_asked_for()
    {
        BpfMapSpec Events(IElfObject elf) =>
            BpfMapPlanner.Plan(elf, BtfReader.Read(elf.FindSection(".BTF")!.Data)).Single(m => m.Name == "events");

        var untyped = Events(Elf("Events"));
        var typed = Events(Elf("TypedEvents"));

        Assert.Equal(BpfMapType.RingBuf, typed.Type);
        Assert.Equal(untyped, typed);
        Assert.Equal(1u << 16, typed.MaxEntries);
        Assert.Equal(0u, typed.KeySize);
        Assert.Equal(0u, typed.ValueSize);
    }

    [Fact]
    public void A_typed_buffer_says_what_it_carries_by_tagging_the_event_struct_with_the_maps_name()
    {
        IBtfTypeGraph Btf(string fixture)
        {
            var elf = Elf(fixture);
            return BtfReader.Read(elf.FindSection(".BTF")!.Data);
        }

        var tag = Assert.Single(Btf("TypedEvents").Types.OfType<IBtfDeclTag>());
        Assert.Equal("nbpf:ringbuf:events", tag.Value);
        Assert.Equal(-1, tag.ComponentIndex); // the struct itself, not one of its members
        Assert.Equal("PacketEvent", Assert.IsAssignableFrom<IBtfStruct>(tag.Target).Name);

        // The untyped buffer carries whatever the program sends: nothing to say.
        Assert.Empty(Btf("Events").Types.OfType<IBtfDeclTag>());
    }

    [Fact]
    public void The_generator_reads_what_a_buffer_carries_from_the_tag()
    {
        var typed = ObjectDescription.Read("TypedEvents", ObjectWriterTests.WriteObject("TypedEvents"));
        var untyped = ObjectDescription.Read("Events", ObjectWriterTests.WriteObject("Events"));

        Assert.Equal("PacketEvent", Assert.IsAssignableFrom<IBtfStruct>(Assert.Single(typed.Maps).Event).Name);
        Assert.Null(Assert.Single(untyped.Maps).Event);
    }

    [KernelFact]
    public void The_host_reads_what_a_typed_buffer_carries()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TypedEvents"));
        var frame = new byte[64];
        frame[0] = 5;
        frame[1] = 1;

        Assert.Equal(1u, obj.Programs["Copies"].TestRun(frame));
        Assert.Equal(1u, obj.Programs["Reserves"].TestRun(frame));

        var events = new List<PacketEvent>();
        using var ring = obj.Maps["events"].AsRingBuf<PacketEvent>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        ring.Consume((scoped ref readonly PacketEvent e) =>
        {
            events.Add(e);
            if (events.Count == 2) stop.Cancel();
        }, stop.Token);

        Assert.Equal(
            [new PacketEvent { Sequence = 1, Tag = 7, First = 5, Second = 1 }, new PacketEvent { Sequence = 2, Tag = 7, First = 5, Second = 1 }],
            events);
    }
}
