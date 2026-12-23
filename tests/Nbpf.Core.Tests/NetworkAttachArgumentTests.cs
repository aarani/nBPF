using System.Net;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>What the attach methods of the network programs refuse before they ask the kernel anything, so these run anywhere.</summary>
public class NetworkAttachArgumentTests
{
    private static BpfProgram Program(BpfProgType type, string? section = null) => new(new BpfProgHandle(), type, section);

    [LinuxFact]
    public void A_refused_sockmap_attach_gives_the_map_back()
    {
        // Any fd will do to show who keeps it open, so no bpf(2) is needed.
        var file = File.OpenHandle("/dev/null");
        var map = new BpfMapHandle();
        map.SetFd((int)file.DangerousGetHandle());
        file.SetHandleAsInvalid(); // the map handle owns the fd now

        Assert.Throws<ArgumentOutOfRangeException>(() => Program(BpfProgType.SkMsg).AttachSockMap(map, (TargetAttachMechanism)9));

        // A reference still held would keep the handle, and so the map's descriptor, open.
        map.Dispose();
        Assert.True(map.IsClosed);
    }

    [Fact]
    public void A_bare_sk_skb_program_needs_the_part_it_is()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => Program(BpfProgType.SkSkb, "sk_skb").AttachSockMap(new BpfMapHandle()));
        Assert.Contains("SockMapAttachType", refused.Message);
        Assert.Throws<ArgumentException>(() => Program(BpfProgType.SkMsg, "sk_msg").AttachSockMap(new BpfMapHandle(), SockMapAttachType.Verdict));
        Assert.Throws<ArgumentOutOfRangeException>(() => Program(BpfProgType.SkSkb, "sk_skb").AttachSockMap(new BpfMapHandle(), (SockMapAttachType)0));
    }

    [Fact]
    public void A_route_takes_one_program_of_each_hook()
    {
        var destination = IPNetwork.Parse("2001:db8::1/128");
        var lwtIn = Program(BpfProgType.LwtIn);
        var seg6 = Program(BpfProgType.LwtSeg6Local);

        Assert.Throws<ArgumentException>(() => lwtIn.AttachLwtRoute(destination, "lo", alongside: [Program(BpfProgType.LwtIn)]));
        Assert.Throws<ArgumentException>(() => lwtIn.AttachLwtRoute(destination, "lo", alongside: [seg6]));
        Assert.Throws<ArgumentException>(() => seg6.AttachLwtRoute(destination, "lo", alongside: [lwtIn]));
        Assert.Throws<ArgumentException>(() => lwtIn.AttachLwtRoute(destination, "lo", alongside: [Program(BpfProgType.Xdp)]));
        Assert.Throws<ArgumentException>(() => lwtIn.AttachLwtRoute(destination, "lo", headroom: 8, alongside: [Program(BpfProgType.LwtOut)]));
    }
}
