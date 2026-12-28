using System.Reflection.Metadata;
using Nbpf.Btf;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>Where a program's parameter gets its value from.</summary>
internal enum ParameterSource
{
    /// <summary>The program's context itself.</summary>
    Context,

    /// <summary>A slot of the context, or a register a kprobe is entered with.</summary>
    Argument,

    /// <summary>The register a kretprobe finds the return value in.</summary>
    ReturnRegister,

    /// <summary>An argument of a USDT probe, which is where the probe's note says.</summary>
    UsdtArgument,
}

/// <summary>
/// One parameter of a program on a prototype of the kernel: where its value is, and how many bytes of it the C# type takes. <see cref="Trusted"/> is false for a pointer
/// the verifier does not know the type of, so it is probe read: a raw tracepoint's, or one declared <c>[Unchecked]</c> as another structure than the kernel's.
/// </summary>
internal sealed record ParameterBinding(ParameterSource Source, int Index, int Size, bool Signed, bool Pointer, bool Trusted = true)
{
    /// <summary>A <c>MapValue&lt;T&gt;</c> of an iterator: a key or a value of the map, which may be null.</summary>
    public bool Buffer { get; init; }

    /// <summary>What the programs or modules before this one decided: the last parameter of an fmod_ret or LSM program.</summary>
    public bool Previous { get; init; }

    /// <summary>A writable raw tracepoint's buffer, taken by <c>ref</c>: what the tracepoint's first argument points to, read and written in place.</summary>
    public bool Writable { get; init; }
}

/// <summary>
/// What the parameters of a program on a prototype of the kernel are (a function's for <c>[Fentry]</c>, <c>[Fexit]</c>, <c>[Kprobe]</c>, <c>[Kretprobe]</c> and
/// <c>[FmodRet]</c>; a tracepoint's; a security hook's; an iterator target's; an interface member's): an optional context, then the arguments in order (for an fexit,
/// fmod_ret or LSM program, then the return value; for a kretprobe, only that), each typed as the prototype says.
/// </summary>
/// <param name="Parameters">One per C# parameter.</param>
/// <param name="ReturnSlot">For a program that sees what was returned or decided: the context slot it is in.</param>
internal sealed record ProgramBindings(IReadOnlyList<ParameterBinding> Parameters, int? ReturnSlot);

/// <summary>A problem with a parameter list; a warning is what the compiler could not check.</summary>
internal sealed record BindingProblem(string Message, bool Warning = false);

/// <summary>What a program of <see cref="ProgramKind.Kprobe"/> is on, which its section says.</summary>
internal enum ProbeStyle
{
    /// <summary>One kernel function (<c>kprobe/f</c>), whose prototype the parameters are checked against.</summary>
    Kernel,

    /// <summary>Kernel functions, given by name, pattern or at attach (<c>kprobe.multi</c>).</summary>
    KernelMulti,

    /// <summary>Functions of a user-space binary (<c>uprobe</c>, <c>uprobe.multi</c>): nothing to check the parameters against.</summary>
    User,

    /// <summary>A USDT probe (<c>usdt</c>).</summary>
    Usdt,
}
/// <summary>A prototype the parameters are checked against: the arguments a program can declare, what is returned, and the words that say what it is.</summary>
internal sealed record Prototype(string Name, IReadOnlyList<BtfParam> Arguments, IBtfType? Return, string Text);

internal static class ProgramParameters
{
    /// <summary>The registers x86_64 passes arguments in, which is what a kprobe's arguments can be read from on every architecture.</summary>
    internal const int ProbeRegisters = 6;

    private const string KPtr = "Nbpf.Kernel.KPtr`1";
    private const string MapValue = "Nbpf.Kernel.MapValue`1";

    /// <summary>A netfilter program's parameters: the state of the hook and the packet, in the context's two slots, or the first of them or none.</summary>
    internal static bool IsNetfilterArguments(IReadOnlyList<TypeSig> parameters)
    {
        string[] pointees = ["NfHookState", "SkBuff"];
        return parameters.Count <= pointees.Length && parameters.Select((p, i) =>
            p is GenericInstSig { Generic.FullName: "Nbpf.Kernel.KPtr`1", Arguments: [NamedSig pointee] } && pointee.FullName.EndsWith("Vmlinux+" + pointees[i], StringComparison.Ordinal)).All(ok => ok);
    }

