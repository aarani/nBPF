using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// What a refused bpf_link on a sockmap or a network namespace is blamed on (see <see cref="TargetAttachment"/>), which needs no kernel: the kernel's
/// answer to the same request with no target is given.
/// </summary>
public class TargetAttachmentTests
{
    private const int EPERM = 1, EINTR = 4, EBADF = 9, EAGAIN = 11, ENOMEM = 12, EINVAL = 22;

    [Theory]
    [InlineData((int)BpfAttachType.SkLookup, "5.9", "is not a network namespace")]
    [InlineData((int)BpfAttachType.FlowDissector, "5.8", "is not a network namespace")]
    [InlineData((int)BpfAttachType.SkMsgVerdict, "6.10", "is not a sockmap or sockhash")]
    public void A_kernel_that_looks_the_target_up_has_the_link_and_the_target_is_wrong(int attachType, string since, string wrong)
    {
        var refused = TargetAttachment.LinkRefusal(-EBADF, "the target", (BpfAttachType)attachType, since);

        Assert.IsType<BpfException>(refused);
        Assert.Equal(EINVAL, refused.Errno);
        Assert.Contains(wrong, refused.Message);
    }

    [Theory]
    [InlineData((int)BpfAttachType.SkLookup, "5.9")]
    [InlineData((int)BpfAttachType.FlowDissector, "5.8")]
    [InlineData((int)BpfAttachType.SkMsgVerdict, "6.10")]
    public void A_kernel_that_refuses_the_request_has_no_link(int attachType, string since)
    {
        var refused = TargetAttachment.LinkRefusal(-EINVAL, "the target", (BpfAttachType)attachType, since);

        Assert.Equal(since, Assert.IsType<BpfFeatureUnsupportedException>(refused).MinimumKernel);
        Assert.Equal(EINVAL, refused.Errno);
    }

    [Theory]
    [InlineData(EPERM)]
    [InlineData(EINTR)]
    [InlineData(EAGAIN)]
    [InlineData(ENOMEM)]
    public void No_answer_says_nothing_about_the_link(int errno)
    {
        var thrown = Assert.ThrowsAny<BpfException>(() => TargetAttachment.LinkRefusal(-errno, "the target", BpfAttachType.SkLookup, "5.9"));

        Assert.IsNotType<BpfFeatureUnsupportedException>(thrown);
        Assert.Equal(errno, thrown.Errno);
    }
}
