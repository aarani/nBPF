using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// What a program on a BPF program's function declares of the parameters (the compiler's decl tag), checked against the function in the target's BTF, which the
/// kernel does not do for fentry and fexit. No kernel is needed.
/// </summary>
public class ProgramTargetTests
{
    /// <summary><c>int f(struct xdp_md *ctx, unsigned int length, _Bool last, long long offset)</c>, global or static.</summary>
    private static IBtfFunc Function(BtfLinkage linkage = BtfLinkage.Global)
    {
        var builder = new BtfBlobBuilder();
        var i32 = builder.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var u32 = builder.AddInt("unsigned int", 4);
        var boolean = builder.AddInt("_Bool", 1, BtfBlobBuilder.IntEncoding.Bool);
        var i64 = builder.AddInt("long long", 8, BtfBlobBuilder.IntEncoding.Signed);
        var context = builder.AddPtr(builder.AddStruct("xdp_md", 0));
        var proto = builder.AddFuncProto(i32, ("ctx", context), ("length", builder.AddTypedef("u32", u32)), ("last", boolean), ("offset", i64));
        builder.AddFunc("f", proto, linkage);
        return (IBtfFunc)BtfReader.Read(builder.Build()).Find("f", BtfKind.Func)!;
    }

    [Theory]
    [InlineData("")]
    [InlineData("p")]
    [InlineData("p,u4,b,s8")]
    [InlineData("u8,u4,u1")] // a pointer as its address, a bool as a byte
    public void Declarations_that_read_what_the_function_has_are_accepted(string declared)
    {
        ProgramTargets.CheckDeclared("p", declared, TracingAttachType.Fentry, Function());
        ProgramTargets.CheckDeclared("p", declared, TracingAttachType.Fexit, Function());
    }

    [Fact]
    public void An_fexit_declares_the_return_value_after_every_parameter()
    {
        ProgramTargets.CheckDeclared("p", "p,u4,b,s8,s4", TracingAttachType.Fexit, Function());
        var refused = Assert.Throws<InvalidOperationException>(() => ProgramTargets.CheckDeclared("p", "p,u4,b,s8,u4", TracingAttachType.Fexit, Function()));
        Assert.Contains("the return value", refused.Message);
        refused = Assert.Throws<InvalidOperationException>(() => ProgramTargets.CheckDeclared("p", "p,u4,b,s8,s4", TracingAttachType.Fentry, Function()));
        Assert.Contains("declares 5 parameters", refused.Message);
    }

    [Theory]
    [InlineData("s4", "a pointer")] // an int where the context is
    [InlineData("p,s4", "an unsigned integer of 4 bytes")]
    [InlineData("p,u8", "an unsigned integer of 4 bytes")]
    [InlineData("p,u4,b,s4", "a signed integer of 8 bytes")]
    [InlineData("p,p", "an unsigned integer of 4 bytes")]
    public void A_parameter_declared_as_something_else_is_refused_saying_what_it_is(string declared, string actual)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => ProgramTargets.CheckDeclared("p", declared, TracingAttachType.Fentry, Function()));
        Assert.Contains($"is {actual}.", refused.Message);
    }

    [Fact]
    public void A_static_functions_arguments_are_the_verifiers_to_judge() =>
        ProgramTargets.CheckDeclared("p", "s4,s4,s4,s4,s4", TracingAttachType.Fentry, Function(BtfLinkage.Static));

    [Theory]
    [InlineData("freplace/packet_verdict", "packet_verdict")]
    [InlineData("freplace/", null)]
    [InlineData("freplace", null)]
    [InlineData("fentry/packet_verdict", null)]
    public void An_freplace_section_names_its_function(string section, string? function) => Assert.Equal(function, ProgramTargets.ParseSection(section));
}
