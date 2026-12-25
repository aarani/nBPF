using Nbpf.Core.Native;
using Nbpf.Testing;
using Xunit;

namespace Tests;

// A test that loads a program: skipped, with the reason, where it cannot be (not Linux, no privileges, too old a kernel).
public sealed class BpfFactAttribute : FactAttribute
{
    public BpfFactAttribute() => Skip = Requirements.All(
        Requirements.ProgramType(BpfProgType.Xdp),
        Requirements.KernelVersion("5.15"));
}
