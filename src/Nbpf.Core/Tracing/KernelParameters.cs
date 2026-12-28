using Nbpf.Btf;

namespace Nbpf.Core;

/// <summary>
/// Parameters of kernel functions that not every release gives the same ones (Linux 7.4 put an idmap before the inode of <c>inode_permission</c>). A program on
/// one reads its arguments by their places, so on a kernel with other parameters it would read other values than it declares, and the verifier need not mind.
/// The compiler says in a decl tag what parameters a program was compiled for, and it is not loaded on a kernel whose function has others.
/// </summary>
internal static class KernelParameters
{
    /// <summary>The text of the decl tag, before the function's name, a colon and the <see cref="Shapes"/> of its parameters.</summary>
    internal const string Tag = "nbpf:kernel:";

    /// <summary>
    /// What of each parameter has to agree, comma separated: the name of the structure or union a pointer points to, <c>*</c> for any other pointer, and
    /// <c>.</c> for what is not a pointer.
    /// </summary>
    internal static string Shapes(IEnumerable<BtfParam> parameters) =>
        string.Join(",", parameters.Where(p => p.Type is not null).Select(p => Strip(p.Type) is IBtfPtr pointer
            ? Strip(pointer.Pointee) is (IBtfStruct or IBtfUnion or IBtfFwd) and var target && target.Name.Length > 0 ? target.Name : "*"
            : "."));

    /// <summary>
    /// Throws where the object was compiled for other parameters than the function of <paramref name="kernel"/>'s has. An object that says nothing (clang's),
    /// and a function the kernel does not have, are left to the load.
    /// </summary>
    internal static void Check(string programName, IBtfTypeGraph? objectBtf, Func<IBtfTypeGraph?> kernel, Version release)
    {
        var declared = objectBtf?.Types.OfType<IBtfDeclTag>()
            .FirstOrDefault(t => t.ComponentIndex == -1 && t.Value.StartsWith(Tag, StringComparison.Ordinal) && t.Target is IBtfFunc f && f.Name == programName)
            ?.Value[Tag.Length..];
        if (declared is null || declared.Split(':') is not [var function, var compiledFor] || kernel()?.Find(function, BtfKind.Func) is not IBtfFunc found)
            return;

        var running = Shapes(found.Proto.Params);
        if (running != compiledFor)
            throw new InvalidOperationException(
                $"'{programName}' reads the parameters of '{function}' and was compiled for ({Describe(compiledFor)}), but on this kernel they are " +
                $"({Describe(running)}): it would read other values than it declares. Compile it with --target-kernel {release.Major}.{release.Minor} " +
                "(NbpfTargetKernel) and declare the parameters this kernel has.");
    }

    private static string Describe(string shapes) =>
        string.Join(", ", shapes.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s switch { "." => "a number", "*" => "a pointer", _ => s + " *" }));

    private static IBtfType? Strip(IBtfType? type) => type switch
    {
        IBtfTypedef t => Strip(t.Target),
        IBtfQualifier q => Strip(q.Target),
        IBtfTypeTag t => Strip(t.Target),
        _ => type,
    };
}
