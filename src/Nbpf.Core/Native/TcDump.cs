using System.Buffers.Binary;
using static Nbpf.Core.Native.NetUapi;

namespace Nbpf.Core.Native;

/// <summary>The qdisc of an interface that tc filters hang off, from an RTM_GETQDISC dump.</summary>
internal static class TcQdiscs
{
    /// <summary>The kind ("clsact" or "ingress") of the interface's qdisc with handle ffff:, or null if it has none.</summary>
    internal static string? OfHandle(int interfaceIndex)
    {
        uint sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_GETQDISC, (ushort)(NLM_F_REQUEST | NLM_F_DUMP), sequence);
        request.Reserve(TcNetlink.TcMsgLength);
        // The kernel dumps every interface's qdiscs, whatever the request says.
        foreach (var message in RtNetlink.Dump(request.Build(), sequence, "RTM_GETQDISC"))
        {
            var tcmsg = message.AsSpan(RtNetlink.NlMsgHdrLength);
            if (BinaryPrimitives.ReadInt32LittleEndian(tcmsg[4..]) == interfaceIndex &&
                BinaryPrimitives.ReadUInt32LittleEndian(tcmsg[8..]) == TcNetlink.ClsactHandle)
                return ObjectInfo.Name(RtNetlink.FindAttr(tcmsg[TcNetlink.TcMsgLength..], TCA_KIND));
        }

        return null;
    }
}

/// <summary>The cls_bpf filters of a tc hook, from an RTM_GETTFILTER dump: what <c>tc filter show dev X ingress</c> reads.</summary>
internal static class TcFilterDump
{
    internal static IReadOnlyList<TcFilter> Read(int interfaceIndex, TcAttachType direction)
    {
        uint sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_GETTFILTER, (ushort)(NLM_F_REQUEST | NLM_F_DUMP), sequence);
        var header = request.Reserve(TcNetlink.TcMsgLength);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], interfaceIndex);
        BinaryPrimitives.WriteUInt32LittleEndian(header[12..], direction == TcAttachType.Ingress ? TcNetlink.IngressParent : TcNetlink.EgressParent);

        var filters = new List<TcFilter>();
        foreach (var message in RtNetlink.Dump(request.Build(), sequence, "RTM_GETTFILTER"))
        {
            if (Parse(message) is { } filter)
                filters.Add(filter);
        }

        return filters;
    }

    /// <summary>One RTM_NEWTFILTER message of a dump, or null if it is no cls_bpf filter.</summary>
    internal static TcFilter? Parse(ReadOnlySpan<byte> message)
    {
        var tcmsg = message[RtNetlink.NlMsgHdrLength..];
        uint handle = BinaryPrimitives.ReadUInt32LittleEndian(tcmsg[8..]);
        uint info = BinaryPrimitives.ReadUInt32LittleEndian(tcmsg[16..]);
        var attributes = tcmsg[TcNetlink.TcMsgLength..];
        if (ObjectInfo.Name(RtNetlink.FindAttr(attributes, TCA_KIND)) != "bpf")
            return null;
        // Each priority is listed once on its own too, with no options: the filters at it follow.
        var options = RtNetlink.FindAttr(attributes, TCA_OPTIONS);
        if (options.IsEmpty)
            return null;

        var flags = UInt32(options, TCA_BPF_FLAGS) ?? 0;
        return new TcFilter(
            (ushort)(info >> 16),
            handle,
            // The protocol is in network byte order, as it is in a packet.
            BinaryPrimitives.ReverseEndianness((ushort)info),
            UInt32(attributes, TCA_CHAIN) ?? 0,
            UInt32(options, TCA_BPF_ID),
            ObjectInfo.Name(RtNetlink.FindAttr(options, TCA_BPF_NAME)),
            (flags & TCA_BPF_FLAG_ACT_DIRECT) != 0,
            UInt32(options, TCA_BPF_CLASSID));

        static uint? UInt32(ReadOnlySpan<byte> attributes, ushort type)
        {
            var value = RtNetlink.FindAttr(attributes, type);
            return value.Length < sizeof(uint) ? null : BinaryPrimitives.ReadUInt32LittleEndian(value);
        }
    }
}
