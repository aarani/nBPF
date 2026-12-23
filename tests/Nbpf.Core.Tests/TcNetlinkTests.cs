using System.Buffers.Binary;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The netlink tc fallback, byte for byte, with no socket and no kernel: the clsact
/// qdisc request, the cls_bpf filter request, the delete, and reading the kernel's
/// echo of the created filter. The live round trip is in <see cref="TcAttachTests"/>.
/// </summary>
public class TcNetlinkTests
{
    private const uint Sequence = 7;

    [Fact]
    public void Clsact_qdisc_request_is_encoded_exactly()
    {
        var message = TcNetlink.EncodeAddClsact(Sequence, ifindex: 1);

        byte[] expected =
        [
            // nlmsghdr: length 48, RTM_NEWQDISC (36), REQUEST | ACK | CREATE | EXCL, seq 7, pid 0
            0x30, 0x00, 0x00, 0x00, 0x24, 0x00, 0x05, 0x06, 0x07, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // tcmsg: AF_UNSPEC, pads, ifindex 1, handle ffff:0000, parent TC_H_CLSACT, info 0
            0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0xF1, 0xFF, 0xFF, 0xFF,
            0x00, 0x00, 0x00, 0x00,
            // TCA_KIND "clsact\0", 11 bytes, padded to 12
            0x0B, 0x00, 0x01, 0x00, 0x63, 0x6C, 0x73, 0x61, 0x63, 0x74, 0x00, 0x00,
        ];
        Assert.Equal(expected, message);
    }

    [Fact]
    public void Bpf_filter_request_is_encoded_exactly()
    {
        var message = TcNetlink.EncodeAddBpfFilter(Sequence, ifindex: 1, TcNetlink.EgressParent, progFd: 5);

        byte[] expected =
        [
            // nlmsghdr: length 76, RTM_NEWTFILTER (44), REQUEST | ACK | ECHO | CREATE | EXCL, seq 7
            0x4C, 0x00, 0x00, 0x00, 0x2C, 0x00, 0x0D, 0x06, 0x07, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // tcmsg: ifindex 1, handle 0 (kernel picks), parent clsact egress, info: prio 0, ETH_P_ALL
            0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xF3, 0xFF, 0xFF, 0xFF,
            0x00, 0x03, 0x00, 0x00,
            // TCA_KIND "bpf\0"
            0x08, 0x00, 0x01, 0x00, 0x62, 0x70, 0x66, 0x00,
            // TCA_OPTIONS | NLA_F_NESTED, 32 bytes
            0x20, 0x00, 0x02, 0x80,
            //   TCA_BPF_FD = 5
            0x08, 0x00, 0x06, 0x00, 0x05, 0x00, 0x00, 0x00,
            //   TCA_BPF_NAME "nbpf\0", 9 bytes, padded to 12
            0x09, 0x00, 0x07, 0x00, 0x6E, 0x62, 0x70, 0x66, 0x00, 0x00, 0x00, 0x00,
            //   TCA_BPF_FLAGS = TCA_BPF_FLAG_ACT_DIRECT
            0x08, 0x00, 0x08, 0x00, 0x01, 0x00, 0x00, 0x00,
        ];
        Assert.Equal(expected, message);
    }

    [Fact]
    public void Replace_request_names_the_filter_and_creates_none()
    {
        var message = TcNetlink.EncodeReplaceBpfFilter(Sequence, ifindex: 1, TcNetlink.EgressParent, new TcNetlink.Filter(1, 49152), progFd: 5);

        Assert.Equal(TcNetlink.RTM_NEWTFILTER, BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(4)));
        // NLM_F_REQUEST | NLM_F_ACK | NLM_F_REPLACE, and neither NLM_F_CREATE nor NLM_F_EXCL.
        Assert.Equal(0x105, BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(6)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(message.AsSpan(24)));            // tcm_handle
        Assert.Equal(TcNetlink.EgressParent, BinaryPrimitives.ReadUInt32LittleEndian(message.AsSpan(28)));
        Assert.Equal(49152u << 16 | TcNetlink.AllProtocols, BinaryPrimitives.ReadUInt32LittleEndian(message.AsSpan(32)));
    }

    [Fact]
    public void Delete_request_names_the_exact_filter()
    {
        var message = TcNetlink.EncodeDeleteFilter(
            Sequence, ifindex: 1, TcNetlink.IngressParent, new TcNetlink.Filter(Handle: 1, Priority: 0xC000));

        byte[] expected =
        [
            // nlmsghdr: length 44, RTM_DELTFILTER (45), REQUEST | ACK, seq 7
            0x2C, 0x00, 0x00, 0x00, 0x2D, 0x00, 0x05, 0x00, 0x07, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // tcmsg: ifindex 1, handle 1, parent clsact ingress, info: prio 0xc000, ETH_P_ALL
            0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0xF2, 0xFF, 0xFF, 0xFF,
            0x00, 0x03, 0x00, 0xC0,
            // TCA_KIND "bpf\0"
            0x08, 0x00, 0x01, 0x00, 0x62, 0x70, 0x66, 0x00,
        ];
        Assert.Equal(expected, message);
    }

    [Fact]
    public void Filter_echo_gives_the_handle_and_priority_the_kernel_chose()
    {
        // What the kernel sends back for NLM_F_ECHO: an RTM_NEWTFILTER for the new filter.
        var echo = new byte[RtNetlink.NlMsgHdrLength + TcNetlink.TcMsgLength];
        BinaryPrimitives.WriteUInt32LittleEndian(echo, (uint)echo.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(echo.AsSpan(4), TcNetlink.RTM_NEWTFILTER);
        BinaryPrimitives.WriteUInt32LittleEndian(echo.AsSpan(8), Sequence);
        BinaryPrimitives.WriteUInt32LittleEndian(echo.AsSpan(16 + 8), 1);            // tcm_handle
        BinaryPrimitives.WriteUInt32LittleEndian(echo.AsSpan(16 + 16), 0xC000_0300);  // tcm_info

        Assert.Equal(new TcNetlink.Filter(1, 0xC000), TcNetlink.ParseFilter(echo));

        // And it's found among the messages of a datagram, by type and sequence number.
        var ack = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(ack, 16);
        BinaryPrimitives.WriteUInt16LittleEndian(ack.AsSpan(4), RtNetlink.NLMSG_ERROR);
        BinaryPrimitives.WriteUInt32LittleEndian(ack.AsSpan(8), Sequence);
        var datagram = ack.Concat(echo).ToArray();
        Assert.Equal(echo, RtNetlink.FindMessageOrEmpty(datagram, Sequence, TcNetlink.RTM_NEWTFILTER).ToArray());
        Assert.True(RtNetlink.FindMessageOrEmpty(datagram, Sequence + 1, TcNetlink.RTM_NEWTFILTER).IsEmpty);
    }

    [Fact]
    public void Filter_echo_too_short_for_a_tcmsg_is_rejected()
    {
        Assert.Throws<InvalidDataException>(() => TcNetlink.ParseFilter(new byte[20]));
    }
}
