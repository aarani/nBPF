using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Shared;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>The records an older kernel does not know, rewritten into ones it does, and the probes that say which kernel is which.</summary>
public class BtfSanitizerTests
{
    private const uint Int32Id = 1;

    /// <summary>One of everything that arrived after 5.4.</summary>
    private static byte[] Newer()
    {
        var b = new BtfBlobBuilder();
        var i = b.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);                 // 1
        var proto = b.AddFuncProto(i, ("a", i));                                      // 2
        b.AddFunc("shared", proto, BtfLinkage.Global);                                // 3
        b.AddFloat("double", 8);                                                      // 4
        var v = b.AddVar("flag", i, BtfLinkage.Global);                               // 5
        b.AddDeclTag("nbpf:tag", v, -1);                                              // 6
        var tagged = b.AddTypeTag("user", i);                                         // 7
        b.AddPtr(tagged);                                                             // 8
        b.AddEnum("sign", 4, signed: true, ("minus", -1));                            // 9
        b.AddEnum64("wide", 8, signed: true, ("big", 1UL << 40), ("small", 1));       // 10
        return b.Build();
    }

    private static IBtfTypeGraph Sanitized(params BpfBtfFeature[] missing) =>
        BtfReader.Read(BtfSanitizer.Apply(Newer(), f => !missing.Contains(f)));

    [Fact]
    public void A_kernel_that_has_everything_gets_the_btf_as_it_is()
    {
        var btf = Newer();

        Assert.Same(btf, BtfSanitizer.Apply(btf, _ => true));
    }

    [Fact]
    public void Only_what_the_btf_uses_is_asked_about_and_once()
    {
        var b = new BtfBlobBuilder();
        b.AddFloat("float", 4);
        b.AddFloat("double", 8);
        var asked = new List<BpfBtfFeature>();

        BtfSanitizer.Apply(b.Build(), f => { asked.Add(f); return true; });

        Assert.Equal([BpfBtfFeature.Float], asked);
    }

    [Fact]
    public void A_global_function_becomes_static()
    {
        var func = (IBtfFunc)Sanitized(BpfBtfFeature.GlobalFunctions).Types[2];

        Assert.Equal(BtfLinkage.Static, func.Linkage);
        Assert.Equal("shared", func.Name);
        Assert.Equal(2, func.Proto.Id);
    }

    [Fact]
    public void A_float_becomes_an_anonymous_struct_of_its_size()
    {
        var type = Assert.IsAssignableFrom<IBtfStruct>(Sanitized(BpfBtfFeature.Float).Types[3]);

        Assert.Equal((8, "", 0), (type.SizeBytes, type.Name, type.Members.Count));
    }

    [Fact]
    public void A_decl_tag_becomes_an_integer_of_one_byte()
    {
        var type = Assert.IsAssignableFrom<IBtfInt>(Sanitized(BpfBtfFeature.DeclTag).Types[5]);

        Assert.Equal((1, (byte)8), (type.SizeBytes, type.Bits));
    }

    [Fact]
    public void A_type_tag_becomes_a_const_of_the_same_type()
    {
        var btf = Sanitized(BpfBtfFeature.TypeTag);

        var qualifier = Assert.IsAssignableFrom<IBtfConst>(btf.Types[6]);
        Assert.Equal((int)Int32Id, qualifier.Target!.Id);
        Assert.Equal(7, ((IBtfPtr)btf.Types[7]).Pointee!.Id);
    }

    [Fact]
    public void Enum64_becomes_a_union_and_enums_lose_their_sign()
    {
        var btf = Sanitized(BpfBtfFeature.Enum64);

        Assert.False(((IBtfEnum)btf.Types[8]).IsSigned);
        var union = Assert.IsAssignableFrom<IBtfUnion>(btf.Types[9]);
        Assert.Equal(("wide", 8), (union.Name, union.SizeBytes));
        Assert.Equal(["big", "small"], union.Members.Select(m => m.Name));
        Assert.All(union.Members, m =>
        {
            Assert.Equal(0u, m.BitOffset);
            var type = Assert.IsAssignableFrom<IBtfInt>(m.Type);
            Assert.Equal(("enum64_placeholder", 1, 11), (type.Name, type.SizeBytes, type.Id)); // added after the last
        });
    }

    [Fact]
    public void Nothing_moves_to_another_id()
    {
        var before = BtfReader.Read(Newer()).Types.Where(t => t.Kind != BtfKind.Void).Select(t => t.Id);
        var after = Sanitized(Enum.GetValues<BpfBtfFeature>()).Types.Where(t => t.Kind != BtfKind.Void).Select(t => t.Id);

        Assert.Equal(before.Append(11), after); // only the placeholder is new
    }

    [Theory]
    [InlineData(BpfBtfFeature.GlobalFunctions)]
    [InlineData(BpfBtfFeature.Float)]
    [InlineData(BpfBtfFeature.DeclTag)]
    [InlineData(BpfBtfFeature.TypeTag)]
    [InlineData(BpfBtfFeature.Enum64)]
    public void Each_probe_is_well_formed_btf_that_uses_its_feature(BpfBtfFeature feature)
    {
        var blob = BtfProbes.Blob(feature);

        BtfReader.Read(blob);
        // Sanitizing for a kernel without it changes the probe, so the probe does use it.
        Assert.NotEqual(blob, BtfSanitizer.Apply(blob, f => f != feature));
    }

    // ------------------------------------------------------------ the running kernel

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(BpfBtfFeature.GlobalFunctions, 5, 6)]
    [InlineData(BpfBtfFeature.Float, 5, 13)]
    [InlineData(BpfBtfFeature.DeclTag, 5, 16)]
    [InlineData(BpfBtfFeature.TypeTag, 5, 17)]
    [InlineData(BpfBtfFeature.Enum64, 6, 0)]
    public void A_probe_answers_as_the_kernel_release_says(BpfBtfFeature feature, int major, int minor)
    {
        var has = KernelReleaseGate.Has($"{major}.{minor}", KernelLoads(Using(feature)));

        Assert.Equal(has, KernelFeatures.Running.HasBtfFeature(feature));
    }

    /// <summary>BTF that uses <paramref name="feature"/>, built here and not the probe's own blob, so that the probe is held to what the kernel says.</summary>
    private static byte[] Using(BpfBtfFeature feature)
    {
        var b = new BtfBlobBuilder();
        var i = b.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        switch (feature)
        {
            case BpfBtfFeature.GlobalFunctions: b.AddFunc("shared", b.AddFuncProto(i, ("a", i)), BtfLinkage.Global); break;
            case BpfBtfFeature.Float: b.AddFloat("double", 8); break;
            case BpfBtfFeature.DeclTag: b.AddDeclTag("nbpf:tag", b.AddVar("flag", i, BtfLinkage.Global), -1); break;
            case BpfBtfFeature.TypeTag: b.AddPtr(b.AddTypeTag("user", i)); break;
            case BpfBtfFeature.Enum64: b.AddEnum64("wide", 8, signed: true, ("big", 1UL << 40)); break;
            default: throw new ArgumentOutOfRangeException(nameof(feature), feature, null);
        }

        return b.Build();
    }

    private static bool KernelLoads(byte[] btf)
    {
        const int EINVAL = 22;
        try
        {
            using var handle = BpfSyscall.LoadBtf(btf);
            return true;
        }
        catch (BpfException refused) when (refused.Errno == EINVAL)
        {
            return false;
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void The_running_kernel_loads_the_newest_btf_once_sanitized_for_it()
    {
        using var handle = BpfSyscall.LoadBtf(BtfSanitizer.Apply(Newer(), KernelFeatures.Running.HasBtfFeature));

        Assert.False(handle.IsInvalid);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Btf_the_kernel_refuses_says_why()
    {
        var b = new BtfBlobBuilder();
        var i = b.AddInt("int", 4);
        b.AddFunc("not a name", b.AddFuncProto(i), BtfLinkage.Static);

        var refused = Assert.Throws<BpfException>(() => BpfSyscall.LoadBtf(b.Build()));

        Assert.StartsWith("BPF_BTF_LOAD failed with errno 22.", refused.Message);
        Assert.Contains("Invalid name", refused.Message);
    }
}
