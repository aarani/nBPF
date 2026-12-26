using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>What the verifier of Linux 7.3 no longer lets a program do with a socket map.</summary>
public class SocketMapDeleteTests
{
    [Theory]
    [InlineData(5, 15, false)]
    [InlineData(7, 2, false)]
    [InlineData(7, 3, true)]
    public void A_tc_program_deletes_from_a_socket_map_only_for_a_target_that_lets_it(int major, int minor, bool refused)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.Fixtures.XdpDrop).Assembly.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith(".RedirectMaps", StringComparison.Ordinal)));

        new IlToIr(model, diagnostics, new CompilerOptions { TargetKernel = new KernelVersion(major, minor) }).BuildModule();

        var errors = diagnostics.Where(d => d.Code == DiagnosticCodes.HelperWrongProgramType).ToList();
        if (!refused)
            Assert.Empty(errors);
        else
            Assert.Contains("'namedSocks' is a socket map, which Tc programs cannot delete from", Assert.Single(errors).Message);
    }
}
