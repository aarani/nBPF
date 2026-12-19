namespace Nbpf.Kernel;

/// <summary>
/// What the stubs throw. Programs written against Nbpf.Kernel are compiled to BPF,
/// never run on the host, so a stub that executes is a bug in the caller.
/// </summary>
internal static class KernelOnly
{
    internal static NotSupportedException Exception() =>
        new("This member exists only in code compiled to BPF; it cannot run on the host.");
}
