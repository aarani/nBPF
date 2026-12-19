using Nbpf.Compiler.Fixtures;
using Xunit;

namespace Nbpf.Compiler.Tests;

public class DumpCommandTests
{
    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void Dump_prints_types_attributes_members_and_annotated_IL()
    {
        var (code, output, error) = Run("dump", IlCorpus.FixturesPath);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("class public static Nbpf.Compiler.Fixtures.XdpDrop", output);
        Assert.Contains("[Nbpf.Kernel.BpfObjectAttribute(License = \"GPL\")]", output);
        Assert.Contains("field private static initonly ushort BlockedPort", output);
        Assert.Contains("[Nbpf.Kernel.MaxEntriesAttribute(1)]", output);
        Assert.Contains("method public static Nbpf.Kernel.XdpAction Filter(Nbpf.Kernel.XdpContext ctx)", output);
        Assert.Contains("[Nbpf.Kernel.XdpAttribute]", output);
        Assert.Contains("ldarga.s     ctx", output);
        Assert.Contains("callvirt     instance Nbpf.Kernel.MapValue<!1> Nbpf.Kernel.ArrayMap<uint, ulong>::Lookup(!0)", output);
        Assert.Contains("call         void Nbpf.Kernel.Atomic::Add(ulong&, ulong)", output);
        Assert.Contains("// XdpDrop.cs:", output);
    }

    [Fact]
    public void Dump_filters_by_type_and_method_and_can_leave_the_IL_out()
    {
        var (_, filtered, _) = Run("dump", IlCorpus.FixturesPath, "--type", "xdpdrop", "--method", "filter");
        Assert.Contains("Filter(", filtered);
        Assert.DoesNotContain(".cctor", filtered);

        var (_, shapeOnly, _) = Run("dump", IlCorpus.FixturesPath, "--no-il");
        Assert.Contains("method public static Nbpf.Kernel.XdpAction Filter", shapeOnly);
        Assert.DoesNotContain("IL_0000", shapeOnly);

        var (_, none, _) = Run("dump", IlCorpus.FixturesPath, "--type", "NoSuchType");
        Assert.DoesNotContain("class ", none);
    }

    [Fact]
    public void Dump_works_from_a_different_working_directory_and_with_ref_directories()
    {
        var (code, output, _) = Run("dump", IlCorpus.KernelPath, "--ref", Path.GetDirectoryName(IlCorpus.FixturesPath)!, "--type", "Atomic");

        Assert.Equal(0, code);
        Assert.Contains("class public static Nbpf.Kernel.Atomic", output);
        Assert.Contains("System.Threading.Interlocked::Add", output);
    }

    [Fact]
    public void Usage_errors_exit_2_and_unreadable_input_exits_1()
    {
        Assert.Equal(2, Run().Code);
        Assert.Equal(2, Run("frobnicate").Code);
        Assert.Equal(2, Run("dump").Code);
        Assert.Equal(2, Run("dump", "a.dll", "b.dll").Code);
        Assert.Equal(2, Run("dump", "a.dll", "--bogus").Code);
        Assert.Equal(2, Run("dump", "a.dll", "--type").Code);

        var missing = Run("dump", Path.Combine(AppContext.BaseDirectory, "missing.dll"));
        Assert.Equal(1, missing.Code);
        Assert.Contains("missing.dll", missing.Err);

        // A BPF object is a real file that is not a .NET assembly.
        var notManaged = Run("dump", Path.Combine(AppContext.BaseDirectory, "Oracles", "XdpDrop.bpf.o"));
        Assert.Equal(1, notManaged.Code);
        Assert.Contains("XdpDrop.bpf.o", notManaged.Err);
    }

    [Fact]
    public void Help_prints_usage_to_stdout_and_succeeds()
    {
        var (code, output, _) = Run("--help");

        Assert.Equal(0, code);
        Assert.Contains("usage: nbpf-compiler", output);
    }
}
