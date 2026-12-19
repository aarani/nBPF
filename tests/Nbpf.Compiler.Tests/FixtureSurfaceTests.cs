using System.Reflection;
using Nbpf.Compiler.Fixtures;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The C# fixtures carry the metadata the compiler reads: which class is an object,
/// which method is which program type, which field is which map. If a rename in
/// Nbpf.Kernel breaks that, it shows up here before the IL reader exists.
/// </summary>
public class FixtureSurfaceTests
{
    private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void XdpDrop_is_a_BpfObject_with_a_GPL_license()
    {
        var attr = typeof(XdpDrop).GetCustomAttribute<BpfObjectAttribute>();

        Assert.NotNull(attr);
        Assert.Equal("GPL", attr.License);
    }

    [Fact]
    public void XdpDrop_declares_one_xdp_program_taking_the_context_by_value()
    {
        var program = Assert.Single(
            typeof(XdpDrop).GetMethods(AnyStatic), m => m.GetCustomAttribute<XdpAttribute>() is not null);

        Assert.Equal("Filter", program.Name);
        Assert.Equal(typeof(XdpAction), program.ReturnType);
        Assert.Equal([typeof(XdpContext)], program.GetParameters().Select(p => p.ParameterType));
    }

    [Fact]
    public void XdpDrop_declares_the_drop_counter_map_with_one_entry()
    {
        var map = typeof(XdpDrop).GetField("drops", AnyStatic);

        Assert.NotNull(map);
        Assert.Equal(typeof(ArrayMap<uint, ulong>), map.FieldType);
        Assert.Equal(1, map.GetCustomAttribute<MaxEntriesAttribute>()?.MaxEntries);
    }

    [Fact]
    public void XdpDrop_BlockedPort_is_a_readonly_constant_for_rodata()
    {
        var field = typeof(XdpDrop).GetField("BlockedPort", AnyStatic);

        Assert.NotNull(field);
        Assert.True(field.IsInitOnly);
        Assert.Equal((ushort)13132, field.GetValue(null));
    }
}
