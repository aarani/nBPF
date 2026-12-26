using System.Net;
using System.Net.Sockets;
using System.Text;
using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Shared;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// struct_ops as clang writes it (Fixtures/struct-ops.bpf.c, one congestion control in <c>.struct_ops</c> and one in
/// <c>.struct_ops.link</c>): what is read from the object, and the implementations registered in the kernel and used by a socket.
/// </summary>
public class StructOpsTests
{
    private const int Tcp = 6, TcpCongestion = 13;

    private static readonly byte[] Object = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "struct-ops.bpf.o"));

    private static IReadOnlyList<StructOpsDefinition> Definitions()
    {
        var elf = ElfReader.Read(Object);
        var btf = BtfReader.Read(BtfDatasecFixup.Apply(elf.FindSection(".BTF")!.Data, elf));
        return StructOpsObject.Read(elf, btf);
    }

    [Fact]
    public void Each_variable_is_read_with_the_programs_its_members_name()
    {
        var definitions = Definitions();
        Assert.Equal(
            [("by_map", "tcp_congestion_ops", false), ("by_link", "tcp_congestion_ops", true)],
            definitions.Select(d => (d.Name, d.Structure, d.Link)));

        var byMap = definitions[0];
        Assert.Equal("nbpf_clang", Encoding.ASCII.GetString(byMap.Data, 0, 16).TrimEnd('\0'));
        Assert.Equal(
            [(16, "clang_init"), (24, "clang_ssthresh"), (32, "clang_cong_avoid"), (40, "clang_undo")],
            byMap.Programs.OrderBy(p => p.Key).Select(p => (p.Key, p.Value)));
        Assert.Equal("nbpf_clang_link", Encoding.ASCII.GetString(definitions[1].Data, 0, 16).TrimEnd('\0'));
    }

    // 95 is EOPNOTSUPP: what 6.4 and 6.5 answer BPF_F_LINK with for a structure that has no validate and update (kernel/bpf/bpf_struct_ops.c), which no kernel of
    // CI's matrix does, so the decision is what is tested. 22 is EINVAL, a kernel before 6.4; 12 is ENOMEM, an error of its own.
    [Theory]
    [InlineData(22, StructOpsAttachMechanism.Auto, false, true)]
    [InlineData(22, StructOpsAttachMechanism.Link, false, true)] // the plain map then tells "no links here" apart from another refusal
    [InlineData(22, StructOpsAttachMechanism.Auto, true, true)]
    [InlineData(95, StructOpsAttachMechanism.Auto, false, true)]
    [InlineData(95, StructOpsAttachMechanism.Auto, true, false)]
    [InlineData(95, StructOpsAttachMechanism.Link, false, false)]
    [InlineData(12, StructOpsAttachMechanism.Auto, false, false)]
    public void A_refused_link_map_is_asked_for_without_the_link_only_where_that_can_be_the_answer(
        int errno, StructOpsAttachMechanism mechanism, bool requiresLink, bool retries) =>
        Assert.Equal(retries, BpfStructOps.TriesWithoutLink(errno, mechanism, requiresLink));

    private static void SendWith(string name)
    {
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(1);
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.SetRawSocketOption(Tcp, TcpCongestion, Encoding.ASCII.GetBytes(name));
        client.Connect(listener.LocalEndPoint!);
        using var server = listener.Accept();
        client.Send(new byte[1024]);
        Assert.True(server.Receive(new byte[1024]) > 0);
    }

    [LinuxFact]
    public void A_clang_object_loads_the_programs_its_variables_name()
    {
        if (!KernelFeatures.Running.HasProgramType(BpfProgType.StructOps))
        {
            Assert.Equal("5.6", Assert.Throws<BpfFeatureUnsupportedException>(() => BpfObject.Load(Object)).MinimumKernel);
            return;
        }

        using var obj = BpfObject.Load(Object);
        Assert.Equal(["by_link", "by_map"], obj.StructOps.Keys.Order());
        // The program no structure names is not loaded.
        Assert.Equal(["clang_cong_avoid", "clang_init", "clang_ssthresh", "clang_undo"], obj.Programs.Keys.Order());
    }

    [StructOpsCallsFact]
    public void A_clang_object_registers_its_implementations()
    {
        using var obj = BpfObject.Load(Object);
        var calls = obj.Maps["calls"].AsTyped<uint, ulong>();
        // The struct the kernel keeps such a link in. (BPF_LINK_TYPE_STRUCT_OPS is listed before there is one: 6.1 has it.)
        var links = KernelReleaseGate.Has("6.4", KernelAnswers.HasStruct("bpf_struct_ops_link"));

        using (var registered = obj.StructOps["by_map"].Attach())
        {
            Assert.Equal(links ? StructOpsAttachMechanism.Link : StructOpsAttachMechanism.Map, registered.Mechanism);
            SendWith("nbpf_clang");
            Assert.True(calls[0u] >= 1, "init did not run");
        }

        var linked = obj.StructOps["by_link"];
        Assert.True(linked.RequiresLink);
        Assert.Throws<ArgumentException>(() => linked.Attach(StructOpsAttachMechanism.Map));
        if (!links)
        {
            Assert.Equal("6.4", Assert.Throws<BpfFeatureUnsupportedException>(() => linked.Attach()).MinimumKernel);
            return;
        }

        using var byLink = linked.Attach();
        Assert.Equal((StructOpsAttachMechanism.Link, true), (byLink.Mechanism, byLink.DetachesOnProcessExit));
        var before = calls[0u];
        SendWith("nbpf_clang_link");
        Assert.True(calls[0u] > before, "init did not run");
    }
}

/// <summary>A fact that registers a congestion control and has TCP call into it: skipped where the kernel has no struct_ops, or would panic.</summary>
internal sealed class StructOpsCallsFactAttribute : FactAttribute
{
    public override string? Skip
    {
        get => base.Skip ?? KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.StructOps) ?? PanicReason();
        set => base.Skip = value;
    }

    /// <summary>
    /// A kernel bug: Linux 5.10.276 panics the first time TCP calls into a struct_ops implementation where a mitigation replaces indirect branches with
    /// thunks: SRSO on AMD CPUs, or indirect target selection on Intel ones (in <c>__x86_indirect_its_thunk</c>). No verified program can make a kernel do
    /// that. With <c>spec_rstack_overflow=off</c> the AMD case passes; 5.15.227 and 7.0.14 do not panic either way.
    /// </summary>
    private static string? PanicReason()
    {
        static bool Mitigated(string vulnerability)
        {
            var file = "/sys/devices/system/cpu/vulnerabilities/" + vulnerability;
            return File.Exists(file) && File.ReadAllText(file).StartsWith("Mitigation", StringComparison.Ordinal);
        }

        var version = Environment.OSVersion.Version;
        return version is { Major: 5, Minor: 10 } && (Mitigated("spec_rstack_overflow") || Mitigated("indirect_target_selection"))
            ? "Linux 5.10.276 panics when TCP first calls into a struct_ops implementation with this CPU's SRSO or indirect target selection mitigation on (a kernel bug)."
            : null;
    }
}