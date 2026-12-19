namespace Nbpf.Compiler;

/// <summary>
/// The C# to BPF compiler's command line. It is a separate process so that MSBuild
/// never keeps the compiler's own assemblies loaded and locked (COMPILER.md, decision
/// 6). Milestone M0 is the skeleton only: the commands arrive from M1 on.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        Console.Error.WriteLine("nbpf-compiler: nothing is implemented yet (COMPILER.md, milestone M1 adds `dump`).");
        return args.Length == 0 ? 0 : 2;
    }
}
