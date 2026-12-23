using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The programs on sockets, cgroups, tunnels and netfilter: the sections they are compiled into, what they may take and return.</summary>
public class ProgramTypeTests
{
    private static (List<Diagnostic> Diagnostics, byte[]? Object) Compile(string name, string path)
    {
        var set = new IL.AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(Frontend.ObjectModelReader.Read(set.Open(path), diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var module = new Frontend.IlToIr(model, diagnostics).BuildModule();
        if (diagnostics.HasErrors)
            return ([.. diagnostics], null);
        var compiled = Backend.BackendCompiler.Compile(module, diagnostics);
        var bytes = Object.ObjectWriter.Write(compiled, model, diagnostics);
        return ([.. diagnostics], bytes);
    }

    [Theory]
    [InlineData("CgroupPrograms", "cgroup_skb/egress,cgroup/sock_create,cgroup/connect4,cgroup/dev,cgroup/sysctl,cgroup/setsockopt")]
    [InlineData("SocketPrograms", "sockops,sk_msg,sk_skb/stream_parser,sk_skb/stream_verdict,sk_reuseport,sk_lookup")]
    [InlineData("MigratePrograms", "sk_reuseport/migrate")]
    [InlineData("PacketProgramTypes", "socket,flow_dissector,lwt_xmit")]
    [InlineData("LircPrograms", "lirc_mode2")]
    [InlineData("NetfilterPrograms", "netfilter")]
    [InlineData("SocketVerdicts", "sk_skb/stream_verdict")]
    [InlineData("ContextAccessorPrograms", "cgroup_skb/egress,cgroup/connect6,sockops,sk_msg,sk_lookup,cgroup/setsockopt")]
    public void Each_attribute_puts_its_program_in_the_section_the_loader_reads(string type, string sections)
    {
        var (diagnostics, bytes) = Compile(type, IlCorpus.FixturesPath);

        Assert.Empty(diagnostics);
        var names = Nbpf.Elf.ElfReader.Read(bytes!).Sections.Select(s => s.Name).ToHashSet();
        foreach (var section in sections.Split(','))
            Assert.Contains(section, names);
    }
}
