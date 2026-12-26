using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.IL;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Tests;

/// <summary>The assemblies the IL reader tests run over, opened once.</summary>
internal static class IlCorpus
{
    internal static readonly string FixturesPath = typeof(XdpDrop).Assembly.Location;
    internal static readonly string KernelPath = typeof(ArrayMap<,>).Assembly.Location;

    /// <summary>
    /// Real code of every shape the runtime produces: the tiny fixtures, the Kernel surface,
    /// and three large assemblies that between them have generics, switches, try/finally,
    /// lambdas, async state machines, unsafe code and function pointers.
    /// </summary>
    internal static readonly string[] OraclePaths =
    [
        FixturesPath,
        KernelPath,
        typeof(IlDumper).Assembly.Location,
        typeof(Nbpf.Core.BpfProgram).Assembly.Location,
        typeof(IlCorpus).Assembly.Location,
    ];

    private static readonly Lazy<AssemblySet> SetLazy = new(() =>
    {
        var set = new AssemblySet();
        set.Open(FixturesPath);
        return set;
    });

    internal static AssemblySet Set => SetLazy.Value;

    internal static LoadedAssembly Fixtures => Set.Find("Nbpf.Compiler.Fixtures")!;

    internal static LoadedAssembly Kernel => Set.Find("Nbpf.Kernel")!;

    /// <summary>The generated kernel types: their own assembly, so that Nbpf.Kernel holds nothing derived from the kernel's internals.</summary>
    internal static LoadedAssembly KernelTypes => Set.Find("Nbpf.Kernel.Types")!;

    /// <summary>The networking package of the kernel types, which holds the structures of the network that are not in the core (<c>Sctphdr</c>).</summary>
    internal static LoadedAssembly KernelNet => Set.Open(typeof(Nbpf.Kernel.Structs.Sctphdr).Assembly.Location);

    /// <summary>The assemblies a program is written against.</summary>
    internal static IEnumerable<LoadedAssembly> KernelSurface => [Kernel, KernelTypes, KernelNet];

    internal static ClrType Type(LoadedAssembly assembly, string fullName) =>
        assembly.Types.Single(t => t.FullName == fullName);

    internal static ClrMethod Method(LoadedAssembly assembly, string typeName, string methodName) =>
        Type(assembly, typeName).Methods.Single(m => m.Name == methodName);

    internal static ClrMethod Filter => Method(Fixtures, "Nbpf.Compiler.Fixtures.XdpDrop", "Filter");
}