    /// <summary>True for a program whose parameters are those of a prototype of the kernel, read from its context at the start.</summary>
    internal static bool HasPrototype(ProgramKind kind) => kind is ProgramKind.Fentry or ProgramKind.Fexit or ProgramKind.Kprobe or ProgramKind.RawTracepoint
        or ProgramKind.RawTracepointWritable or ProgramKind.BtfTracepoint or ProgramKind.FmodRet or ProgramKind.Lsm or ProgramKind.LsmCgroup or ProgramKind.Iterator or ProgramKind.StructOps;

    /// <summary>The most arguments of a USDT probe a program takes.</summary>
    internal const int UsdtArguments = 12;

    internal static ProbeStyle StyleOf(ProgramInfo program)
    {
        var kind = program.Section.Split('/')[0];
        return kind switch
        {
            "kprobe.multi" or "kretprobe.multi" or "kprobe.session" => ProbeStyle.KernelMulti,
            "uprobe" or "uretprobe" or "uprobe.multi" or "uretprobe.multi" or "uprobe.session" => ProbeStyle.User,
            "usdt" => ProbeStyle.Usdt,
            _ => ProbeStyle.Kernel,
        };
    }

    /// <summary>What the section names after its kind: the kernel function, tracepoint, hook, iterator target or member, or nothing.</summary>
    internal static string Function(ProgramInfo program) =>
        program.Section.IndexOf('/', StringComparison.Ordinal) is var at and >= 0 ? program.Section[(at + 1)..] : "";

    internal static bool IsReturnProbe(ProgramInfo program) =>
        program.Section.StartsWith("kretprobe", StringComparison.Ordinal) || program.Section.StartsWith("uretprobe", StringComparison.Ordinal);

    /// <summary>The type of the context a program may take first, or null where it takes none.</summary>
    internal static string? ContextName(ProgramInfo program) => program.Kind switch
    {
        ProgramKind.Fentry => "FentryContext",
        ProgramKind.Fexit => "FexitContext",
        ProgramKind.Kprobe => StyleOf(program) == ProbeStyle.Usdt ? "UsdtContext" : "KprobeContext",
        ProgramKind.RawTracepoint or ProgramKind.RawTracepointWritable or ProgramKind.BtfTracepoint => "RawTracepointContext",
        ProgramKind.FmodRet => "FmodRetContext",
        ProgramKind.Lsm or ProgramKind.LsmCgroup => "LsmContext",
        ProgramKind.Iterator => "IteratorContext",
        _ => null,
    };

    /// <summary>The C# attribute that declares the program, as a message names it.</summary>
    internal static string Attribute(ProgramInfo program)
    {
        if (program.Kind != ProgramKind.Kprobe)
        {
            return program.Kind switch
            {
                ProgramKind.StructOps => "[StructOpsMember]",
                ProgramKind.RawTracepointWritable => "[RawTracepoint]",
                _ => $"[{program.Kind}]",
            };
        }

        var multi = program.Section.Split('/')[0] is var kind && kind.EndsWith(".session", StringComparison.Ordinal) ? "Session"
            : kind.EndsWith(".multi", StringComparison.Ordinal) ? "Multi" : "";
        return StyleOf(program) switch
        {
            ProbeStyle.Usdt => "[Usdt]",
            ProbeStyle.User => IsReturnProbe(program) ? $"[Uretprobe{multi}]" : $"[Uprobe{multi}]",
            _ => IsReturnProbe(program) ? $"[Kretprobe{multi}]" : $"[Kprobe{multi}]",
        };
    }

    /// <summary>The slots of the context before the first parameter a program can declare: an iterator's first is its <c>bpf_iter_meta</c>.</summary>
    private static int HiddenSlots(ProgramKind kind) => kind == ProgramKind.Iterator ? 1 : 0;

    /// <summary>The kernel function a program's parameters are those of, or null for a program on a tracepoint, an iterator target, a member or no one function.</summary>
    internal static string? KernelFunction(ProgramInfo program)
    {
        var name = Function(program);
        return program.OnBpfProgram || name.Length == 0 || name.AsSpan().ContainsAny("+*?") ? null : program.Kind switch
        {
            ProgramKind.Lsm or ProgramKind.LsmCgroup => "bpf_lsm_" + name,
            ProgramKind.Fentry or ProgramKind.Fexit or ProgramKind.FmodRet => name,
            ProgramKind.Kprobe when StyleOf(program) is ProbeStyle.Kernel or ProbeStyle.KernelMulti && !IsReturnProbe(program) => name,
            _ => null,
        };
    }

