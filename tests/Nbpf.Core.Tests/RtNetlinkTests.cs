using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The netlink XDP attach, byte for byte, with no socket and no kernel: the request
/// that RTM_SETLINK sends, and the acks it gets back in each shape kernels send them.
/// The live round trip is in <see cref="XdpAttachTests"/>.
/// </summary>
public class RtNetlinkTests
{
    private const uint Sequence = 7;

    [Fact]
    public void Attach_request_is_encoded_exactly()
    {
        // ifindex 1 (lo), program fd 5, XDP_FLAGS_SKB_MODE | XDP_FLAGS_UPDATE_IF_NOEXIST.
        var message = RtNetlink.EncodeSetXdp(Sequence, ifindex: 1, progFd: 5, xdpFlags: 2 | 1);

        byte[] expected =
        [
            // nlmsghdr: length 52, RTM_SETLINK (19), NLM_F_REQUEST | NLM_F_ACK, seq 7, pid 0
            0x34, 0x00, 0x00, 0x00, 0x13, 0x00, 0x05, 0x00, 0x07, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // ifinfomsg: AF_UNSPEC, pad, type 0, ifindex 1, flags 0, change 0
            0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // IFLA_XDP (43) | NLA_F_NESTED, 20 bytes including the two attributes below
            0x14, 0x00, 0x2B, 0x80,
            //   IFLA_XDP_FD (1) = 5
            0x08, 0x00, 0x01, 0x00, 0x05, 0x00, 0x00, 0x00,
            //   IFLA_XDP_FLAGS (3) = 3
            0x08, 0x00, 0x03, 0x00, 0x03, 0x00, 0x00, 0x00,
        ];
        Assert.Equal(expected, message);
    }

    [Fact]
    public void String_attribute_ends_in_a_nul_and_is_padded()
    {
        var message = new NetlinkMessageBuilder(0, 0, Sequence);
        message.AddString(2, "clsact");

        // Length 11 (header, six letters, NUL), type 2, then one byte of padding.
        byte[] expected = [0x0B, 0x00, 0x02, 0x00, .. "clsact"u8, 0x00, 0x00];
        Assert.Equal(expected, message.Build()[RtNetlink.NlMsgHdrLength..]);
    }

    [Fact]
    public void String_attribute_of_any_length_is_refused_not_fatal()
    {
        var message = new NetlinkMessageBuilder(0, 0, Sequence);

        Assert.Throws<ArgumentException>(() => message.AddString(2, new string('x', 4 << 20)));
        Assert.Equal(RtNetlink.NlMsgHdrLength, message.Build().Length);
    }

