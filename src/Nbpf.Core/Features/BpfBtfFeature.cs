namespace Nbpf.Core;

/// <summary>
/// The parts of BTF that arrived after the 5.4 floor. A kernel without one refuses an object's BTF for having it, so the loader rewrites the records that
/// use it into something older before it loads them, as libbpf does (<see cref="IKernelFeatures.HasBtfFeature"/>).
/// </summary>
public enum BpfBtfFeature
{
    /// <summary>A function with global linkage (5.6); before that it is made static.</summary>
    GlobalFunctions,

    /// <summary><c>BTF_KIND_FLOAT</c> (5.13), which becomes an empty struct of the same size.</summary>
    Float,

    /// <summary><c>BTF_KIND_DECL_TAG</c> (5.16), which becomes an integer of one byte.</summary>
    DeclTag,

    /// <summary><c>BTF_KIND_TYPE_TAG</c> (5.17), which becomes a <c>const</c>.</summary>
    TypeTag,

    /// <summary>64-bit enums, <c>BTF_KIND_ENUM64</c>, and the signedness flag of enums (6.0): the first becomes a union, the second is cleared.</summary>
    Enum64,
}
