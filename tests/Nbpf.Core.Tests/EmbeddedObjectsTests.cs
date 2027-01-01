using System.Runtime.Loader;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>A stand-in for a <c>[BpfObject]</c> class: the project file embeds the xdp-drop fixture under the name the build would give it.</summary>
public static class EmbeddedProgram;

/// <summary>A type no assembly has an object for.</summary>
public static class NotEmbeddedProgram;

/// <summary>
/// Finding an object by the type of its program (<see cref="BpfObject.Load(Type, BpfLoadOptions?)"/>). The resource the build step would embed is
/// put in this assembly by the project file, so the lookup runs on any host; what the build step itself does is the compiler tests' business.
/// </summary>
public class EmbeddedObjectsTests
{
    private static readonly byte[] Fixture =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "xdp-drop.bpf.o"));

    [Fact]
    public void An_object_is_named_for_its_assembly_and_the_last_part_of_its_class_name()
    {
        Assert.Equal("Nbpf/Nbpf.Core.Tests/EmbeddedProgram.bpf.o", EmbeddedObjects.ResourceName(typeof(EmbeddedProgram)));
        Assert.Equal("Nbpf/Nbpf.Core.Tests/Inner.bpf.o", EmbeddedObjects.ResourceName(typeof(Outer.Inner)));
    }

    public static class Outer
    {
        public static class Inner;
    }

    [Fact]
    public void The_object_is_read_from_the_assembly_that_has_it()
    {
        // The entry assembly here is the test runner's, which has none: the test assembly, loaded beside it, does.
        Assert.Equal(Fixture, EmbeddedObjects.Read(typeof(EmbeddedProgram)));
    }

    private static readonly System.Reflection.Assembly Application = typeof(BpfObject).Assembly;
    private static readonly System.Reflection.Assembly Library = typeof(EmbeddedObjectsTests).Assembly;
    private static readonly System.Reflection.Assembly OtherLibrary = typeof(FactAttribute).Assembly;

    [Fact]
    public void The_entry_assemblys_copy_is_taken_over_another_that_differs()
    {
        byte[] own = [1], other = [2];

        Assert.Same(own, EmbeddedObjects.Choose(typeof(EmbeddedProgram), [(Library, other), (Application, own)], entry: Application));
        Assert.Null(EmbeddedObjects.Choose(typeof(EmbeddedProgram), [], entry: Application));
    }

    [Fact]
    public void Without_the_entry_assemblys_the_copies_have_to_be_the_same()
    {
        byte[] first = [1], same = [1], other = [2];

        Assert.Same(first, EmbeddedObjects.Choose(typeof(EmbeddedProgram), [(Library, first), (OtherLibrary, same)], entry: Application));

        var refused = Assert.Throws<InvalidOperationException>(
            () => EmbeddedObjects.Choose(typeof(EmbeddedProgram), [(Library, first), (OtherLibrary, other)], entry: null));
        Assert.Contains(Library.GetName().Name!, refused.Message);
        Assert.Contains(OtherLibrary.GetName().Name!, refused.Message);
        Assert.Contains("generated class", refused.Message);
    }

    [Fact]
    public void The_copies_of_the_programs_own_load_context_come_first()
    {
        var context = new AssemblyLoadContext("plugin", isCollectible: true);
        try
        {
            var plugin = context.LoadFromAssemblyPath(Library.Location);
            var program = plugin.GetType(typeof(EmbeddedProgram).FullName!, throwOnError: true)!;
            byte[] own = [1], applications = [2];

            Assert.Same(own, EmbeddedObjects.Choose(program, [(Application, applications), (plugin, own)], entry: Application));
            Assert.Same(applications, EmbeddedObjects.Choose(program, [(Application, applications)], entry: Application));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void A_program_with_no_object_is_an_error_that_says_what_the_build_needs()
    {
        var error = Assert.Throws<FileNotFoundException>(() => EmbeddedObjects.Read(typeof(NotEmbeddedProgram)));

        Assert.Contains("NotEmbeddedProgram", error.Message);
        Assert.Contains("Nbpf/Nbpf.Core.Tests/NotEmbeddedProgram.bpf.o", error.Message);
        Assert.Contains("reference the project that declares the program", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("NbpfEmbedObjects", error.Message);
    }

    [Fact]
    public void A_null_type_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => BpfObject.Load((Type)null!));
    }

    [LinuxFact]
    public void Load_takes_the_object_by_the_type_of_its_program()
    {
        using var obj = BpfObject.Load(typeof(EmbeddedProgram));

        Assert.Contains("xdp_bad_udp", obj.Programs.Keys);
    }

    [LinuxFact]
    public void Load_passes_the_options_on()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            BpfObject.Load(typeof(EmbeddedProgram), new BpfLoadOptions { Constants = new Dictionary<string, long> { ["NoSuchGlobal"] = 1 } }));

        Assert.Contains("NoSuchGlobal", error.Message);
    }
}
