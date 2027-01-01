using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Optimization;

namespace Nbpf.Compiler.Frontend;

/// <summary>
/// Compiles the IL of a BPF object to IR: SSA form, with the evaluation stack and locals
/// turned into values, kernel-surface calls turned into intrinsic operations, and pointer
/// kinds analyzed. Problems are reported to the diagnostic bag at the C# line.
/// </summary>
public sealed class IlToIr
{
    private readonly BpfObjectModel? _object;
    private readonly Dictionary<(ClrMethod Method, int FirstRegister, int NodeOffset), IrFunction?> _functions = [];

    public IlToIr(BpfObjectModel? obj, DiagnosticBag diagnostics, CompilerOptions? options = null)
    {
        _object = obj;
        Diagnostics = diagnostics;
        Options = options ?? CompilerOptions.Default;
    }

    internal CompilerOptions Options { get; }

    internal DiagnosticBag Diagnostics { get; }

    internal BpfObjectModel? Object => _object;

    /// <summary>Compiles every program of the object, and every method they call.</summary>
    public IrModule BuildModule()
    {
        var module = new IrModule(_object ?? throw new InvalidOperationException("BuildModule needs an object model.")) { TargetKernel = Options.TargetKernel, Optimize = Options.Optimize };

        if (Options.CheckMapSizes)
            MapLimits.Check(_object, Options.TargetKernel, Diagnostics);

        // Every restriction is reported first, for every program, so a program with three problems
        // gets three diagnostics. A program with any is not compiled further.
        var failed = RestrictionChecker.Check(_object.Programs.Select(p => (p.Method, (ProgramInfo?)p)), _object, Diagnostics, Options.TargetKernel);
        foreach (var program in _object.Programs.Where(p => !failed.Contains(p.Method)))
            Build(program.Method, program);

        module.Functions.AddRange(_functions.Values.Where(f => f is not null).Select(f => f!));
        var callersFirst = AnalyzeKinds(module.Functions);
        PacketBounds.Run(callersFirst, Diagnostics, Options.CheckPacketBounds);
        foreach (var function in module.Functions)
        {
            RecordReferences.Run(function, Options.TargetKernel, Diagnostics);
            KernelLoads.Lower(function);
        }
        ProgramReturns.Check(module, Diagnostics);
        // What the checks above judged is the program as it was written. From here on it may be rewritten to cost less, before the stack is counted: a header
        // that is read where it lies takes none.
        if (Options.Optimize && !Diagnostics.HasErrors)
        {
            HeaderReads.Run(callersFirst);
            foreach (var function in module.Functions)
            {
                DeadStores.Run(function);
                Verified(function);
            }

        }

        StackAccounting.Run(module, Diagnostics);
        if (Options.CheckHelpers)
            HelperChecker.Run(module, Options.TargetKernel, Diagnostics);
        LoopChecker.Run(module, Options, Diagnostics);
        if (Options.Optimize && !Diagnostics.HasErrors)
        {
            // Last, when nothing is left to read the program as it was written: the loop check reads a bound off the very mask this may remove, and it
            // and the stack's count are to say the same of a program whether or not a function of it was inlined or its repeated reads made one.

            // Functions go where they are called, once the locals a header read does not need are gone (a callee's locals are the caller's from then
            // on). What was a call is then looked at again as one function: a header read in the caller and used in the callee.
            (callersFirst, var inlined) = Inliner.Run(module.Functions, callersFirst);
            if (inlined)
            {
                HeaderReads.Run(callersFirst);
                foreach (var function in module.Functions)
                {
                    DeadStores.Run(function);
                    StackAccounting.Frame(function);
                    Verified(function);
                }
            }

            // A short loop over a packet is written as its rounds, where that is not much longer, and what a loop that stays one computes the same
            // in every round is computed before it.
            var measuring = new PacketWrites(callersFirst);
            foreach (var function in module.Functions)
            {
                if (LoopUnroller.Run(function, measuring) | LoopInvariants.Run(function, measuring))
                {
                    StackAccounting.Frame(function);
                    Verified(function);
                }
            }

            var packets = new PacketWrites(callersFirst);
            foreach (var function in module.Functions)
            {
                // Constants folded first, so that two of them are not taken for one value to keep in a register.
                Simplify.Run(function);
                if (CommonValues.Run(function, packets))
                {
                    // A local that was only read back after it was stored is not read any more.
                    DeadStores.Run(function);
                    StackAccounting.Frame(function);
                }

                Simplify.Run(function);
                // A branch on what is now a constant is a jump, and what is left may simplify again.
                while (Branches.Fold(function))
                    Simplify.Run(function);
                Verified(function);
            }
        }

        return module;
    }

