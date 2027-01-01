using System.Reflection;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// Reads the IL of every program and of everything it can call, and reports each construct
/// BPF cannot express, as a named rule at the C# line, with the fix. It runs before any IR is
/// built, so a program with three problems gets three diagnostics, not the first of them;
/// the kernel verifier is the last line of defence, not the first (docs/compiler/design-rules.md, rule 2).
/// The rules are NBPF2001 to NBPF2008, 2010, 2011 and 2012; 2009 (stack) needs the IR and is
/// <see cref="StackAccounting"/>.
/// </summary>
public static class RestrictionChecker
{
    /// <summary>The most arguments a BPF-to-BPF call passes in registers (R1 to R5).</summary>
    public const int MaxRegisterArguments = 5;

    /// <summary>
    /// Checks the roots and their callees. <paramref name="obj"/> is the object the roots belong to
    /// (null for loose methods, which may then touch no static state), and <paramref name="target"/> the oldest kernel it has to load on, which says what
    /// parameters some kernel functions have.
    /// </summary>
    /// <returns>The roots with a problem in themselves or in anything they call; those are not compiled.</returns>
    public static HashSet<ClrMethod> Check(
        IEnumerable<(ClrMethod Method, ProgramInfo? Program)> roots,
        BpfObjectModel? obj,
        DiagnosticBag diagnostics,
        Helpers.KernelVersion target = default)
    {
        var checker = new Checker(obj, diagnostics, target);
        var list = roots.ToList();
        foreach (var (method, program) in list)
            checker.Visit(method, program);
        return checker.FailedRoots(list.Select(r => r.Method));
    }

    private sealed class Checker(BpfObjectModel? obj, DiagnosticBag diagnostics, Helpers.KernelVersion target)
    {
        private readonly HashSet<ClrMethod> _visited = [];
        private readonly List<ClrMethod> _active = [];
        private readonly Dictionary<ClrMethod, List<ClrMethod>> _calls = [];
        private readonly Dictionary<ClrMethod, int> _errors = [];
        private readonly HashSet<(string Code, string? File, int Line)> _reported = [];

        internal HashSet<ClrMethod> FailedRoots(IEnumerable<ClrMethod> roots)
        {
            var failed = new HashSet<ClrMethod>();
            foreach (var root in roots)
            {
                var seen = new HashSet<ClrMethod>();
                var work = new Stack<ClrMethod>([root]);
                while (work.Count > 0)
                {
                    var method = work.Pop();
                    if (!seen.Add(method))
                        continue;
                    if (_errors.GetValueOrDefault(method) > 0)
                        failed.Add(root);
                    foreach (var callee in _calls.GetValueOrDefault(method) ?? [])
                        work.Push(callee);
                }
            }

            return failed;
        }

        internal void Visit(ClrMethod method, ProgramInfo? program)
        {
            if (!_visited.Add(method))
                return;

            _active.Add(method);
            try
            {
                var body = method.Body;
                if (body is null)
                {
                    Report(method, -1, DiagnosticCodes.DisallowedCall, $"'{method.Name}' has no body to compile (abstract, extern or runtime-implemented).");
                    return;
                }

                CheckSignature(method, program);
                foreach (var region in body.Regions)
                {
                    Report(method, region.TryOffset, DiagnosticCodes.ExceptionHandling,
                        "try/catch/finally (also 'using', 'lock', and 'foreach' over a disposable) is not supported: BPF cannot unwind. Return an error code instead.");
                }

                for (var i = 0; i < body.Instructions.Count; i++)
                    CheckInstruction(method, body, body.Instructions[i], i + 1 < body.Instructions.Count ? body.Instructions[i + 1] : null);
            }
            finally
            {
                _active.RemoveAt(_active.Count - 1);
            }
        }

        private void Report(ClrMethod method, int offset, string code, string message)
        {
            var location = method.Body is { } body ? SourceLocations.At(body, Math.Max(0, offset)) : null;
            // A method with no body has no line: an editor finds it by name.
            var member = location is null ? $"{method.DeclaringType.FullName}.{method.Name}" : null;
            // One report per rule per line: a statement that breaks a rule twice (two floating-point
            // operations in one expression) is one problem to fix.
            if (!_reported.Add((code, location?.File ?? member, location?.Line ?? 0)))
                return;

            _errors[method] = _errors.GetValueOrDefault(method) + 1;
            diagnostics.Error(code, message, location, member);
        }

