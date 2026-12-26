using Nbpf.Core;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Netkit programs written in C# (<c>[Netkit]</c>, sections <c>netkit/primary</c> and <c>netkit/peer</c>): compiled, loaded, attached to a netkit
/// pair and shown frames going both ways.
/// </summary>
public class KernelNetkitTests
{
    [Fact]
    public void Each_end_has_its_own_section()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        Assert.Equal(0, Cli.Run(["ir", IlCorpus.FixturesPath, "--type", "NetkitPrograms"], output, error));

        Assert.Contains("section netkit/primary", output.ToString());
        Assert.Contains("section netkit/peer", output.ToString());
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls, Netkit = true)]
    public void The_programs_drop_and_pass_what_each_end_sends()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("NetkitPrograms"));
        using var pair = TestNetkitPair.Create();
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        using var primary = obj.Programs["FromPrimary"].AttachNetkit(pair.Name);
        using var peer = obj.Programs["FromPeer"].AttachNetkit(pair.Name);
        Assert.Equal((NetkitAttachType.Primary, NetkitAttachType.Peer), (primary.AttachType, peer.AttachType));

        Assert.True(Crosses(pair.Index, pair.PeerIndex, 0x01));
        Assert.False(Crosses(pair.Index, pair.PeerIndex, 0xDD));
        Assert.True(Crosses(pair.PeerIndex, pair.Index, 0x02));
        Assert.False(Crosses(pair.PeerIndex, pair.Index, 0xDD));

        Assert.Equal((2ul, 2ul), (seen[0u], seen[1u]));
    }

    private static bool Crosses(int from, int to, byte mark)
    {
        using var receiver = new TestPacketSocket(to);
        using var sender = new TestPacketSocket(from);
        var frame = new byte[64];
        frame.AsSpan(0, 6).Fill(0xFF);
        frame[6] = 0x02;
        frame[12] = 0x88;
        frame[13] = 0xB5;
        frame.AsSpan(14).Fill(mark);
        sender.SendThatMayBeDropped(frame);
        return receiver.WaitFor(frame, TimeSpan.FromMilliseconds(300));
    }
}
