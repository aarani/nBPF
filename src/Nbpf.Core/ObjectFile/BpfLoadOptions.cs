using Nbpf.Btf;

namespace Nbpf.Core.ObjectFile;

/// <summary>Options for <see cref="BpfObject.Load(byte[], BpfLoadOptions?)"/>.</summary>
public sealed class BpfLoadOptions
{
    /// <summary>
    /// The BTF to resolve CO-RE relocations against. Null means the running kernel's
    /// vmlinux BTF (<see cref="KernelBtf.LoadVmlinux"/>), which is only consulted when
    /// the object actually carries CO-RE relocations. Supplying a graph explicitly is
    /// how tests and cross-kernel tooling relocate without being on the target kernel.
    /// </summary>
    public IBtfTypeGraph? TargetBtf { get; init; }

    /// <summary>
    /// The kernel capabilities the load-time fallbacks decide by, such as rewriting
    /// bpf_probe_read_kernel to bpf_probe_read before 5.5. Null means probing the
    /// running kernel (<see cref="KernelFeatures.Running"/>). Supplying another
    /// answer is how tests make the loader behave as it would on an older kernel.
    /// </summary>
    public IKernelFeatures? Features { get; init; }

    /// <summary>
    /// Values for the object's read-only globals (<c>static readonly</c> fields in C#, <c>const volatile</c> in C),
    /// by name, written into their <c>.rodata</c> (or <c>.rodata.*</c>) section before it is frozen and before any program is verified, so the
    /// verifier sees them as constants and can prune what they decide. A name that is not a read-only global of
    /// the object, or a value that does not fit the global's size, throws. Null leaves every one at the
    /// value the object was compiled with.
    /// </summary>
    public IReadOnlyDictionary<string, long>? Constants { get; init; }

    /// <summary>Makes the writable global-data sections without <c>BPF_F_MMAPABLE</c>, as a kernel before 5.5 gets them, so that tests can run that path on a newer one.</summary>
    internal bool DisableGlobalDataMmap { get; init; }
}
