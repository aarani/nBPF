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

    /// <summary>
    /// Where the maps that say they are pinned by name (libbpf's <c>__uint(pinning, LIBBPF_PIN_BY_NAME)</c>, <c>[PinByName]</c> in C#) are pinned:
    /// the map <c>counts</c> at <c>&lt;root&gt;/counts</c>. Null means <see cref="BpfFs.DefaultPath"/>. A map already pinned there is used instead of a
    /// new one, with what it holds, when its type, key and value sizes, max entries and flags are the object's, and refused otherwise; so is the
    /// map another loader pins there while this one makes its own. A map whose name is no file name (it has a '/', or is "." or "..") is refused.
    /// </summary>
    public string? PinRootPath { get; init; }

    /// <summary>
    /// Maps to pin, by name, at these paths, whether or not the object says they are pinned: reused when pinned there already, as for
    /// <see cref="PinRootPath"/>, which a path here replaces. <c>.data</c> and <c>.bss</c> may be given (their globals then survive a reload, and are
    /// not set to what the object was compiled with when reused); <c>.rodata</c> and <c>.kconfig</c> belong to one load and may not.
    /// </summary>
    public IReadOnlyDictionary<string, string>? MapPinPaths { get; init; }

    /// <summary>
    /// Programs to pin once every one has loaded, by name, at these paths. Something already pinned at one of them fails the load, which unpins what
    /// it had pinned: a program is not reused as a map is (libbpf does not either), so a loader that starts again removes its program pins first
    /// (<see cref="BpfFs.Unpin"/>) or pins at other paths. Its pinned maps and links are not touched by that.
    /// </summary>
    public IReadOnlyDictionary<string, string>? ProgramPinPaths { get; init; }

    /// <summary>
    /// The loaded programs that programs of the object are attached to, by the object's program name: what libbpf's <c>bpf_program__set_attach_target</c> says.
    /// An freplace program (section <c>freplace/function</c>) needs one; an fentry or fexit program with one traces a function of that program rather than of the
    /// kernel. The target is used when the object is loaded, and can be disposed after, though an freplace program then attaches to it only once.
    /// </summary>
    public IReadOnlyDictionary<string, BpfProgramTarget>? AttachTargets { get; init; }

    /// <summary>
    /// Called for every fallback the loader takes: for this load, and later for what is attached or done with its programs, maps and struct_ops, on
    /// whatever thread does it. It should not throw, as what it throws comes out of the call that took the fallback.
    /// </summary>
    public Action<BpfFallback>? OnFallback { get; init; }

    /// <summary>A copy of these options with <paramref name="constants"/> as its <see cref="Constants"/>.</summary>
    public BpfLoadOptions WithConstants(IReadOnlyDictionary<string, long> constants) => new()
    {
        TargetBtf = TargetBtf,
        Features = Features,
        Constants = constants,
        PinRootPath = PinRootPath,
        MapPinPaths = MapPinPaths,
        ProgramPinPaths = ProgramPinPaths,
        AttachTargets = AttachTargets,
        OnFallback = OnFallback,
        DisableGlobalDataMmap = DisableGlobalDataMmap,
        BeforeMapPin = BeforeMapPin,
    };

    /// <summary>Makes the writable global-data sections without <c>BPF_F_MMAPABLE</c>, as a kernel before 5.5 gets them, so that tests can run that path on a newer one.</summary>
    internal bool DisableGlobalDataMmap { get; init; }

    /// <summary>Called with the path just before a map this load made is pinned there, so that tests can pin one first, as a loader that started at the same moment would.</summary>
    internal Action<string>? BeforeMapPin { get; init; }
}