    private static IReadOnlyList<Prototype> Candidates(ProgramInfo program, Helpers.KernelVersion target)
    {
        var name = Function(program);
        // A function of the pinned kernel, with the parameters the target kernel gives it.
        Prototype Of(IBtfFunc f, int hidden)
        {
            var (changed, releases) = hidden == 0 ? KernelPrototypes.OnTarget(f.Name, target) : (null, "");
            var parameters = changed ?? f.Proto.Params;
            return new Prototype(f.Name, [.. parameters.Where(p => p.Type is not null).Skip(hidden)], f.Proto.ReturnType,
                KernelPrototypes.Describe(f.Proto.ReturnType, f.Name, parameters) + releases);
        }

        switch (program.Kind)
        {
            case ProgramKind.StructOps:
            {
                var slot = program.Slot!;
                var arguments = slot.Prototype.Params.Where(p => p.Type is not null).ToList();
                return [new Prototype(slot.Member, arguments, slot.Prototype.ReturnType,
                    $"'{slot.Member}' of 'struct {slot.Structure}', {KernelPrototypes.Describe(slot.Prototype.ReturnType)} (*)({string.Join(", ", arguments.Select(a => KernelPrototypes.Describe(a.Type)))})")];
            }

            case ProgramKind.RawTracepoint or ProgramKind.RawTracepointWritable or ProgramKind.BtfTracepoint:
            {
                if (KernelPrototypes.Tracepoint(name) is not { } proto)
                    return [];
                // The first is the data the kernel gives every probe of the tracepoint, which is not the program's.
                var arguments = proto.Params.Skip(1).ToList();
                return [new Prototype(name, arguments, null, $"the tracepoint {name}({string.Join(", ", arguments.Select(a => KernelPrototypes.Describe(a.Type)))})")];
            }

            case ProgramKind.Lsm or ProgramKind.LsmCgroup:
                return [.. KernelPrototypes.Find("bpf_lsm_" + name).Select(f => Of(f, 0))];
            case ProgramKind.Iterator:
                return [.. KernelPrototypes.Find("bpf_iter_" + name)
                    .Where(f => f.Proto.Params.Count > 0 && KernelPrototypes.Strip(f.Proto.Params[0].Type) is IBtfPtr p && KernelPrototypes.Strip(p.Pointee)?.Name == "bpf_iter_meta")
                    .Select(f => Of(f, 1))];
            default:
                return name.Contains('+', StringComparison.Ordinal) ? [] : [.. KernelPrototypes.Find(name).Select(f => Of(f, 0))];
        }
    }

    /// <summary>Binds the parameters of <paramref name="method"/>. Null when they cannot be bound; <paramref name="problems"/> says why.</summary>
    internal static ProgramBindings? Bind(ClrMethod method, ProgramInfo program, Helpers.KernelVersion target, out List<BindingProblem> problems)
    {
        problems = [];
        var function = Function(program);
        var parameters = method.Signature.Parameters;
        var first = ContextName(program) is { } name && parameters.Length > 0 && parameters[0] is NamedSig { FullName: var context } && context == $"Nbpf.Kernel.{name}" ? 1 : 0;
        var declared = parameters.Length - first;

        // Nothing says what a user-space function or a probe takes, nor which function a pattern will match: the parameters are read as declared.
        var style = StyleOf(program);
        if (style == ProbeStyle.Usdt)
            return Probe(method, program, first, problems);
        if (style == ProbeStyle.User || (style == ProbeStyle.KernelMulti && (function.Length == 0 || function.AsSpan().ContainsAny('*', '?'))))
            return Unchecked(method, program, first, problems);

        // A BPF program's function has no prototype here: the parameters are read as declared, and the loader checks them against the target's BTF.
        if (program.OnBpfProgram)
            return Unchecked(method, program, first, problems);

        var candidates = Candidates(program, target);
        if (candidates.Count == 0)
        {
            var bindings = Unchecked(method, program, first, problems);
            if (bindings is not null && declared > 0)
            {
                var what = program.Kind switch
                {
                    ProgramKind.RawTracepoint or ProgramKind.RawTracepointWritable or ProgramKind.BtfTracepoint => $"the tracepoint '{function}'",
                    ProgramKind.Lsm or ProgramKind.LsmCgroup => $"the security hook '{function}'",
                    ProgramKind.Iterator => $"the iterator target '{function}'",
                    _ => $"'{function}'",
                };
                problems.Add(new BindingProblem(
                    function.Contains('+', StringComparison.Ordinal)
                        ? $"'{function}' is a point inside a function, where the arguments are no longer in their registers: the parameters of '{method.Name}' are read as if at its entry."
                        : $"{what} is not in the kernel BTF the compiler knows, so the parameters of '{method.Name}' are not checked against its prototype: they are read in order, as declared.",
                    Warning: true));
            }

            return bindings;
        }

        // The same name may be several functions; the first one the parameters fit is the one meant.
        List<BindingProblem>? failures = null;
        foreach (var candidate in candidates)
        {
            var found = new List<BindingProblem>();
            if (Against(method, program, candidate, first, found) is { } bindings)
            {
                problems.AddRange(found);
                return bindings;
            }

            failures ??= found;
        }

        problems.AddRange(failures!);
        return null;
    }

