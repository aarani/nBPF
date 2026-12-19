namespace Nbpf.Compiler;

/// <summary>
/// The C# to BPF compiler's command line. It is a separate process so that MSBuild
/// never keeps the compiler's own assemblies loaded and locked (COMPILER.md, decision
/// 6). Commands so far: <c>dump</c> (milestone M1).
/// </summary>
internal static class Program
{
    private static int Main(string[] args) => Cli.Run(args, Console.Out, Console.Error);
}
