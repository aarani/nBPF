using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Object;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The key and value limits of <c>MapLimits</c> against the running kernel, a map at a time: what is at the limit is created, and what is over it, built
/// with the check off, is not.
/// </summary>
public class KernelMapSizeTests
{
    /// <summary>One object of <c>MapSizes</c> with one of its maps, built for the running kernel.</summary>
    private static byte[] Compile(string type, string map, bool check)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
        model.Maps.RemoveAll(m => m.Name != map);
        Assert.Single(model.Maps);
        var version = Environment.OSVersion.Version;
        var options = new CompilerOptions { TargetKernel = new KernelVersion(version.Major, version.Minor), CheckMapSizes = check };
        var module = new IlToIr(model, diagnostics, options).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    private static void Creates(string map, string type = "MapSizesAtTheLimits")
    {
        using var obj = BpfObject.Load(Compile(type, map, check: true));
        Assert.Contains(map, obj.Maps.Keys);
    }

    private static void Refuses(string map, string type = "MapSizesOverTheLimits")
    {
        var bytes = Compile(type, map, check: false);

        var refused = Assert.ThrowsAny<BpfException>(() => BpfObject.Load(bytes).Dispose());
        Assert.Contains("BPF_MAP_CREATE", refused.Message);
    }

    [KernelTheory]
    [InlineData("hashed")]
    [InlineData("recent")]
    [InlineData("perCpuHashed")]
    [InlineData("perCpuRecent")]
    [InlineData("indexed")]
    [InlineData("perCpuIndexed")]
    [InlineData("queued")]
    [InlineData("stacked")]
    [InlineData("routes")]
    [InlineData("sockets")]
    [InlineData("perSocket")]
    [InlineData("perTask")]
    [InlineData("perCgroup")]
    [InlineData("perCgroupAndCpu")]
    [InlineData("nested")]
    public void A_map_at_the_limit_is_created(string map) => Creates(map);

    [KernelFact(MinKernel = "5.16")]
    public void A_bloom_filter_at_the_limit_is_created() => Creates("seen");

    [KernelTheory]
    [InlineData("hashed")]
    [InlineData("wideKeyed")]
    [InlineData("perCpuHashed")]
    [InlineData("perCpuRecent")]
    [InlineData("perCpuIndexed")]
    [InlineData("queued")]
    [InlineData("stacked")]
    [InlineData("longKeyed")]
    [InlineData("bigRoutes")]
    [InlineData("sockets")]
    [InlineData("perSocket")]
    [InlineData("perTask")]
    [InlineData("perCgroup")]
    [InlineData("perCgroupAndCpu")]
    [InlineData("nested")]
    public void A_map_over_the_limit_is_refused_by_the_kernel_too(string map) => Refuses(map);

    // Each of these needs a kernel that has the map type, or the refusal would say nothing of the size.
    [KernelFact(MinKernel = "5.16")]
    public void A_bloom_filter_over_the_limit_is_refused_by_the_kernel_too() => Refuses("seen");

    [KernelFact]
    public void Inode_storage_over_the_limit_is_refused_by_the_kernel_too() => Refuses("perInode");

    [KernelFact(MinKernel = "6.2")]
    public void Cgroup_local_storage_over_the_limit_is_refused_by_the_kernel_too() => Refuses("perCgrp");

    [KernelTheory]
    [InlineData("indexed")]
    [InlineData("routes")]
    public void A_size_older_kernels_refuse_is_refused_by_those_and_created_by_the_others(string map)
    {
        var version = Environment.OSVersion.Version;
        if (version < (map == "indexed" ? new Version(6, 0) : new Version(6, 13)))
            Refuses(map, "MapSizesOfOlderKernels");
        else
            Creates(map, "MapSizesOfOlderKernels");
    }
}