    private static ProgramBindings? Against(ClrMethod method, ProgramInfo program, Prototype prototype, int first, List<BindingProblem> problems)
    {
        var arguments = prototype.Arguments;
        var returns = KernelPrototypes.Strip(prototype.Return);
        var declared = method.Signature.Parameters.Length - first;
        var result = new List<ParameterBinding>();
        if (first == 1)
            result.Add(new ParameterBinding(ParameterSource.Context, 0, 8, false, false));

        // The slot (or register) each argument starts at: a structure of 9 to 16 bytes takes two.
        var slots = new List<int>();
        var next = HiddenSlots(program.Kind);
        foreach (var argument in arguments)
        {
            slots.Add(next);
            next += Math.Max(1, (KernelPrototypes.SizeOf(argument.Type) + 7) / 8);
        }

        var returnProbe = IsReturnProbe(program);
        var takes = returnProbe ? 0 : arguments.Count;
        var seesReturn = program.Kind is ProgramKind.Fexit or ProgramKind.FmodRet or ProgramKind.Lsm;
        var allowsReturn = returns is not null && (returnProbe || seesReturn);
        if (declared > takes + (allowsReturn ? 1 : 0))
        {
            var what = returnProbe
                ? "a kretprobe has only the return value, the arguments are gone"
                : $"it has {arguments.Count} argument{(arguments.Count == 1 ? "" : "s")}" + (seesReturn ? (returns is null ? " and returns nothing" : ", and then the return value") : "");
            problems.Add(new BindingProblem($"'{method.Name}' declares {declared} parameters for {prototype.Text}: {what}."));
            return null;
        }

        for (var i = 0; i < declared; i++)
        {
            var isReturn = i >= takes;
            var kernelType = isReturn ? prototype.Return : arguments[i].Type;
            var name = method.ParameterNames[first + i];
            var what = isReturn ? "the return value" : arguments[i].Name is { Length: > 0 } argumentName ? $"argument {i + 1} ('{argumentName}')" : $"argument {i + 1}";
            if (program.Kind == ProgramKind.RawTracepointWritable && i == 0 && Referenced(method.Signature.Parameters[first]) is { } buffer
                && KernelPrototypes.Strip(kernelType) is IBtfPtr writable)
            {
                // What may be written is what the tracepoint says it gives: no more than the pointer's target.
                var room = KernelPrototypes.SizeOf(writable.Pointee);
                if (TypeLayouts.Of(buffer, out var why)?.Size is not { } size || (room > 0 && size > room))
                {
                    problems.Add(new BindingProblem(
                        $"parameter '{name}' of '{method.Name}' is 'ref {buffer}'{(why is null ? "" : $" ({why})")}, but {what} of {prototype.Text} is " +
                        $"'{KernelPrototypes.Describe(kernelType)}': declare it as a ref to a number or a struct of at most {room} bytes."));
                    return null;
                }

                result.Add(Buffer(slots[i]));
                continue;
            }

            var (binding, expected) = Match(method.Signature.Parameters[first + i], KernelPrototypes.Strip(kernelType), program,
                method.ParameterAttributes(first + i).Any(a => a.TypeName == "Nbpf.Kernel.UncheckedAttribute"));
            if (binding is null)
            {
                problems.Add(new BindingProblem(
                    $"parameter '{name}' of '{method.Name}' is '{method.Signature.Parameters[first + i]}', but {what} of {prototype.Text} is " +
                    $"'{KernelPrototypes.Describe(kernelType)}': declare it as {expected}."
                    + (KernelPrototypes.Strip(kernelType) is IBtfPtr && Declared(method.Signature.Parameters[first + i]) is { Pointer: true, Buffer: false }
                        ? " If the kernel the program is for has another type there than the pinned one, mark the parameter [Unchecked]."
                        : "")));
                return null;
            }

            if (program.Kind is ProgramKind.RawTracepoint or ProgramKind.RawTracepointWritable)
                binding = binding with { Trusted = false };

            if (program.Kind == ProgramKind.Kprobe)
            {
                if (returnProbe)
                    result.Add(binding with { Source = ParameterSource.ReturnRegister });
                else if (slots[i] >= ProbeRegisters)
                {
                    problems.Add(new BindingProblem(
                        $"parameter '{name}' of '{method.Name}' is passed on the stack of {prototype.Name}: a [Kprobe] reads arguments from registers, at most the first {ProbeRegisters}. Use [Fentry], which has them all."));
                    return null;
                }
                else
                {
                    result.Add(binding with { Source = ParameterSource.Argument, Index = slots[i] });
                }
            }
            else
            {
                result.Add(binding with { Source = ParameterSource.Argument, Index = isReturn ? next : slots[i], Previous = isReturn && program.Kind != ProgramKind.Fexit });
            }
        }

        return new ProgramBindings(result, seesReturn && returns is not null ? next : null);
    }

