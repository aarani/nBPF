using System.Buffers.Binary;

namespace Nbpf.Core.Native;

/// <summary>
/// The rtnetlink messages behind the pre-TCX way to attach a tc program (docs/attach/how-attaching-works.md):
/// make sure the interface has a <c>clsact</c> qdisc, then add a <c>cls_bpf</c> filter
/// in direct-action mode on its ingress or egress hook, and later delete that filter.
/// What `tc qdisc add dev X clsact` and `tc filter add dev X ingress bpf da fd N` send.
/// </summary>
internal static class TcNetlink
{
    // linux/rtnetlink.h
    internal const ushort RTM_NEWQDISC = 36, RTM_NEWTFILTER = 44, RTM_DELTFILTER = 45;
    internal const ushort NLM_F_ECHO = 0x8, NLM_F_REPLACE = 0x100, NLM_F_EXCL = 0x200, NLM_F_CREATE = 0x400;
    internal const ushort TCA_KIND = 1, TCA_OPTIONS = 2;

    // linux/pkt_cls.h
    internal const ushort TCA_BPF_FD = 6, TCA_BPF_NAME = 7, TCA_BPF_FLAGS = 8;
    internal const uint TCA_BPF_FLAG_ACT_DIRECT = 1;

    // linux/pkt_sched.h: the clsact qdisc's handle and parent, and its two hooks.
    internal const uint TC_H_CLSACT = 0xFFFF_FFF1;
    internal const uint ClsactHandle = 0xFFFF_0000;         // TC_H_MAKE(TC_H_CLSACT, 0)
    internal const uint IngressParent = 0xFFFF_FFF2;        // TC_H_MAKE(TC_H_CLSACT, TC_H_MIN_INGRESS)
    internal const uint EgressParent = 0xFFFF_FFF3;         // TC_H_MAKE(TC_H_CLSACT, TC_H_MIN_EGRESS)

    /// <summary>htons(ETH_P_ALL): the filter sees every protocol.</summary>
    internal const ushort AllProtocols = 0x0300;

    /// <summary>The name `tc filter show` lists for nBPF's filters.</summary>
    internal const string FilterName = "nbpf";

    internal const int TcMsgLength = 20;

    /// <summary>A filter as the kernel identifies it: its handle and its priority.</summary>
    internal readonly record struct Filter(uint Handle, ushort Priority);

    /// <summary>
    /// RTM_NEWQDISC for a clsact qdisc. NLM_F_EXCL makes an existing one an EEXIST,
    /// which callers treat as success: the hook is there either way.
    /// </summary>
    internal static byte[] EncodeAddClsact(uint sequence, int ifindex)
    {
        var message = new NetlinkMessageBuilder(
            RTM_NEWQDISC, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        WriteTcMsg(message.Reserve(TcMsgLength), ifindex, ClsactHandle, TC_H_CLSACT, info: 0);
        message.AddString(TCA_KIND, "clsact");
        return message.Build();
    }

    /// <summary>
    /// RTM_NEWTFILTER for a direct-action cls_bpf filter carrying <paramref name="progFd"/>
    /// on <paramref name="parent"/> (<see cref="IngressParent"/> or <see cref="EgressParent"/>).
    /// Handle and priority are left 0 for the kernel to choose, and NLM_F_ECHO asks it to
    /// send the created filter back so they can be read (<see cref="ParseFilter"/>).
    /// </summary>
    internal static byte[] EncodeAddBpfFilter(uint sequence, int ifindex, uint parent, int progFd)
    {
        var message = new NetlinkMessageBuilder(
            RTM_NEWTFILTER,
            RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL | NLM_F_ECHO,
            sequence);
        WriteTcMsg(message.Reserve(TcMsgLength), ifindex, handle: 0, parent, info: AllProtocols);
        message.AddString(TCA_KIND, "bpf");
        int options = message.BeginNested(TCA_OPTIONS);
        message.AddUInt32(TCA_BPF_FD, (uint)progFd);
        message.AddString(TCA_BPF_NAME, FilterName);
        message.AddUInt32(TCA_BPF_FLAGS, TCA_BPF_FLAG_ACT_DIRECT);
        message.EndNested(options);
        return message.Build();
    }

    /// <summary>
    /// RTM_NEWTFILTER that puts <paramref name="progFd"/> into the cls_bpf filter <paramref name="filter"/>, in one step. Without
    /// NLM_F_CREATE, so that a filter that is gone is ENOENT and none is made.
    /// </summary>
    internal static byte[] EncodeReplaceBpfFilter(uint sequence, int ifindex, uint parent, Filter filter, int progFd)
    {
        var message = new NetlinkMessageBuilder(
            RTM_NEWTFILTER, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | NLM_F_REPLACE, sequence);
        WriteTcMsg(message.Reserve(TcMsgLength), ifindex, filter.Handle, parent, info: ((uint)filter.Priority << 16) | AllProtocols);
        message.AddString(TCA_KIND, "bpf");
        int options = message.BeginNested(TCA_OPTIONS);
        message.AddUInt32(TCA_BPF_FD, (uint)progFd);
        message.AddString(TCA_BPF_NAME, FilterName);
        message.AddUInt32(TCA_BPF_FLAGS, TCA_BPF_FLAG_ACT_DIRECT);
        message.EndNested(options);
        return message.Build();
    }

    /// <summary>RTM_DELTFILTER for exactly the filter <paramref name="filter"/>.</summary>
    internal static byte[] EncodeDeleteFilter(uint sequence, int ifindex, uint parent, Filter filter)
    {
        var message = new NetlinkMessageBuilder(
            RTM_DELTFILTER, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK, sequence);
        WriteTcMsg(message.Reserve(TcMsgLength), ifindex, filter.Handle, parent,
            info: ((uint)filter.Priority << 16) | AllProtocols);
        message.AddString(TCA_KIND, "bpf");
        return message.Build();
    }

    /// <summary>The handle and priority in the kernel's echo of a created filter: an
    /// RTM_NEWTFILTER message whose tcmsg carries them (tcm_info = priority &lt;&lt; 16 | protocol).</summary>
    internal static Filter ParseFilter(ReadOnlySpan<byte> echo)
    {
        if (echo.Length < RtNetlink.NlMsgHdrLength + TcMsgLength)
            throw new InvalidDataException($"The kernel's filter echo is {echo.Length} bytes, too short for a tcmsg.");
        var tcmsg = echo[RtNetlink.NlMsgHdrLength..];
        uint handle = BinaryPrimitives.ReadUInt32LittleEndian(tcmsg[8..]);
        uint info = BinaryPrimitives.ReadUInt32LittleEndian(tcmsg[16..]);
        return new Filter(handle, (ushort)(info >> 16));
    }

    /// <summary>struct tcmsg { u8 family; u8 pad1; u16 pad2; s32 ifindex; u32 handle;
    /// u32 parent; u32 info; }, family AF_UNSPEC.</summary>
    private static void WriteTcMsg(Span<byte> tcmsg, int ifindex, uint handle, uint parent, uint info)
    {
        BinaryPrimitives.WriteInt32LittleEndian(tcmsg[4..], ifindex);
        BinaryPrimitives.WriteUInt32LittleEndian(tcmsg[8..], handle);
        BinaryPrimitives.WriteUInt32LittleEndian(tcmsg[12..], parent);
        BinaryPrimitives.WriteUInt32LittleEndian(tcmsg[16..], info);
    }
}
