namespace Nbpf.Compiler;

/// <summary>
/// The C# to BPF compiler's command line. It is a separate process so that MSBuild
/// never keeps the compiler's own assemblies loaded and locked (docs/compiler/goal-scope-and-decisions.md,
/// decision 6). The commands (<c>dump</c>, <c>ir</c>, <c>asm</c>, <c>obj</c>, <c>verify</c>) are in <see cref="Cli"/>.
/// </summary>
internal static class Program
{
    private static int Main(string[] args) => Cli.Run(args, Console.Out, Console.Error);
}