    /// <summary>The bindings for a prototype the compiler does not know: each parameter in the next slot.</summary>
    private static ProgramBindings? Unchecked(ClrMethod method, ProgramInfo program, int first, List<BindingProblem> problems)
    {
        var returnProbe = IsReturnProbe(program);
        var declared = method.Signature.Parameters.Length - first;
        if (returnProbe && declared > 1)
        {
            problems.Add(new BindingProblem($"'{method.Name}' declares {declared} parameters: {Article(Attribute(program))} program has only the return value, the arguments are gone."));
            return null;
        }

        if (program.Kind == ProgramKind.Kprobe && !returnProbe && declared > ProbeRegisters)
        {
            problems.Add(new BindingProblem($"'{method.Name}' declares {declared} arguments: {Article(Attribute(program))} program reads them from registers, at most {ProbeRegisters}."));
            return null;
        }

        var result = new List<ParameterBinding>();
        if (first == 1)
            result.Add(new ParameterBinding(ParameterSource.Context, 0, 8, false, false));
        for (var i = 0; i < declared; i++)
        {
            var type = method.Signature.Parameters[first + i];
            if (program.Kind == ProgramKind.RawTracepointWritable && i == 0 && Referenced(type) is { } buffer && TypeLayouts.Of(buffer, out _) is not null)
            {
                result.Add(Buffer(0));
                continue;
            }

            if (Declared(type) is not { } binding || (binding.Buffer && program.Kind != ProgramKind.Iterator))
            {
                problems.Add(new BindingProblem(
                    $"parameter '{method.ParameterNames[first + i]}' of '{method.Name}' is '{type}': {Attribute(program)} parameters are integers, bools, enums or KPtr<T>, after an optional {ContextName(program)}."));
                return null;
            }

            if (binding.Pointer && StyleOf(program) == ProbeStyle.User)
            {
                problems.Add(new BindingProblem(
                    $"parameter '{method.ParameterNames[first + i]}' of '{method.Name}' is '{type}': a pointer of a user-space function is not a kernel pointer. Declare it as a ulong and read it with Bpf.ProbeReadUser."));
                return null;
            }

            if (program.Kind is ProgramKind.RawTracepoint or ProgramKind.RawTracepointWritable)
                binding = binding with { Trusted = false };
            result.Add(binding with { Source = returnProbe ? ParameterSource.ReturnRegister : ParameterSource.Argument, Index = i + HiddenSlots(program.Kind) });
        }

        return new ProgramBindings(result, null);
    }