    [Fact]
    public void Detach_request_carries_fd_minus_one()
    {
        var message = RtNetlink.EncodeSetXdp(Sequence, ifindex: 3, progFd: RtNetlink.DetachFd, xdpFlags: 2);

        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(20)));    // ifindex
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(40)));   // IFLA_XDP_FD
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(message.AsSpan(48)));  // flags, no NOEXIST
    }

    [Fact]
    public void Expected_fd_follows_the_flags()
    {
        // XDP_FLAGS_SKB_MODE | XDP_FLAGS_REPLACE, expecting program fd 5.
        var message = RtNetlink.EncodeSetXdp(
            Sequence, ifindex: 3, progFd: RtNetlink.DetachFd, xdpFlags: 2 | 16, expectedFd: 5);

        Assert.Equal(60, message.Length);
        Assert.Equal(60u, BinaryPrimitives.ReadUInt32LittleEndian(message));
        Assert.Equal(28, BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(32))); // IFLA_XDP
        Assert.Equal<byte>([0x08, 0x00, 0x08, 0x00, 0x05, 0x00, 0x00, 0x00], message[52..]);
    }

    [Fact]
    public void Program_ids_are_read_from_a_link_message()
    {
        var link = new NetlinkMessageBuilder(RtNetlink.RTM_NEWLINK, 0, Sequence);
        link.Reserve(RtNetlink.IfInfoMsgLength);
        link.AddString(TestVethPair.IFLA_IFNAME, "lo");
        int xdp = link.BeginNested(RtNetlink.IFLA_XDP);
        link.AddUInt32(RtNetlink.IFLA_XDP_SKB_PROG_ID, 42);
        link.EndNested(xdp);

        Assert.Equal(new RtNetlink.XdpProgramIds(0, 42, 0), RtNetlink.ParseXdpProgramIds(link.Build()));
    }

    [Fact]
    public void Replace_request_names_the_program_it_expects_to_replace()
    {
        var plain = RtNetlink.EncodeSetXdp(Sequence, ifindex: 1, progFd: 5, xdpFlags: 16);
        var message = RtNetlink.EncodeSetXdp(Sequence, ifindex: 1, progFd: 5, xdpFlags: 16, expectedFd: 7);

        Assert.Equal(plain.Length + 8, message.Length);
        Assert.Equal((uint)message.Length, BinaryPrimitives.ReadUInt32LittleEndian(message));
        Assert.Equal(plain.AsSpan(36).ToArray(), message.AsSpan(36, plain.Length - 36).ToArray()); // the program and the flags, as before
        Assert.Equal(28, BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(32)));              // IFLA_XDP's length
        Assert.Equal(new byte[] { 8, 0, 8, 0, 7, 0, 0, 0 }, message.AsSpan(plain.Length).ToArray()); // IFLA_XDP_EXPECTED_FD
    }

    [Fact]
    public void Success_ack_has_no_errno_and_no_message()
    {
        var ack = RtNetlink.ParseAck(Ack(error: 0, RtNetlink.NLM_F_CAPPED), Sequence);

        Assert.Equal(new RtNetlink.Ack(0, null), ack);
    }

    [Fact]
    public void Capped_error_ack_carries_the_kernel_message()
    {
        // What 4.12+ sends with NETLINK_CAP_ACK and NETLINK_EXT_ACK set: the errno, our
        // header alone, then the reason as an attribute.
        var datagram = Ack(-16, RtNetlink.NLM_F_CAPPED | RtNetlink.NLM_F_ACK_TLVS,
            extAckMessage: "XDP program already attached");

        var ack = RtNetlink.ParseAck(datagram, Sequence);

        Assert.Equal(new RtNetlink.Ack(16, "XDP program already attached"), ack);
    }

    [Fact]
    public void Uncapped_error_ack_skips_the_echoed_request_to_find_the_message()
    {
        // Without NETLINK_CAP_ACK an error echoes the whole request (52 bytes here)
        // before the attributes.
        var request = RtNetlink.EncodeSetXdp(Sequence, 1, 5, 2);
        var datagram = Ack(-16, RtNetlink.NLM_F_ACK_TLVS, echoed: request, extAckMessage: "busy");

        Assert.Equal(new RtNetlink.Ack(16, "busy"), RtNetlink.ParseAck(datagram, Sequence));
    }

    [Fact]
    public void Error_ack_from_a_kernel_without_extended_acks_is_just_the_errno()
    {
        var request = RtNetlink.EncodeSetXdp(Sequence, 1, 5, 2);
        var datagram = Ack(-95, flags: 0, echoed: request);

        Assert.Equal(new RtNetlink.Ack(95, null), RtNetlink.ParseAck(datagram, Sequence));
    }

    [Fact]
    public void Ack_for_another_request_is_not_ours()
    {
        Assert.Null(RtNetlink.ParseAck(Ack(0, RtNetlink.NLM_F_CAPPED, sequence: Sequence + 1), Sequence));
    }

    [Fact]
    public void Ack_is_found_after_other_messages_in_the_same_datagram()
    {
        // A stray NLMSG_NOOP (1) for another sequence, then our ack.
        var noop = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(noop, 16);
        BinaryPrimitives.WriteUInt16LittleEndian(noop.AsSpan(4), 1);
        var datagram = noop.Concat(Ack(-19, RtNetlink.NLM_F_CAPPED)).ToArray();

        Assert.Equal(new RtNetlink.Ack(19, null), RtNetlink.ParseAck(datagram, Sequence));
    }

    [Fact]
    public void Message_longer_than_the_datagram_is_rejected()
    {
        var datagram = Ack(0, RtNetlink.NLM_F_CAPPED);
        BinaryPrimitives.WriteUInt32LittleEndian(datagram, (uint)datagram.Length + 4);

        Assert.Throws<InvalidDataException>(() => RtNetlink.ParseAck(datagram, Sequence));
    }

    /// <summary>
    /// One NLMSG_ERROR message: nlmsghdr, then struct nlmsgerr (the errno and the
    /// header of the request it answers, or the whole request when
    /// <paramref name="echoed"/> is given), then an optional NLMSGERR_ATTR_MSG.
    /// </summary>
    private static byte[] Ack(
        int error, ushort flags, byte[]? echoed = null, string? extAckMessage = null,
        uint sequence = Sequence)
    {
        echoed ??= RtNetlink.EncodeSetXdp(sequence, 1, 5, 2)[..RtNetlink.NlMsgHdrLength];
        int echoedLength = Align4(echoed.Length);

        byte[] text = extAckMessage is null ? [] : [.. Encoding.UTF8.GetBytes(extAckMessage), 0];
        int attrLength = extAckMessage is null ? 0 : RtNetlink.NlAttrHdrLength + text.Length;

        int length = RtNetlink.NlMsgHdrLength + sizeof(int) + echoedLength + Align4(attrLength);
        var message = new byte[length];
        var span = message.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)length);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], RtNetlink.NLMSG_ERROR);
        BinaryPrimitives.WriteUInt16LittleEndian(span[6..], flags);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..], sequence);
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..], 4242); // our port id

        var payload = span[RtNetlink.NlMsgHdrLength..];
        BinaryPrimitives.WriteInt32LittleEndian(payload, error);
        echoed.CopyTo(payload[sizeof(int)..]);

        if (extAckMessage is not null)
        {
            var attr = payload[(sizeof(int) + echoedLength)..];
            BinaryPrimitives.WriteUInt16LittleEndian(attr, (ushort)attrLength);
            BinaryPrimitives.WriteUInt16LittleEndian(attr[2..], RtNetlink.NLMSGERR_ATTR_MSG);
            text.CopyTo(attr[RtNetlink.NlAttrHdrLength..]);
        }
        return message;
    }

    private static int Align4(int length) => (length + 3) & ~3;
}
