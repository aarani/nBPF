using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// What a kernel can do, as far as the loader's fallbacks need to know (docs/loader/kernel-feature-probes.md).
/// <see cref="KernelFeatures.Running"/> answers for the running kernel by probing it;
/// pass another implementation via <c>BpfLoadOptions.Features</c> to make the loader
/// behave as it would on a different kernel, which is how the fallbacks are tested.
/// </summary>
public interface IKernelFeatures
{
    /// <summary>Whether maps of this type can be created.</summary>
    bool HasMapType(BpfMapType type);

    /// <summary>Whether programs of this type can be loaded.</summary>
    bool HasProgramType(BpfProgType type);

    /// <summary>Whether programs of <paramref name="programType"/> may call helper
    /// <paramref name="helperId"/>. Helpers are offered per program type, so a helper
    /// can exist in the kernel and still be unavailable to a given type. For a type whose hooks may not call the same helpers
    /// (cgroup_sock_addr, cgroup_sockopt), true if a program for one of its hooks may.</summary>
    bool HasHelper(BpfProgType programType, int helperId);

    /// <summary>Whether the kernel takes BTF that uses <paramref name="feature"/>; the loader rewrites what it does not.
    /// An implementation that does not say answers as the running kernel does.</summary>
    bool HasBtfFeature(BpfBtfFeature feature) => KernelFeatures.Running.HasBtfFeature(feature);

    /// <summary>Whether the kernel can load or attach programs the way <paramref name="feature"/> says; where it cannot, the loader does without.
    /// An implementation that does not say answers as the running kernel does.</summary>
    bool HasAttachFeature(BpfAttachFeature feature) => KernelFeatures.Running.HasAttachFeature(feature);

    /// <summary>Whether the kernel holds global data that every CPU has its own copy of (<c>.percpu</c> sections, Linux 7.3); where it cannot, the
    /// loader makes no map for such a section, and a program that reaches one of its variables is refused. An implementation that does not say
    /// answers as the running kernel does.</summary>
    bool HasPerCpuData => KernelFeatures.Running.HasPerCpuData;

    /// <summary>
    /// Whether the kernel has the batch map commands (<c>BPF_MAP_LOOKUP_BATCH</c> and the rest, 5.6); where it has not, the maps do the same one key at a time.
    /// Which map types have them is another matter, which the kernel says when asked. An implementation that does not say answers as the running kernel does.
    /// </summary>
    bool HasMapBatchOperations => KernelFeatures.Running.HasMapBatchOperations;
}
