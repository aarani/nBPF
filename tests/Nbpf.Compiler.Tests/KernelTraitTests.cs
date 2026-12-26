using System.Reflection;
using Xunit;
using Xunit.Sdk;

namespace Nbpf.Compiler.Tests;

/// <summary>CI runs the kernel-gated tests by the trait Category=Kernel, so each of them has to carry it, whatever its class is called.</summary>
public class KernelTraitTests
{
    [Fact]
    public void Every_kernel_gated_test_has_the_trait_CI_selects_it_by()
    {
        var gated = typeof(KernelTraitTests).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods())
            .Where(m => m.GetCustomAttributes().Any(a => a is KernelFactAttribute or KernelTheoryAttribute or TunnelFactAttribute or TunnelTheoryAttribute))
            .ToList();

        Assert.NotEmpty(gated);
        Assert.All(gated, m => Assert.Contains(new KeyValuePair<string, string>("Category", "Kernel"), TraitHelper.GetTraits(m)));
    }
}
