namespace Nbpf.Core;

/// <summary>
/// What a pinned map is opened for (BPF_F_RDONLY, BPF_F_WRONLY). The pin's file mode has to allow it: a service that only reads a map needs no write
/// permission on the pin.
/// </summary>
public enum BpfMapAccess : uint
{
    /// <summary>Read and write.</summary>
    ReadWrite = 0,

    /// <summary>Lookups and enumeration only; the kernel refuses updates and deletes through this fd.</summary>
    ReadOnly = 1u << 3,

    /// <summary>Updates and deletes only.</summary>
    WriteOnly = 1u << 4,
}