    /// <summary>The bindings of a USDT program: each parameter is the probe's argument at its position.</summary>
    private static ProgramBindings? Probe(ClrMethod method, ProgramInfo program, int first, List<BindingProblem> problems)
    {
        var declared = method.Signature.Parameters.Length - first;
        if (declared > UsdtArguments)
        {
            problems.Add(new BindingProblem($"'{method.Name}' declares {declared} arguments: a USDT probe has at most {UsdtArguments}."));
            return null;
        }

        var result = new List<ParameterBinding>();
        if (first == 1)
            result.Add(new ParameterBinding(ParameterSource.Context, 0, 8, false, false));
        for (var i = 0; i < declared; i++)
        {
            var type = method.Signature.Parameters[first + i];
            if (Declared(type) is not { Pointer: false } binding)
            {
                problems.Add(new BindingProblem(
                    $"parameter '{method.ParameterNames[first + i]}' of '{method.Name}' is '{type}': {Attribute(program)} parameters are integers, bools or enums, after an optional {ContextName(program)}; an argument that is an address is a ulong."));
                return null;
            }

            result.Add(binding with { Source = ParameterSource.UsdtArgument, Index = i });
        }

        return new ProgramBindings(result, null);
    }

    private static string Article(string attribute) => attribute is "[Fentry]" or "[Fexit]" ? $"an {attribute}" : $"a {attribute}";

    /// <summary>What a <c>ref</c> parameter refers to, or null for a parameter passed by value or as <c>in</c> or <c>out</c>.</summary>
    private static TypeSig? Referenced(TypeSig type) => type is ByRefSig reference ? reference.Element : null;

    private static ParameterBinding Buffer(int slot) => new(ParameterSource.Argument, slot, 8, false, true) { Writable = true };

    /// <summary>
    /// What a program on a BPF program's function declares of the function's parameters (and, for an fexit, of what it returns), for the loader to check against the
    /// target's BTF: for each, <c>s</c> or <c>u</c> and a size in bytes, <c>b</c> for a bool, <c>p</c> for a pointer; comma separated.
    /// </summary>
    internal static string Declaration(ClrMethod method, ProgramInfo program)
    {
        var parameters = method.Signature.Parameters;
        var first = parameters.Length > 0 && parameters[0] is NamedSig { FullName: var context } && context == $"Nbpf.Kernel.{ContextName(program)}" ? 1 : 0;
        return string.Join(",", parameters.Skip(first).Select(type => Declared(type) switch
        {
            null => "?", // refused already, where the parameters were bound
            { Pointer: true } => "p",
            _ when IsBool(type) => "b",
            var scalar => (scalar.Signed ? "s" : "u") + scalar.Size,
        }));
    }

    /// <summary>What a C# parameter type reads, on its own: null for a type a kernel argument cannot be.</summary>
    private static ParameterBinding? Declared(TypeSig type)
    {
        switch (type)
        {
            case ModifiedSig m:
                return Declared(m.Unmodified);
            case GenericInstSig { Generic.FullName: KPtr }:
                return new ParameterBinding(ParameterSource.Argument, 0, 8, false, true);
            case GenericInstSig { Generic.FullName: MapValue }:
                return new ParameterBinding(ParameterSource.Argument, 0, 8, false, true) { Buffer = true };
            case PrimitiveSig p:
                var (size, signed) = p.Code switch
                {
                    PrimitiveTypeCode.Boolean or PrimitiveTypeCode.Byte => (1, false),
                    PrimitiveTypeCode.SByte => (1, true),
                    PrimitiveTypeCode.Char or PrimitiveTypeCode.UInt16 => (2, false),
                    PrimitiveTypeCode.Int16 => (2, true),
                    PrimitiveTypeCode.UInt32 => (4, false),
                    PrimitiveTypeCode.Int32 => (4, true),
                    PrimitiveTypeCode.UInt64 or PrimitiveTypeCode.UIntPtr => (8, false),
                    PrimitiveTypeCode.Int64 or PrimitiveTypeCode.IntPtr => (8, true),
                    _ => (0, false),
                };
                return size == 0 ? null : new ParameterBinding(ParameterSource.Argument, 0, size, signed, false);
            case NamedSig named when TypeLayouts.EnumUnderlying(named) is { } underlying:
                return Declared(underlying);
            default:
                return null;
        }
    }

