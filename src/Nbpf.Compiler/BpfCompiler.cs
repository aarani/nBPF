using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Object;

namespace Nbpf.Compiler;

/// <summary>How far to compile an object.</summary>
public enum CompileStage
{
    /// <summary>The front end alone: IR and its checks.</summary>
    Ir,

    /// <summary>Through the backend, to BPF instructions.</summary>
    Code,

    /// <summary>Through the object writer, to the bytes of a <c>.bpf.o</c> file.</summary>
    Object,
}

/// <summary>
/// What compiling one object produced. A later stage than was asked for, or one an error stopped before, is null.
/// </summary>
public sealed record ObjectCompilation(BpfObjectModel Model, CompiledModule? Code, byte[]? ObjectFile);

/// <summary>
/// The compiler's pipeline over the objects <see cref="ObjectModelReader"/> finds, as the command line runs it: one <see cref="DiagnosticBag"/> serves
/// every object of an assembly, and once it holds an error nothing further is lowered or written.
/// </summary>
public static class BpfCompiler
{
    /// <summary>The name of the file an object is written to: its class's name alone.</summary>
    public static string FileName(BpfObjectModel model) => model.Type.FullName.Split('.', '+')[^1] + ".bpf.o";

    /// <summary>
    /// Reports objects of one assembly that would be written to the same file. A file is named after its class alone, and Windows and macOS ignore the case
    /// of the name. This error, like any other, stops every object after it being lowered.
    /// </summary>
    public static void CheckObjectNames(IReadOnlyList<BpfObjectModel> models, DiagnosticBag diagnostics)
    {
        foreach (var same in models.GroupBy(FileName, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            diagnostics.Error(DiagnosticCodes.DuplicateObjectName,
                $"[BpfObject] classes {string.Join(" and ", same.Select(m => $"'{m.Name}'"))} would be written to the same file, {same.Key}; give them different names.",
                null, same.First().Name);
    }

    /// <summary>
    /// Compiles one object. The front end runs whatever the diagnostics already hold, so every object's restrictions are reported.
    /// </summary>
    /// <param name="onIr">Called with the front end's IR, errors or not, before the backend, which rewrites it.</param>
    public static ObjectCompilation Compile(BpfObjectModel model, DiagnosticBag diagnostics, CompilerOptions? options = null,
        CompileStage through = CompileStage.Object, Action<IrModule>? onIr = null)
    {
        var module = new IlToIr(model, diagnostics, options).BuildModule();
        onIr?.Invoke(module);
        if (through == CompileStage.Ir || diagnostics.HasErrors)
            return new(model, null, null);

        var code = BackendCompiler.Compile(module, diagnostics);
        var objectFile = through == CompileStage.Object && !diagnostics.HasErrors ? ObjectWriter.Write(code, model, diagnostics) : null;
        return new(model, code, objectFile);
    }
}
