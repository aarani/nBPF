using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Layouts are checked against the runtime's own: <c>Unsafe.SizeOf</c> and <c>Marshal.OffsetOf</c>.</summary>
public class TypeLayoutTests
{
    private enum Small : ushort { A = 1 }

    private struct Natural { public byte A; public int B; public short C; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Packed { public byte A; public int B; public short C; }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct PackedTwo { public byte A; public long B; public byte C; }

    private struct Nested { public byte A; public Natural Inner; public Small E; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Empty;

    public static TheoryData<Type> Types => new(
        typeof(Ethhdr), typeof(Iphdr), typeof(Udphdr), typeof(Tcphdr), typeof(Ipv6hdr), typeof(Icmphdr), typeof(Icmp6hdr), typeof(Arphdr), typeof(In6Addr),
        typeof(Natural), typeof(Packed), typeof(PackedTwo), typeof(Nested),
        typeof(Nbpf.Compiler.NegativeFixtures.FlowKey), typeof(Nbpf.Compiler.NegativeFixtures.FlagBits),
        typeof(Nbpf.Compiler.NegativeFixtures.BigScratch), typeof(Nbpf.Compiler.NegativeFixtures.HalfScratch));

    [Theory]
    [MemberData(nameof(Types))]
    public void Size_alignment_and_field_offsets_match_the_runtime(Type type)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(type.Assembly.Location);
        var clr = assembly.Types.Single(t => t.FullName == type.FullName);
        var named = new NamedSig(assembly.Name, clr.FullName, true, new TypeDefinitionRef(assembly, clr.Handle));

        var layout = TypeLayouts.Of(named, out var reason);

        Assert.True(layout is not null, reason);
        var sizeOf = (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;
        Assert.Equal(sizeOf, layout.Size);
        foreach (var field in type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
        {
            Assert.True(layout.Fields.TryGetValue(field.Name, out var ours), $"{type.Name}.{field.Name} missing");
            Assert.Equal((int)Marshal.OffsetOf(type, field.Name), ours.Offset);
        }
    }

    [Fact]
    public void Primitives_enums_and_pointers_have_their_natural_size()
    {
        Assert.Equal(1, TypeLayouts.Of(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.Byte), out _)!.Size);
        Assert.Equal(8, TypeLayouts.Of(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt64), out _)!.Size);
        Assert.Equal(8, TypeLayouts.Of(new PointerSig(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.Byte)), out _)!.Size);
    }

    [Fact]
    public void Types_with_no_memory_layout_say_why()
    {
        Assert.Null(TypeLayouts.Of(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.Double), out var reason));
        Assert.Contains("no BPF representation", reason);

        Assert.Null(TypeLayouts.Of(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.String), out reason));
        Assert.NotNull(reason);
    }
}