    /// <summary>Whether a C# type fits a kernel type, and if not, which ones would.</summary>
    internal static (ParameterBinding? Binding, string Expected) Match(TypeSig type, IBtfType? kernel, ProgramInfo program, bool anyStructure)
    {
        var declared = Declared(type);
        switch (kernel)
        {
            case IBtfPtr pointer:
            {
                var pointee = KernelPrototypes.Strip(pointer.Pointee);
                var structure = pointee is IBtfStruct or IBtfUnion or IBtfFwd && pointee.Name.Length > 0 ? pointee.Name : null;
                // A map's key and value reach an iterator as `void *`: what they are is the program's to say.
                var buffer = program.Kind == ProgramKind.Iterator && pointee is null;
                var expected = structure is null
                    ? (buffer ? "MapValue<T>, " : "") + "KPtr<Vmlinux.Void> or ulong (its address)"
                    : $"a KPtr to the Vmlinux type of 'struct {structure}', KPtr<Vmlinux.Void> or ulong (its address)";
                if (declared is { Buffer: true })
                    return (buffer ? declared : null, expected);
                if (declared is { Pointer: true })
                {
                    var target = KernelNameOfTarget(type);
                    if (target is "void" || (structure is not null && target == structure))
                        return (declared, expected);
                    // The verifier gives the list a queueing discipline drops into (`struct sk_buff **`) as the structure its kfunc takes it as.
                    if (program.Slot is { Structure: "Qdisc_ops" } && pointee is IBtfPtr && target == "bpf_sk_buff_ptr")
                        return (declared, expected);
                    // The verifier gives a congestion control's `struct sock *` as the tcp_sock it is.
                    if (program.Slot is { Structure: "tcp_congestion_ops" } && structure == "sock" && target == "tcp_sock")
                        return (declared, expected);
                    return (structure is not null && anyStructure ? declared with { Trusted = false } : null, expected);
                }

                return (declared is { Size: 8 } ? declared : null, expected);
            }

            case IBtfInt integer when integer.IsBool:
                return (declared is { Pointer: false, Size: 1 } ? declared : null, "bool or byte");
            case IBtfInt integer:
                // A plain char is signed on one architecture and not on another, so either C# byte type does.
                return (declared is { Pointer: false } && declared.Size == integer.SizeBytes && (integer.SizeBytes == 1 || declared.Signed == integer.IsSigned) && !IsBool(type)
                    ? declared
                    : null, IntegerName(integer.SizeBytes, integer.IsSigned));
            case IBtfEnum or IBtfEnum64:
            {
                var size = KernelPrototypes.SizeOf(kernel);
                return (declared is { Pointer: false } && declared.Size == size && !IsBool(type) ? declared : null, $"{IntegerName(size, false)} or {IntegerName(size, true)}");
            }

            case IBtfStruct or IBtfUnion:
            {
                // Passed by value: a small one is an integer of its size (kuid_t is a uint); of a larger one, its first eight bytes.
                var size = KernelPrototypes.SizeOf(kernel);
                var want = size is 1 or 2 or 4 or 8 ? size : 8;
                return (declared is { Pointer: false } && declared.Size == want && !IsBool(type) ? declared : null, $"{IntegerName(want, false)} (a structure passed by value)");
            }

            default:
                return (null, "nothing: no C# type reads it (use the context's Arg)");
        }
    }

    private static bool IsBool(TypeSig type) => type is PrimitiveSig { Code: PrimitiveTypeCode.Boolean };

    private static string IntegerName(int size, bool signed) => (size, signed) switch
    {
        (1, true) => "sbyte",
        (1, false) => "byte",
        (2, true) => "short",
        (2, false) => "ushort",
        (4, true) => "int",
        (4, false) => "uint",
        (16, _) => "ulong",
        (_, true) => "long",
        _ => "ulong",
    };

    /// <summary>The kernel's name for what <c>KPtr&lt;T&gt;</c> points to (<c>void</c> for <c>Vmlinux.Void</c>), or null where T is not a kernel type.</summary>
    private static string? KernelNameOfTarget(TypeSig pointer)
    {
        if (pointer is not GenericInstSig { Arguments: [NamedSig { Definition: { } definition } target] })
            return pointer is GenericInstSig { Arguments: [NamedSig { FullName: "Nbpf.Kernel.Vmlinux+Void" }] } ? "void" : null;
        if (target.FullName == "Nbpf.Kernel.Vmlinux+Void")
            return "void";

        var clr = definition.Assembly.GetType(definition.Handle);
        return clr.CustomAttributes.FirstOrDefault(a => a.TypeName == "Nbpf.Kernel.KernelTypeAttribute")?.FixedArguments[0].Value as string;
    }
}