        // ------------------------------------------------------------ signatures

        private void CheckSignature(ClrMethod method, ProgramInfo? program)
        {
            var signature = method.Signature;
            for (var i = 0; i < signature.Parameters.Length; i++)
            {
                var type = signature.Parameters[i];
                var name = method.ParameterNames[i];
                switch (TypeClass.Classify(type))
                {
                    case { Kind: ClassKind.Aggregate }:
                        Report(method, -1, DiagnosticCodes.StructCopy,
                            $"parameter '{name}' is the struct '{type}' passed by value; pass it by reference ('ref' or 'in'), or keep it in a local and read it in place.");
                        break;
                    case { Kind: ClassKind.Unsupported or ClassKind.Map } cls:
                        var (code, reason) = TypeProblem(type, cls);
                        Report(method, -1, code, $"parameter '{name}': {reason}");
                        break;
                    // A reference is a pointer whatever it is to, but a struct with no layout cannot be read through it, nor given by the host.
                    case var _ when Referenced(type) is NamedSig { IsValueType: true } referenced && TypeLayouts.Of(referenced, out var why) is null:
                        Report(method, -1, DiagnosticCodes.UnsupportedType, $"parameter '{name}': {why}.");
                        break;
                }
            }

            var returned = TypeClass.Classify(signature.ReturnType);
            switch (returned.Kind)
            {
                case ClassKind.Aggregate:
                    Report(method, -1, DiagnosticCodes.StructCopy,
                        $"'{method.Name}' returns the struct '{signature.ReturnType}' by value; return a scalar, or write through a 'ref' parameter.");
                    break;
                // An interface member may give back a pointer: what it is checked against is its prototype.
                case ClassKind.Wrapper or ClassKind.Map when program is not { Kind: ProgramKind.StructOps }:
                    Report(method, -1, DiagnosticCodes.UnsupportedType,
                        $"'{method.Name}' returns '{signature.ReturnType}', which cannot leave the function that made it.");
                    break;
                case ClassKind.Unsupported:
                    var (code, reason) = TypeProblem(signature.ReturnType, returned);
                    Report(method, -1, code, $"return type: {reason}");
                    break;
            }

            if (program is not null)
                CheckProgramSignature(method, program);
            else if (method.IsStatic)
                CheckRegisterArguments(method);
        }

        private void CheckProgramSignature(ClrMethod method, ProgramInfo program)
        {
            if (ProgramParameters.HasPrototype(program.Kind))
            {
                CheckKernelFunctionSignature(method, program);
                return;
            }

            foreach (var given in method.CustomAttributes)
                if (ProgramTypes.UnknownHook(given) is { } problem)
                    Report(method, -1, DiagnosticCodes.Signature, $"'{method.Name}': {problem}");

            if (program.Kind == ProgramKind.Freplace)
            {
                CheckReplacementSignature(method, program);
                return;
            }

            if (program.Kind is ProgramKind.Syscall or ProgramKind.PerfEvent)
            {
                CheckCalledSignature(method, program);
                return;
            }

            if (ProgramTypes.Of(program.Kind) is { } type)
            {
                CheckTypedSignature(method, type);
                return;
            }

            var parameters = method.Signature.Parameters;
            var (attribute, context) = program.Kind switch
            {
                ProgramKind.Xdp => ("[Xdp]", "XdpContext"),
                ProgramKind.Tc => ("[Tc]", "SkBuffContext"),
                ProgramKind.Netkit => ("[Netkit]", "SkBuffContext"),
                _ => ("[Tracepoint]", "TracepointContext"),
            };
            if (program.Kind == ProgramKind.Tracepoint && parameters is [var only] && TracepointFields.EventOf(only) is var (group, name))
            {
                if (program.Section != $"tracepoint/{group}/{name}")
                    Report(method, -1, DiagnosticCodes.Signature, $"'{method.Name}' takes the context of the tracepoint {group}/{name}, but its [Tracepoint] attribute names {program.Section["tracepoint/".Length..]}: take that tracepoint's type, or TracepointContext.");
            }
            else if (parameters.Length != 1 || parameters[0] is not NamedSig named || named.FullName != $"Nbpf.Kernel.{context}")
            {
                Report(method, -1, DiagnosticCodes.Signature,
                    $"a {attribute} program takes exactly one parameter, a {context}{(program.Kind == ProgramKind.Tracepoint ? " or the tracepoint's own type of Tracepoints" : "")}; '{method.Name}' takes ({string.Join(", ", parameters)}).");
            }

            var returns = method.Signature.ReturnType;
            if (program.Kind == ProgramKind.Tracepoint)
            {
                if (returns is not PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Int32 or System.Reflection.Metadata.PrimitiveTypeCode.UInt32 })
                    Report(method, -1, DiagnosticCodes.Signature, $"a [Tracepoint] program returns an int (its return value is ignored); '{method.Name}' returns '{returns}'.");
                return;
            }

            if (program.Kind == ProgramKind.Tc)
            {
                if (returns is not (NamedSig { FullName: "Nbpf.Kernel.TcAction" } or PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Int32 }))
                    Report(method, -1, DiagnosticCodes.Signature, $"a [Tc] program returns a TcAction; '{method.Name}' returns '{returns}'.");
                return;
            }

