using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Programs on functions the compiler's kernel BTF does not have: their parameters cannot be checked, which is a warning (NBPF3006), not an error.</summary>
[BpfObject]
public static partial class UnknownFunctions
{
    [Kprobe("a_function_of_some_module")]
    public static int Unchecked(int first)
    {
        return first; // warning NBPF3006
    }

    [Kprobe("tcp_v4_connect+0x10")]
    public static int InsideAFunction(ulong first)
    {
        return (int)first; // warning NBPF3006
    }

    [Kprobe("a_function_of_some_module")]
    public static int NothingDeclared(KprobeContext ctx)
    {
        return 0;
    }
}