    /// <summary>The optimizer's output is checked as the builder's is: malformed IR is the compiler's bug, and is not handed on.</summary>
    private static void Verified(IrFunction function)
    {
        if (IrVerifier.Verify(function) is { Count: > 0 } problems)
            throw new InvalidOperationException($"internal compiler error: optimizing '{function.Name}' left malformed IR:\n  " + string.Join("\n  ", problems) + "\n" + IrPrinter.Print(function));
    }

    /// <summary>
    /// The pointer kinds of every function, callers before what they call: a function every one of whose callers passes a kernel pointer the verifier knows the type of
    /// reads it with plain loads, as the callers do.
    /// </summary>
    /// <returns>The functions, callers before what they call.</returns>
    private IReadOnlyList<IrFunction> AnalyzeKinds(IReadOnlyList<IrFunction> functions)
    {
        var order = new List<IrFunction>();
        var seen = new HashSet<IrFunction>();
        void Visit(IrFunction function)
        {
            if (!seen.Add(function))
                return;
            foreach (var call in function.Instructions.Where(i => i.Op is Op.Call or Op.FuncAddr))
                Visit((IrFunction)call.Aux!);
            order.Add(function);
        }

        foreach (var function in functions)
            Visit(function);
        order.Reverse();

        var passed = new Dictionary<IrFunction, Dictionary<int, PtrKind?>>();
        foreach (var function in order)
        {
            var trusted = passed.TryGetValue(function, out var arguments)
                ? arguments.Where(a => a.Value is not null).ToDictionary(a => a.Key, a => a.Value!.Value)
                : null;
            KindAnalysis.Run(function, Diagnostics, trusted);
            foreach (var call in function.Instructions.Where(i => i.Op == Op.Call))
            {
                var callee = (IrFunction)call.Aux!;
                if (!passed.TryGetValue(callee, out var all))
                    passed[callee] = all = [];
                for (var i = 0; i < call.Operands.Count; i++)
                {
                    // A kernel pointer, a packet pointer and the context keep their kind through a call when every caller passes one.
                    PtrKind? kind = call.Operands[i] is { Shape: IrShape.Ptr, Kind: PtrKind.KernelBtf or PtrKind.Packet or PtrKind.PacketEnd or PtrKind.Ctx } pointer ? pointer.Kind : null;
                    all[i] = all.TryGetValue(i, out var other) && other != kind ? null : kind;
                }
            }
        }

        return order;
    }

    /// <summary>
    /// Compiles one method (and what it calls) without running the pointer-kind analysis or the
    /// stack check. The restrictions are still checked. For tests and tools.
    /// </summary>
    public IrFunction? BuildFunction(ClrMethod method)
    {
        if (RestrictionChecker.Check([(method, null)], _object, Diagnostics).Contains(method) || Build(method, null) is not { } function)
            return null;
        foreach (var built in _functions.Values.Where(f => f is not null))
            KernelLoads.Lower(built!);
        return function;
    }

    internal IrFunction? Callee(ClrMethod method) => Build(method, null, isCallee: true);

    /// <summary>A function the kernel calls back, whose first parameter arrives in <paramref name="firstRegister"/> (counting from 0).</summary>
    internal IrFunction? Callback(ClrMethod method, int firstRegister, int nodeOffset)
    {
        var function = Build(method, null, isCallee: true, firstRegister, nodeOffset);
        if (function is not null)
            function.IsCallback = true;
        return function;
    }

    private IrFunction? Build(ClrMethod method, ProgramInfo? program, bool isCallee = false, int firstRegister = 0, int nodeOffset = 0)
    {
        if (_functions.TryGetValue((method, firstRegister, nodeOffset), out var existing))
            return existing;

        var typeName = method.DeclaringType.FullName.Split('.', '+')[^1];
        var suffix = (firstRegister == 0 ? "" : $"#{firstRegister}") + (nodeOffset == 0 ? "" : $"@{nodeOffset}");
        var function = new IrFunction($"{typeName}.{method.Name}{suffix}", method) { Program = program, FirstParameterRegister = firstRegister, NodeOffset = nodeOffset, Optimize = Options.Optimize };
        _functions[(method, firstRegister, nodeOffset)] = function; // registered first, so a recursive call finds it
        var ok = new FunctionBuilder(this, function).Build();
        if (!ok)
        {
            _functions[(method, firstRegister, nodeOffset)] = null;
            return null;
        }

        // The builder's output is checked on every build: a malformed graph is the compiler's bug.
        if (IrVerifier.Verify(function) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException(
                $"internal compiler error: the IR built for '{function.Name}' is malformed:\n  " + string.Join("\n  ", problems)
                + "\n" + IrPrinter.Print(function));
        }

        return function;
    }
}
