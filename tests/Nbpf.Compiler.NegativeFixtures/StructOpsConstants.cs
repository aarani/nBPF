using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Constants of a [StructOps] class that the kernel's structure has no one place for (NBPF2007). A constant has no statement to point at, so the test checks
/// which constant each error names.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class StructOpsConstants
{
    [StructOps("tcp_congestion_ops")]
    public static class Members
    {
        public const string Name = "nbpf_consts";
        public const uint Nmae = 1;     // no member of that name
        public const uint Flags = 0;
        public const uint flags = 0;    // the member 'flags' twice
    }
}