            if (program.Kind == ProgramKind.Netkit)
            {
                if (returns is not (NamedSig { FullName: "Nbpf.Kernel.NetkitAction" } or PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Int32 }))
                    Report(method, -1, DiagnosticCodes.Signature, $"a [Netkit] program returns a NetkitAction; '{method.Name}' returns '{returns}'.");
                return;
            }

            if (returns is not (NamedSig { FullName: "Nbpf.Kernel.XdpAction" } or PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Int32 or System.Reflection.Metadata.PrimitiveTypeCode.UInt32 }))
            {
                Report(method, -1, DiagnosticCodes.Signature,
                    $"an [Xdp] program returns an XdpAction; '{method.Name}' returns '{returns}'.");
            }
        }

        /// <summary>A program on a socket, a cgroup, a tunnel or netfilter: its context, and an int or its own verdict.</summary>
        private void CheckTypedSignature(ClrMethod method, ProgramType type)
        {
            var parameters = method.Signature.Parameters;
            if (type.Context is { } context)
            {
                if (parameters is not [NamedSig named] || named.FullName != $"Nbpf.Kernel.{context}")
                    Report(method, -1, DiagnosticCodes.Signature, $"a {type.Attribute} program takes exactly one parameter, a {context}; '{method.Name}' takes ({string.Join(", ", parameters)}).");
            }
            else if (!ProgramParameters.IsNetfilterArguments(parameters))
            {
                Report(method, -1, DiagnosticCodes.Signature,
                    $"a {type.Attribute} program takes the hook's state and packet, (KPtr<Vmlinux.NfHookState> state, KPtr<Vmlinux.SkBuff> skb), or the first of them; '{method.Name}' takes ({string.Join(", ", parameters)}).");
            }

            var returns = method.Signature.ReturnType;
            if (returns is not PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Int32 or System.Reflection.Metadata.PrimitiveTypeCode.UInt32 }
                && !(type.Verdict is { } verdict && returns is NamedSig named2 && named2.FullName == $"Nbpf.Kernel.{verdict}"))
                Report(method, -1, DiagnosticCodes.Signature, $"a {type.Attribute} program returns {(type.Verdict is { } expected ? $"a {expected} or an int" : "an int")}; '{method.Name}' returns '{returns}'.");
        }

        /// <summary>
        /// A syscall program takes its context by reference, a struct the host passes (or an integer), and a perf event program a PerfEventContext; either takes nothing.
        /// </summary>
        private void CheckCalledSignature(ClrMethod method, ProgramInfo program)
        {
            var parameters = method.Signature.Parameters;
            if (program.Kind == ProgramKind.PerfEvent)
            {
                if (parameters.Length > 0 && parameters is not [NamedSig { FullName: "Nbpf.Kernel.PerfEventContext" }])
                    Report(method, -1, DiagnosticCodes.Signature, $"a [PerfEvent] program takes a PerfEventContext, or nothing; '{method.Name}' takes ({string.Join(", ", parameters)}).");
            }
            else if (parameters.Length > 0 && !(parameters.Length == 1 && IsContextReference(parameters[0])))
            {
                Report(method, -1, DiagnosticCodes.Signature,
                    $"a [Syscall] program takes its context by reference ('ref' a struct of the host's), or nothing; '{method.Name}' takes ({string.Join(", ", parameters)}).");
            }

            var returns = method.Signature.ReturnType;
            if (returns is not PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Int32 or System.Reflection.Metadata.PrimitiveTypeCode.UInt32 })
                Report(method, -1, DiagnosticCodes.Signature, $"a {ProgramParameters.Attribute(program)} program returns an int; '{method.Name}' returns '{returns}'.");
        }

        /// <summary>What a parameter passed by reference refers to, or null for one passed by value.</summary>
        private static TypeSig? Referenced(TypeSig type) => type switch
        {
            ModifiedSig m => Referenced(m.Unmodified),
            ByRefSig reference => reference.Element,
            _ => null,
        };

        private static bool IsContextReference(TypeSig type) => type switch
        {
            ModifiedSig m => IsContextReference(m.Unmodified),
            // A struct with no layout is the right shape of parameter, and is said to be wrong for what it is, once, by CheckSignature.
            ByRefSig reference => TypeClass.Classify(reference.Element) is { Kind: ClassKind.Aggregate } or { Kind: ClassKind.Scalar, Shape: not IrShape.Ptr }
                || reference.Element is NamedSig { IsValueType: true } structure && TypeLayouts.Of(structure, out _) is null,
            _ => false,
        };

        /// <summary>A program on a prototype of the kernel: what its parameters are is checked against the prototype (NBPF2007, or a warning where it cannot be).</summary>
        private void CheckKernelFunctionSignature(ClrMethod method, ProgramInfo program)
        {
            ProgramParameters.Bind(method, program, target, out var problems);
            foreach (var problem in problems)
            {
                if (problem.Warning)
                    diagnostics.Warning(DiagnosticCodes.UnknownKernelFunction, problem.Message, method.Body is { } body ? SourceLocations.At(body, 0) : null);
                else
                    Report(method, -1, DiagnosticCodes.Signature, problem.Message);
            }

            var returns = method.Signature.ReturnType;
            if (program.Slot is { } slot)
            {
                CheckMemberReturn(method, program, slot);
                return;
            }

            if (returns is not PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Int32 or System.Reflection.Metadata.PrimitiveTypeCode.UInt32 })
                Report(method, -1, DiagnosticCodes.Signature, program.Kind switch
                {
                    ProgramKind.Kprobe => $"{(ProgramParameters.StyleOf(program) == ProbeStyle.Kernel ? "a [Kprobe] or [Kretprobe]" : $"a {ProgramParameters.Attribute(program)}")} program returns an int (0 lets the probed code run on); '{method.Name}' returns '{returns}'.",
                    ProgramKind.Fentry or ProgramKind.Fexit => $"an [Fentry] or [Fexit] program returns an int, which must be 0; '{method.Name}' returns '{returns}'.",
                    _ => $"a {ProgramParameters.Attribute(program)} program returns an int; '{method.Name}' returns '{returns}'.",
                });
        }

        /// <summary>A member of an interface returns what its prototype says: nothing, a number or a pointer.</summary>
        private void CheckMemberReturn(ClrMethod method, ProgramInfo program, StructOpsSlot slot)
        {
            var returns = method.Signature.ReturnType;
            var kernel = KernelPrototypes.Strip(slot.Prototype.ReturnType);
            string expected;
            if (kernel is null)
            {
                if (returns.IsVoid())
                    return;
                expected = "void";
            }
            else
            {
                var (binding, wanted) = ProgramParameters.Match(returns, kernel, program, anyStructure: false);
                if (binding is not null && !binding.Buffer && binding.Pointer == kernel is Nbpf.Btf.IBtfPtr)
                    return;
                expected = wanted;
            }

            Report(method, -1, DiagnosticCodes.Signature,
                $"'{method.Name}' returns '{returns}', but '{slot.Member}' of 'struct {slot.Structure}' returns '{KernelPrototypes.Describe(slot.Prototype.ReturnType)}': declare it as {expected}.");
        }

        /// <summary>
        /// An freplace program has the parameters of the function it replaces, in its registers: contexts and numbers, which is all the kernel matches (the target's
        /// BTF against the program's, when it is loaded).
        /// </summary>
        private void CheckReplacementSignature(ClrMethod method, ProgramInfo program)
        {
            var parameters = method.Signature.Parameters;
            for (var i = 0; i < parameters.Length; i++)
            {
                var type = parameters[i];
                if (type is NamedSig { FullName: "Nbpf.Kernel.XdpContext" or "Nbpf.Kernel.SkBuffContext" or "Nbpf.Kernel.PerfEventContext" }
                    || ContextFields.StructureOf(type) is not null || IsNumber(type))
                    continue;
                Report(method, -1, DiagnosticCodes.Signature,
                    $"parameter '{method.ParameterNames[i]}' of '{method.Name}' is '{type}': an [Freplace] program takes the program's context or numbers, as the function it replaces does.");
            }

            if (parameters.Length > MaxRegisterArguments)
                Report(method, -1, DiagnosticCodes.Signature, $"'{method.Name}' takes {parameters.Length} parameters; a BPF function takes at most {MaxRegisterArguments}.");

            var returns = method.Signature.ReturnType;
            if (!IsNumber(returns))
                Report(method, -1, DiagnosticCodes.Signature, $"an [Freplace] program returns a number, as the function it replaces does; '{method.Name}' returns '{returns}'.");

            static bool IsNumber(TypeSig type) => !type.IsVoid() && TypeClass.Classify(type) is { Kind: ClassKind.Scalar, Shape: not IrShape.Ptr };
        }

        private void CheckRegisterArguments(ClrMethod method)
        {
            // A Packet is two registers (data and data_end); everything else one.
            var registers = method.Signature.Parameters.Sum(p => p is NamedSig { FullName: "Nbpf.Kernel.Packet" } ? 2 : 1);
            if (registers > MaxRegisterArguments)
            {
                Report(method, -1, DiagnosticCodes.Signature,
                    $"'{method.Name}' takes {registers} register arguments; a BPF function takes at most {MaxRegisterArguments} (a Packet counts as two). Pass a struct by reference, or split the function.");
            }
        }

        /// <summary>Which rule a type with no BPF representation breaks, and why, in words.</summary>
        private static (string Code, string Reason) TypeProblem(TypeSig type, TypeClass cls)
        {
            if (IsFloat(type))
                return (DiagnosticCodes.FloatingPoint, $"'{type}' is floating point; BPF has no floating-point instructions. Use integers (fixed-point arithmetic).");
            if (cls.Kind == ClassKind.Map)
                return (DiagnosticCodes.UnsupportedType, $"'{type}' is a map object; a map is named by its static field, not passed around.");
            return (DiagnosticCodes.UnsupportedType, $"{cls.Reason}.");
        }

        private static bool IsFloat(TypeSig type) => type switch
        {
            ModifiedSig m => IsFloat(m.Unmodified),
            PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Single or System.Reflection.Metadata.PrimitiveTypeCode.Double } => true,
            _ => false,
        };

        /// <summary>A helper's stub with a <c>string</c> parameter, which takes a literal.</summary>
        private static bool TakesText(MethodRef method) =>
            method.Signature.Parameters.Any(p => p is PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.String }) && HelperStubs.Find(method) is not null;

        // ------------------------------------------------------------ instructions

        private void CheckInstruction(ClrMethod method, MethodBodyIL body, Instruction ins, Instruction? next)
        {
            var name = ins.OpCode.Name!;
            var offset = ins.Offset;

            if (name.Contains(".ovf", StringComparison.Ordinal))
            {
                Report(method, offset, DiagnosticCodes.ExceptionHandling,
                    "checked arithmetic ('checked', or a checked cast) throws OverflowException, which BPF cannot do; use unchecked arithmetic.");
                return;
            }

            if (name.StartsWith("conv.r", StringComparison.Ordinal) || name is "ldc.r4" or "ldc.r8" or "ckfinite"
                or "ldind.r4" or "ldind.r8" or "stind.r4" or "stind.r8" or "ldelem.r4" or "ldelem.r8" or "stelem.r4" or "stelem.r8")
            {
                Report(method, offset, DiagnosticCodes.FloatingPoint,
                    "floating point is not supported: BPF has no floating-point instructions. Use integers (fixed-point arithmetic).");
                return;
            }

            var stem = IlNames.Stem(ins.OpCode, out var implicitValue);
            switch (stem)
            {
                case "newobj" when Callbacks.Of(ins) is not null:
                    break;
                case "ldftn" when Callbacks.Of(next) is not null:
                    CheckCallback(method, ins);
                    break;
                case "newobj":
                    var owner = (ins.Operand as MethodRef)?.DeclaringType;
                    if (owner is NamedSig { IsValueType: true } or GenericInstSig { Generic.IsValueType: true })
                        Report(method, offset, DiagnosticCodes.UnsupportedInstruction, $"constructors of the struct '{owner}' are not supported; declare the local and assign its fields, or read it from the packet.");
                    else
                        Report(method, offset, DiagnosticCodes.Allocation, $"'new {owner}' allocates, and a BPF program has no heap. Use a struct (a value type) in a local, or a map for state that must outlive the program.");
                    break;
                case "newarr":
                    Report(method, offset, DiagnosticCodes.Allocation, "arrays allocate, and a BPF program has no heap. Use a struct with fields, or a map.");
                    break;
                case "box" or "unbox" or "unbox.any":
                    Report(method, offset, DiagnosticCodes.Allocation, "boxing allocates, and a BPF program has no heap. Avoid converting a value to object or an interface (this includes string interpolation and 'params object[]').");
                    break;
                case "ldstr" when !body.Instructions.Any(i => i.Operand is MethodRef callee && TakesText(callee)):
                    Report(method, offset, DiagnosticCodes.UnsupportedType, "strings are not supported: BPF programs have no string type (a literal can be given to a helper that takes one, such as Bpf.TracePrintk). Use integer codes, or a struct of bytes.");
                    break;
                case "throw" or "rethrow":
                    Report(method, offset, DiagnosticCodes.ExceptionHandling, "exceptions are not supported ('throw'): BPF cannot unwind. Return an error code, such as XdpAction.Aborted, instead.");
                    break;
                case "calli" or "ldftn" or "ldvirtftn":
                    Report(method, offset, DiagnosticCodes.IndirectCall, "delegates and function pointers are not supported: a BPF call needs its target known at compile time.");
                    break;
                case "call" or "callvirt":
                    CheckCall(method, ins, isVirtual: stem == "callvirt");
                    break;
                case "ldsfld" or "ldsflda" or "stsfld":
                    CheckStatic(method, ins, stem);
                    break;
                case "ldloc" or "stloc" or "ldloca":
                    CheckLocal(method, body, ins, next, stem, implicitValue ?? (int)ins.Operand!);
                    break;
                case "ldfld" or "stfld":
                    CheckFieldType(method, ins, next);
                    break;
                case "ldobj" or "stobj" or "cpobj":
                    Report(method, offset, DiagnosticCodes.StructCopy, "copying a struct by value is not supported; read it in place through its fields, or through the Packet cursor.");
                    break;
                case "ldlen" or "ldelem" or "stelem" or "ldelema" or "ldelem.i" or "ldelem.i1" or "ldelem.i2" or "ldelem.i4" or "ldelem.i8"
                    or "ldelem.u1" or "ldelem.u2" or "ldelem.u4" or "ldelem.ref" or "stelem.i" or "stelem.i1" or "stelem.i2" or "stelem.i4" or "stelem.i8" or "stelem.ref":
                    Report(method, offset, DiagnosticCodes.UnsupportedType, "arrays are not supported: BPF programs have no array type. Use a struct with fields, or a map.");
                    break;
                case "localloc":
                    Report(method, offset, DiagnosticCodes.UnsupportedInstruction, "'stackalloc' is not supported; declare a struct local for fixed-size scratch space.");
                    break;
                case "ldtoken":
                    Report(method, offset, DiagnosticCodes.UnsupportedInstruction, "'typeof', 'nameof' on generics and other reflection tokens are not supported in BPF programs.");
                    break;
                case "castclass" or "isinst":
                    Report(method, offset, DiagnosticCodes.UnsupportedInstruction, "type tests and casts of objects ('is', 'as', pattern matching on a type) are not supported: BPF programs have no objects.");
                    break;
                case "jmp" or "cpblk" or "initblk" or "mkrefany" or "refanyval" or "refanytype" or "arglist":
                    Report(method, offset, DiagnosticCodes.UnsupportedInstruction, $"the IL instruction '{name}' has no BPF equivalent.");
                    break;
            }
        }

        private void CheckLocal(ClrMethod method, MethodBodyIL body, Instruction ins, Instruction? next, string stem, int index)
        {
            var type = body.Locals[index];
            var cls = TypeClass.Classify(type);
            switch (cls.Kind)
            {
                // `ldloc; ldfld` is a field read in place, not a copy.
                case ClassKind.Aggregate when stem != "ldloca" && !(stem == "ldloc" && next?.OpCode.Name == "ldfld"):
                    Report(method, ins.Offset, DiagnosticCodes.StructCopy,
                        $"copying the struct '{type}' by value is not supported; read it in place through its fields, or through the Packet cursor.");
                    break;
                case ClassKind.Unsupported:
                    var (code, reason) = TypeProblem(type, cls);
                    Report(method, ins.Offset, code, $"local variable: {reason}");
                    break;
            }
        }

        private void CheckFieldType(ClrMethod method, Instruction ins, Instruction? next)
        {
            if (ins.Operand is not FieldRef field)
                return;

            var cls = TypeClass.Classify(field.FieldType);
            switch (cls.Kind)
            {
                case ClassKind.Aggregate when !(ins.OpCode.Name == "ldfld" && next?.OpCode.Name == "ldfld"):
                    Report(method, ins.Offset, DiagnosticCodes.StructCopy,
                        $"field '{field.Name}' is the struct '{field.FieldType}'; copying it by value is not supported. Take its address ('ref'), or read its fields.");
                    break;
                case ClassKind.Unsupported:
                    var (code, reason) = TypeProblem(field.FieldType, cls);
                    Report(method, ins.Offset, code, $"field '{field.Name}': {reason}");
                    break;
            }
        }

        private void CheckStatic(ClrMethod method, Instruction ins, string stem)
        {
            // Where C# keeps a lambda's delegate: the lambda is what is wrong, and is reported as that.
            if (ins.Operand is not FieldRef field || field.DeclaringType is NamedSig { FullName: var declaring } && declaring.EndsWith("+<>c", StringComparison.Ordinal))
                return;

            if (obj is null || !obj.Declares(field))
            {
                Report(method, ins.Offset, DiagnosticCodes.StaticState,
                    $"static field '{field.DeclaringType}.{field.Name}' is not part of this BPF object. A program may only use the maps and globals its [BpfObject] class declares.");
                return;
            }

            if (obj.FindKernelVariable(field) is not null)
            {
                if (stem != "ldsfld")
                    Report(method, ins.Offset, DiagnosticCodes.StaticState, $"kernel variable '{field.Name}' cannot be assigned or have its address taken.");
            }
            else if (obj.FindMap(field) is not null)
            {
                if (stem != "ldsfld")
                    Report(method, ins.Offset, DiagnosticCodes.StaticState, $"map '{field.Name}' cannot be assigned or have its address taken; call its methods.");
            }
            else if (obj.FindGlobal(field) is { ReadOnly: true } && stem != "ldsfld" && method.Name != ".cctor")
            {
                Report(method, ins.Offset, DiagnosticCodes.StaticState,
                    $"'{field.Name}' is readonly: its value is fixed when the program loads (it lives in .rodata). Remove 'readonly' if the program must change it.");
            }
        }

        // ------------------------------------------------------------ calls

        private void CheckCall(ClrMethod caller, Instruction ins, bool isVirtual)
        {
            if (ins.Operand is not MethodRef call || KernelSurface.IsIntrinsic(call) || KernelSurface.IsSizeOf(call))
                return;

            // Indexing an array of a kernel structure: C# writes the helper into the program's own assembly.
            switch (KernelSurface.InlineArray(call))
            {
                case InlineArrayAccess.First or InlineArrayAccess.Element:
                    return;
                case InlineArrayAccess.Span:
                    Report(caller, ins.Offset, DiagnosticCodes.UnsupportedType,
                        "an array in a structure is indexed by a constant (`h.HDest[1]`): a variable index, or a span of the array, needs a range check that throws.");
                    return;
            }

            var target = call.Definition is { } def && def.Handle.Kind == System.Reflection.Metadata.HandleKind.MethodDefinition
                ? def.Assembly.GetMethod((System.Reflection.Metadata.MethodDefinitionHandle)def.Handle)
                : null;
            // The span a variable index of an array makes is indexed right after: the index above has said what is wrong.
            if (call.DeclaringType is GenericInstSig { Generic.FullName: "System.Span`1" or "System.ReadOnlySpan`1" }
                && caller.Body!.Instructions.Any(i => i.Operand is MethodRef other && KernelSurface.InlineArray(other) == InlineArrayAccess.Span))
                return;

            var display = $"{call.DeclaringType}.{call.Name}";
            const string Allowed = "Callable from BPF code: members of Nbpf.Kernel (Bpf.*, Atomic.*, maps, Packet, the header types), and static methods in your own code that follow the same rules.";

            if (target is null || KernelSurface.IsFrameworkAssembly(target.DeclaringType.Assembly.Name))
            {
                Report(caller, ins.Offset, DiagnosticCodes.DisallowedCall,
                    $"calls to '{display}' are not allowed: the framework is not compiled to BPF. {Allowed}");
                return;
            }

            if (KernelSurface.IsKernelAssembly(target.DeclaringType.Assembly.Name))
            {
                // A member of the surface with a body (a header getter) is inlined; a stub with none is an unlisted helper.
                if (target.Body is null)
                    Report(caller, ins.Offset, DiagnosticCodes.DisallowedCall, $"'{display}' has no BPF implementation yet.");
                return;
            }

            if (!call.GenericArguments.IsDefaultOrEmpty || call.Signature.GenericParameterCount > 0)
            {
                Report(caller, ins.Offset, DiagnosticCodes.DisallowedCall, $"calls to the generic method '{display}' are not allowed; write it for the types you need. {Allowed}");
                return;
            }

            if ((target.Attributes & MethodAttributes.Virtual) != 0 || (target.DeclaringType.Attributes & TypeAttributes.Interface) != 0)
            {
                Report(caller, ins.Offset, DiagnosticCodes.IndirectCall,
                    $"'{display}' is a virtual or interface method; BPF calls must be resolved at compile time. Make it a static method.");
                return;
            }

            if (call.Signature.HasThis && !IsStruct(target.DeclaringType))
            {
                Report(caller, ins.Offset, DiagnosticCodes.DisallowedCall,
                    $"'{display}' is an instance method of a class; there are no objects in a BPF program. Make it a static method, or a method of a struct. {Allowed}");
                return;
            }

            if (ObjectModelReader.ProgramOf(target) is not null)
            {
                Report(caller, ins.Offset, DiagnosticCodes.DisallowedCall,
                    $"'{display}' is a program, which only the kernel runs; it cannot be called. Move the shared code into a static method without a program attribute, and call that from both.");
                return;
            }

            // Said at the call: the method itself has no line.
            if (target.Body is null)
            {
                Report(caller, ins.Offset, DiagnosticCodes.DisallowedCall, $"'{display}' has no body to compile (abstract, extern or runtime-implemented).");
                return;
            }

            // Compiled code: check it as well, and watch for a way back to something already on the call stack.
            if (_active.Contains(target))
            {
                var cycle = _active.SkipWhile(m => m != target).Select(m => m.Name).Append(target.Name);
                Report(caller, ins.Offset, DiagnosticCodes.Recursion,
                    $"recursion is not supported ({string.Join(" calls ", cycle)}): the verifier must bound the stack. Use a bounded loop.");
                return;
            }

            if (!_calls.TryGetValue(caller, out var edges))
                _calls[caller] = edges = [];
            edges.Add(target);
            Visit(target, null);
        }

        /// <summary>A function given to a helper to call back: a static method of the program's own, checked like any it calls.</summary>
        private void CheckCallback(ClrMethod caller, Instruction ins)
        {
            var named = (MethodRef)ins.Operand!;
            var callback = named.Definition is { } def && def.Handle.Kind == System.Reflection.Metadata.HandleKind.MethodDefinition
                ? def.Assembly.GetMethod((System.Reflection.Metadata.MethodDefinitionHandle)def.Handle)
                : null;
            if (callback?.Body is null || named.Signature.HasThis || !named.GenericArguments.IsDefaultOrEmpty || KernelSurface.IsKernelAssembly(callback.DeclaringType.Assembly.Name))
            {
                Report(caller, ins.Offset, DiagnosticCodes.IndirectCall, $"'{named.Name}' cannot be a callback: give a static method of your own, by name (a lambda is not one).");
                return;
            }

            if (ObjectModelReader.ProgramOf(callback) is not null)
            {
                Report(caller, ins.Offset, DiagnosticCodes.DisallowedCall,
                    $"'{named.Name}' is a program, which only the kernel runs; it cannot be a callback. Give a static method without a program attribute.");
                return;
            }

            if (_active.Contains(callback))
            {
                Report(caller, ins.Offset, DiagnosticCodes.Recursion, $"recursion is not supported ('{callback.Name}' is a callback of itself).");
                return;
            }

            if (!_calls.TryGetValue(caller, out var edges))
                _calls[caller] = edges = [];
            edges.Add(callback);
            Visit(callback, null);
        }

        private static bool IsStruct(ClrType type) => type.BaseType is NamedSig { FullName: "System.ValueType" };
    }
}
