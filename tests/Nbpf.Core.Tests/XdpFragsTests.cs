using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Multi-buffer XDP: a program of an <c>xdp.frags</c> section is loaded with BPF_F_XDP_HAS_FRAGS, so it takes packets larger than a page,
/// which BPF_PROG_TEST_RUN makes of fragments, and attaches to a device with jumbo frames.
/// </summary>
public class XdpFragsTests
{
    private const int Large = 9000;

    private static readonly byte[] FragsObject = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "xdp-frags.bpf.o"));

    [AttachFeatureFact(XdpFrags = true)]
    public void A_frags_program_sees_a_packet_in_several_buffers()
    {
        using var obj = BpfObject.Load(FragsObject);

        Assert.Equal((uint)Large, obj.Programs["buffer_length"].TestRun(new byte[Large]));
    }

    [AttachFeatureFact(XdpFrags = true)]
    public void Only_a_frags_program_attaches_natively_to_a_device_with_jumbo_frames()
    {
        using var obj = BpfObject.Load(FragsObject);
        using var veth = TestVethPair.Create();
        veth.SetMtu(veth.Index, Large);
        veth.SetMtu(veth.PeerIndex, Large);

        Assert.Throws<BpfException>(() => obj.Programs["pass"].AttachXdp(veth.Index, XdpAttachMode.Native));
        using var attachment = obj.Programs["pass_frags"].AttachXdp(veth.Index, XdpAttachMode.Native);
        Assert.Equal(veth.Index, attachment.InterfaceIndex);
    }

    [LinuxFact]
    public void A_kernel_without_frags_says_which_has_them()
    {
        if (AttachFeatureRequirement.SkipReason(false, false, false, false, false) is not null
            || KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.XdpFrags))
            return;

        var refused = Assert.Throws<BpfFeatureUnsupportedException>(() => BpfObject.Load(FragsObject));
        Assert.Equal("5.18", refused.MinimumKernel);
    }
}
