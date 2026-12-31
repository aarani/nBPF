using Nbpf.Btf;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Object;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Kernel functions and hooks whose parameters newer releases changed: a program is typed by the target kernel's, and loads only on a kernel that has the
/// parameters it was compiled for.
/// </summary>
public class ChangedPrototypeTests
{
    private static readonly ProbeThread Probe = new();

    private static byte[]? Compile(string type, int major, int minor, out DiagnosticBag diagnostics)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { TargetKernel = new KernelVersion(major, minor) }).BuildModule();
        return diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error)
            ? null
            : ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
    }

    private static string[] Tags(byte[] objectFile) =>
        [.. BtfReader.Read(ElfReader.Read(objectFile).FindSection(".BTF")!.Data).Types.OfType<IBtfDeclTag>()
            .Select(t => t.Value).Where(v => v.StartsWith(KernelParameters.Tag, StringComparison.Ordinal))];

    [Fact]
    public void Every_changed_prototype_is_of_types_the_pinned_kernel_has()
    {
        Assert.NotEmpty(PrototypeChanges.All);
        foreach (var change in PrototypeChanges.All)
        {
            var (parameters, _) = KernelPrototypes.OnTarget(change.Function, change.Since);
            Assert.Equal(change.Parameters.Select(p => p.Name), parameters!.Select(p => p.Name));
            Assert.NotEmpty(KernelPrototypes.Find(change.Function));
        }
    }

    [Theory]
    [InlineData("PermissionBefore74", 5, 15, "inode,.")]
    [InlineData("PermissionBefore74", 7, 3, "inode,.")]
    [InlineData("PermissionFrom74", 7, 4, "mnt_idmap,inode,.")]
    public void A_hook_has_the_parameters_of_the_target_kernel_and_the_object_says_which(string type, int major, int minor, string shapes)
    {
        var bytes = Compile(type, major, minor, out var diagnostics);

        Assert.Empty(diagnostics);
        Assert.Equal([$"{KernelParameters.Tag}bpf_lsm_inode_permission:{shapes}"], Tags(bytes!));
    }

    [Theory]
    [InlineData("PermissionBefore74", 7, 4, "struct mnt_idmap *idmap", "from Linux 7.4")]
    [InlineData("PermissionFrom74", 5, 15, "struct inode *inode, int mask)", "--target-kernel 7.4")]
    public void The_parameters_of_another_release_are_refused_and_the_message_says_which_has_them(string type, int major, int minor, string prototype, string release)
    {
        Compile(type, major, minor, out var diagnostics);

        var refused = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCodes.Signature, refused.Code);
        Assert.Contains(prototype, refused.Message);
        Assert.Contains(release, refused.Message);
    }

    // ------------------------------------------------------------ the running kernel

    /// <summary>Loads and runs one of the two on a kernel that has its parameters, and finds it refused on the others.</summary>
    private static void LoadsWhereTheHookFits(string type, int major, int minor)
    {
        var bytes = Compile(type, major, minor, out var diagnostics)!;
        Assert.Empty(diagnostics);
        var options = new BpfLoadOptions
        {
            Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)Probe.CommLow, ["ExpectedHigh"] = (long)Probe.CommHigh },
        };

        if (Environment.OSVersion.Version >= new Version(7, 4) != (minor == 4))
        {
            var refused = Assert.Throws<InvalidOperationException>(() => BpfObject.Load(bytes, options).Dispose());
            Assert.Contains("--target-kernel", refused.Message);
            return;
        }

        using var obj = BpfObject.Load(bytes, options);
        var file = Path.GetTempFileName();
        try
        {
            using var attachment = new LsmProgram(obj.Programs["OnPermission"]).Attach();
            Probe.Run(() =>
            {
                for (var i = 0; i < 3; i++)
                    File.ReadAllBytes(file);
            });

            var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
            Assert.True(seen[0u] >= 1, "no read was checked");
            // MAY_READ is in it, and it is a set of flags, not the address another argument would be.
            Assert.Equal(4ul, seen[1u] & 4);
            Assert.InRange(seen[1u], 4ul, 0xffffful);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true, MinKernel = "5.15")]
    public void The_program_compiled_before_7_4_loads_only_there() => LoadsWhereTheHookFits("PermissionBefore74", 5, 15);

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true, MinKernel = "5.15")]
    public void The_program_compiled_from_7_4_loads_only_there() => LoadsWhereTheHookFits("PermissionFrom74", 7, 4);
}
