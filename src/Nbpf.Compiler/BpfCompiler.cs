using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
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
/// What compiling one object produced. A stage is null when it was not asked for, when an error stopped the compilation before it, and when the stage itself
/// reported an error: <see cref="Code"/> is all of the object's functions or null, never the ones that could be lowered beside one that could not.
/// </summary>
public sealed record ObjectCompilation(BpfObjectModel Model, CompiledModule? Code, byte[]? ObjectFile);

/// <summary>
/// One object compiled on its own, with what it reports kept apart by stage, which is what <see cref="BpfCompiler.CompileAll"/> takes to put an assembly's
/// objects together again: what the front end reports always stands, and what the backend reports only when no object before it had an error.
/// </summary>
public sealed record IsolatedCompilation(IReadOnlyList<Diagnostic> FrontEnd, IReadOnlyList<Diagnostic> BackEnd, ObjectCompilation Result);

/// <summary>
/// The compiler's pipeline over the objects <see cref="ObjectModelReader"/> finds, as the command line runs it: one <see cref="DiagnosticBag"/> serves
/// every object of an assembly, and once it holds an error nothing further is lowered or written.
/// </summary>
public static class BpfCompiler
{
    /// <summary>
    /// Compiles every object of an assembly, as <c>nbpf-compiler obj</c> does and as an editor does, so the two report the same. The results are in the
    /// order of the objects; once an object has had an error, no later one has code or an object file.
    /// </summary>
    /// <param name="wanted">Which types to read, all of them when null.</param>
    /// <param name="compile">
    /// What compiles one object, <see cref="CompileAlone"/> when null. An editor, which compiles on every edit, returns what it had for an object that has not changed.
    /// </param>
    public static IReadOnlyList<ObjectCompilation> CompileAll(LoadedAssembly assembly, DiagnosticBag diagnostics, CompilerOptions? options = null,
        Func<ClrType, bool>? wanted = null, Func<BpfObjectModel, IsolatedCompilation>? compile = null)
    {
        var models = ObjectModelReader.Read(assembly, diagnostics, wanted);
        CheckObjectNames(models, diagnostics);

        var results = new List<ObjectCompilation>();
        foreach (var model in models)
        {
            var isolated = compile?.Invoke(model) ?? CompileAlone(model, options);
            foreach (var diagnostic in isolated.FrontEnd)
                diagnostics.Add(diagnostic);
            if (diagnostics.HasErrors)
            {
                results.Add(new ObjectCompilation(model, null, null));
                continue;
            }

            foreach (var diagnostic in isolated.BackEnd)
                diagnostics.Add(diagnostic);
            results.Add(diagnostics.HasErrors ? new ObjectCompilation(model, null, null) : isolated.Result);
        }

        return results;
    }

    /// <summary>Compiles one object as though it were the only one.</summary>
    public static IsolatedCompilation CompileAlone(BpfObjectModel model, CompilerOptions? options = null)
    {
        var diagnostics = new DiagnosticBag();
        var frontEnd = 0;
        var result = Compile(model, diagnostics, options, onIr: _ => frontEnd = diagnostics.Count);
        return new(diagnostics.Take(frontEnd).ToList(), diagnostics.Skip(frontEnd).ToList(), result);
    }

    /// <summary>The name of the file an object is written to: its class's name alone.</summary>
    public static string FileName(BpfObjectModel model) => model.Type.FullName.Split('.', '+')[^1] + ".bpf.o";

    /// <summary>
    /// Reports objects of one assembly that would be written to the same file. A file is named after its class alone, and Windows and macOS ignore the case
    /// of the name. Each of the classes gets the error, naming the others: renaming any of them is a fix, and an editor marks the one being read.
    /// This error, like any other, stops every object after it being lowered.
    /// </summary>
    public static void CheckObjectNames(IReadOnlyList<BpfObjectModel> models, DiagnosticBag diagnostics)
    {
        foreach (var same in models.GroupBy(FileName, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            foreach (var model in same)
            {
                var others = string.Join(" and ", same.Where(m => m != model).Select(m => $"'{m.Name}'"));
                diagnostics.Error(DiagnosticCodes.DuplicateObjectName,
                    $"[BpfObject] class '{model.Name}' would be written to the same file as {others}, {FileName(model)}; give them different names.", null, model.Name);
            }
        }
    }

    /// <summary>
    /// Compiles one object. The front end runs whatever the diagnostics already hold, so every object's restrictions are reported.
    /// </summary>
    /// <param name="onIr">Called with the front end's IR, errors or not, before the backend, which rewrites it.</param>
    /// <param name="onCode">
    /// Called with what the backend made, errors or not: after an error of its own that is the functions it could lower, which is not the object's code and so
    /// is not the result's, but is what a listing for the compiler's own debugging shows.
    /// </param>
    public static ObjectCompilation Compile(BpfObjectModel model, DiagnosticBag diagnostics, CompilerOptions? options = null,
        CompileStage through = CompileStage.Object, Action<IrModule>? onIr = null, Action<CompiledModule>? onCode = null)
    {
        var module = new IlToIr(model, diagnostics, options).BuildModule();
        onIr?.Invoke(module);
        if (through == CompileStage.Ir || diagnostics.HasErrors)
            return new(model, null, null);

        var code = BackendCompiler.Compile(module, diagnostics);
        onCode?.Invoke(code);
        if (diagnostics.HasErrors)
            return new(model, null, null);

        return new(model, code, through == CompileStage.Object ? ObjectWriter.Write(code, model, diagnostics) : null);
    }
}
