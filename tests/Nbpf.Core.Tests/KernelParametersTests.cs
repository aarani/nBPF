using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>A program compiled for one set of a hook's parameters is not loaded on a kernel whose hook has others.</summary>
public class KernelParametersTests
{
    private static IBtfTypeGraph Object(string compiledFor)
    {
        var b = new BtfBlobBuilder();
        var i = b.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var function = b.AddFunc("OnPermission", b.AddFuncProto(i, ("ctx", b.AddPtr(i))), BtfLinkage.Global);
        b.AddDeclTag($"{KernelParameters.Tag}bpf_lsm_inode_permission:{compiledFor}", function, -1);
        return BtfReader.Read(b.Build());
    }

    private static IBtfTypeGraph Kernel(bool idmap)
    {
        var b = new BtfBlobBuilder();
        var i = b.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var inode = ("inode", b.AddPtr(b.AddStruct("inode", 0)));
        var mask = ("mask", i);
        var proto = idmap ? b.AddFuncProto(i, ("idmap", b.AddPtr(b.AddFwd("mnt_idmap", isUnion: false))), inode, mask) : b.AddFuncProto(i, inode, mask);
        b.AddFunc("bpf_lsm_inode_permission", proto, BtfLinkage.Global);
        return BtfReader.Read(b.Build());
    }

    private static void Check(IBtfTypeGraph? obj, IBtfTypeGraph? kernel) =>
        KernelParameters.Check("OnPermission", obj, () => kernel, new Version(7, 4));

    [Fact]
    public void The_kernels_own_parameters_are_accepted()
    {
        Check(Object("inode,."), Kernel(idmap: false));
        Check(Object("mnt_idmap,inode,."), Kernel(idmap: true));
    }

    [Theory]
    [InlineData("inode,.", true)]
    [InlineData("mnt_idmap,inode,.", false)]
    public void Other_parameters_are_refused_and_the_message_names_the_target(string compiledFor, bool idmap)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => Check(Object(compiledFor), Kernel(idmap)));

        Assert.Contains("'bpf_lsm_inode_permission'", refused.Message);
        Assert.Contains("--target-kernel 7.4", refused.Message);
    }

    [Fact]
    public void What_cannot_be_compared_is_left_to_the_load()
    {
        var b = new BtfBlobBuilder();
        b.AddInt("int", 4);

        Check(null, Kernel(idmap: true));
        Check(Object("inode,."), null);
        Check(Object("inode,."), BtfReader.Read(b.Build()));
    }
}
