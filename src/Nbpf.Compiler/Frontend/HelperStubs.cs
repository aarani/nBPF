using System.Globalization;
using System.Reflection.Metadata;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

/// <summary>What the <c>[HelperStub]</c> of a method says: the helper it calls and what fills each register.</summary>
internal sealed record HelperStub(string Helper, IReadOnlyList<string> Registers, bool Kfunc = false, string? Node = null);

/// <summary>A call of a kfunc: its name, and whether what it returns may be null and has to be checked.</summary>
internal sealed record KfuncCall(string Name, bool Nullable);

internal static class HelperStubs
{
    private const string AttributeName = "Nbpf.Kernel.HelperStubAttribute", KfuncAttributeName = "Nbpf.Kernel.KfuncStubAttribute";

    internal static HelperStub? Find(MethodRef method)
    {
        if (method.Definition is not { } definition || definition.Handle.Kind != HandleKind.MethodDefinition
            || definition.Assembly.GetMethod((MethodDefinitionHandle)definition.Handle) is not { } callee
            || callee.CustomAttributes.FirstOrDefault(a => a.TypeName is AttributeName or KfuncAttributeName) is not { } attribute)
            return null;

        var registers = (string)attribute.FixedArguments[1].Value!;
        var node = attribute.NamedArguments.FirstOrDefault(n => n.Name == "Node").Value as string;
        return new HelperStub((string)attribute.FixedArguments[0].Value!, registers.Split(',', StringSplitOptions.RemoveEmptyEntries), attribute.TypeName == KfuncAttributeName, node);
    }

    /// <summary>
    /// A register of a stub: what fills it (its letter, <c>R</c> for <c>sR</c>, the size of what the method returns, or <c>'\0'</c> for an argument as it is)
    /// and the number that goes with it. Null for one the compiler does not know.
    /// </summary>
    internal static (char Kind, long Number)? ParseRegister(string register)
    {
        if (register is "z" or "sR")
            return (register[^1], 0);
        var kind = register.Length > 0 && "#sbcilNtwnvVo".Contains(register[0]) ? register[0] : '\0';
        var style = kind == '#' ? NumberStyles.AllowLeadingSign : NumberStyles.None;
        return long.TryParse(register.AsSpan(kind == '\0' ? 0 : 1), style, CultureInfo.InvariantCulture, out var number) ? (kind, number) : null;
    }
}

internal sealed partial class FunctionBuilder
{
    /// <summary>A call of a helper through its stub: each register gets an argument as it is (a value, or the address a <c>ref</c> or <c>in</c> takes), or the size of what one refers to.</summary>
    private Entry? EmitHelperStub(MethodRef method, Entry[] args, HelperStub stub)
    {
        if (stub.Kfunc)
            RefusePointersAsMemory(method, stub);
        var values = args.Select(PopLike).ToArray();
        // The bytes of the array of the arguments from "v" or "V" on, which "z" is the size of.
        var listed = 0;
        var operands = stub.Registers
            .Select(register => HelperStubs.ParseRegister(register) switch
            {
                ('\0', var n) => values[(int)n],
                // "o": the argument as it is, which may be a literal null pointer (the socket a sk_lookup program clears its selection with).
                ('o', var n) => values[(int)n],
                ('#', var n) => Const(IrShape.I64, n),
                ('R', _) => Const(IrShape.I32, SizeOfResult(method)),
                ('s', var n) => Const(IrShape.I32, SizeOfReferent(method, (int)n)),
                // "c": the argument is the size the program gives of the memory of the argument before it, at most what that one's type holds.
                ('c', var n) => SizeWithin(method, values[(int)n], (int)n - 1),
                ('b', var n) => TypedPointer(method, values[(int)n], (int)n),
                ('i', var n) => TypeId(method, (int)n),
                ('l', var n) => LocalTypeId(method.GenericArguments[(int)n]),
                // The node of the object that argument is: the list or tree takes it by its link.
                ('N', var n) => Offset(values[(int)n], NodeOffset(method, method.GenericArguments[0], stub.Node!), BinOp.Add),
                ('t', var n) => Text(method, values[(int)n]),
                ('w', var n) => WritableText(method, values[(int)n]),
                ('n', var n) => Const(IrShape.I32, Text(method, values[(int)n]).Aux is GlobalInfo { Literal: { } bytes } ? bytes.Length : 0),
                // "v": with no arguments, what a helper takes for none. "V": a kfunc's, which may not be null.
                ('v', var n) => Listed(values[(int)n..], neverNull: false, out listed),
                ('V', var n) => Listed(values[(int)n..], neverNull: true, out listed),
                ('z', _) => Const(IrShape.I32, listed),
                _ => throw Unsupported(DiagnosticCodes.DisallowedCall, $"'{method.Name}' has a stub register '{register}' the compiler does not know."),
            })
            .ToArray();

        var cls = TypeClass.Classify(method.Signature.ReturnType);
        var call = Emit(stub.Kfunc ? Op.CallKfunc : Op.CallHelper, cls.Kind == ClassKind.Void ? IrShape.Void : cls.Shape, operands);
        call.Aux = stub.Kfunc ? new KfuncCall(stub.Helper, cls.IsMapValue) : "bpf_" + stub.Helper;
        // per_cpu_ptr and kptr_xchg give either: a kernel pointer, which the compiler does not ask a null check of, or a value it does.
        if (!stub.Kfunc && !cls.IsMapValue && stub.Helper is "per_cpu_ptr" or "this_cpu_ptr" or "kptr_xchg")
            call.Sub = HelperResults.KernelPointer;
        // An "s" register is the size of what a ref or in parameter refers to, and a "c" register the size the program gives of one; that parameter's own
        // register is the memory of that size. A size that is not a constant here can be anything up to the type's.
        var registers = stub.Registers.ToList();
        call.TakesNull = registers.Select((register, position) => (register, position)).Where(r => r.register[0] == 'o').Select(r => r.position).ToList();
        call.Buffers = registers
            .Select((register, position) => (register, position))
            .Where(r => r.register[0] is 's' or 'c')
            .Select(r =>
            {
                var buffered = (int)HelperStubs.ParseRegister(r.register)!.Value.Number - (r.register[0] == 'c' ? 1 : 0);
                return (Operand: registers.IndexOf(buffered.ToString(CultureInfo.InvariantCulture)),
                    Size: operands[r.position] is { Op: Op.Const } given ? (int)given.Imm : SizeOfReferent(method, buffered));
            })
            .Where(buffer => buffer.Operand >= 0)
            .ToList();
        // A result that is a node is given as the object it is in (C's container_of), where there is one.
        if (stub.Node is { } kind && cls.IsMapValue)
            return Entry.Of(ContainerOf(call, NodeOffset(method, method.GenericArguments[0], kind)));
        return cls.Kind == ClassKind.Void ? null : Entry.Of(call);
    }

    /// <summary>
    /// A kfunc's structure given as the caller's memory is a type parameter of the stub, which C# fills with whatever it is given: with a <c>KPtr</c> of another
    /// structure, for which there is no overload that takes a kernel object, it takes the address of the pointer for the address of the structure, and says
    /// no more than a warning (none where the parameter is <c>in</c>). That is refused here: no pointer of Nbpf.Kernel's is the memory of a structure.
    /// </summary>
    private void RefusePointersAsMemory(MethodRef method, HelperStub stub)
    {
        var registers = stub.Registers.ToList();
        for (var i = 0; i < method.Signature.Parameters.Length; i++)
        {
            var declared = method.Signature.Parameters[i];
            while (declared is ModifiedSig modified)
                declared = modified.Unmodified;
            if (declared is not ByRefSig { Element: GenericParamSig { IsMethod: true } generic })
                continue;

            var type = method.GenericArguments[generic.Index];
            if (TypeClass.Classify(type).Kind != ClassKind.Wrapper && !TypeLayouts.IsStoredPointer(type))
                continue;

            // The kernel's parameter is the place of this one among the registers, which a buffer's size and the like have places of their own in.
            var parameter = registers.IndexOf(i.ToString(CultureInfo.InvariantCulture));
            if (parameter >= 0 && KernelPrototypes.PointedStructure(stub.Helper, parameter) is { } structure)
                throw Unsupported(DiagnosticCodes.UnsupportedType,
                    $"'{method.Name}' takes a struct {structure}, and is given '{type}' as the memory of one, which would be the address of the pointer: "
                    + $"pass a pointer to a struct {structure} itself, by value, where the kfunc has an overload for it, or memory that holds the structure.");
        }
    }

    /// <summary>A size the program passes for the memory of the <c>ref</c> or <c>in</c> parameter <paramref name="buffered"/>: a constant one beyond what its type holds is refused.</summary>
    private IrInst SizeWithin(MethodRef method, IrInst size, int buffered)
    {
        var holds = SizeOfReferent(method, buffered);
        if (size is { Op: Op.Const } && (ulong)size.Imm > (ulong)holds)
            throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{method.Name}' is given a size of {size.Imm} bytes, and what it refers to has {holds}.");
        return size;
    }

    /// <summary>Where the one field of kernel type <paramref name="node"/> (a list's or a tree's link) is in <paramref name="type"/>.</summary>
    internal int NodeOffset(MethodRef method, TypeSig type, string node)
    {
        var links = TypeLayouts.Of(type, out _)?.Fields.Values.Where(f => KernelNameOf(f.Type) == node).ToList() ?? [];
        return links.Count == 1
            ? links[0].Offset
            : throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{type}', which '{method.Name}' links, needs exactly one field of the type for {node}; it has {links.Count}.");
    }

    private static string? KernelNameOf(TypeSig type) => type is NamedSig { Definition: { } definition }
        ? definition.Assembly.GetType(definition.Handle).CustomAttributes.FirstOrDefault(a => a.TypeName == "Nbpf.Kernel.KernelTypeAttribute")?.FixedArguments[0].Value as string
        : null;

    private IrInst Offset(IrInst pointer, int by, BinOp op)
    {
        if (by == 0)
            return pointer;
        var moved = Emit(Op.Binary, IrShape.Ptr, pointer, Const(IrShape.I64, by));
        moved.Sub = (int)op;
        return moved;
    }

    /// <summary>The object a node pointer is in, or null for a null one: the verifier allows no arithmetic on a pointer that may be null.</summary>
    private IrInst ContainerOf(IrInst node, int offset)
    {
        if (offset == 0)
            return node;

        var isNull = EmitCompare(CmpOp.Eq, node, Const(IrShape.Ptr, 0));
        var branch = Emit(Op.Branch, IrShape.Void, isNull);
        var (none, some, done) = (NewBlock(), NewBlock(), NewBlock());
        branch.Targets.Add(none);
        branch.Targets.Add(some);
        AddEdge(_cur, none);
        AddEdge(_cur, some);
        none.Sealed = some.Sealed = true;

        _cur = none;
        var nothing = Const(IrShape.Ptr, 0);
        EmitJump(done);
        _cur = some;
        var found = Offset(node, offset, BinOp.Sub);
        EmitJump(done);

        done.Sealed = true;
        _cur = done;
        var either = new IrInst(Op.Phi, IrShape.Ptr) { Id = _nextInst++, Block = done, Loc = _loc };
        either.Operands.Add(nothing);
        either.Operands.Add(found);
        done.Insts.Add(either);
        return either;
    }

    /// <summary>The id the program's own BTF gives a type, which the object writer knows (<c>bpf_obj_new</c> takes it).</summary>
    private IrInst LocalTypeId(TypeSig type)
    {
        var id = Emit(Op.LocalTypeId, IrShape.I32);
        id.Aux = type;
        return id;
    }

    /// <summary>
    /// A <c>struct btf_ptr</c> on the stack for the pointer in <paramref name="value"/>: the address, the id of its type in the running kernel's BTF, and no flags.
    /// The type is the method's generic argument at <paramref name="parameter"/>, the <c>T</c> of its <c>KPtr&lt;T&gt;</c>.
    /// </summary>
    private IrInst TypedPointer(MethodRef method, IrInst value, int parameter)
    {
        var slot = NewSlot("btf_ptr", 16, 8, null);
        var id = TypeId(method, method.Signature.Parameters[parameter] is GenericInstSig { Arguments: [GenericParamSig { IsMethod: true } generic] } ? generic.Index : parameter);
        Store(StackAddr(slot, 0), value, MemType.U64, 0);
        Store(StackAddr(slot, 8), id, MemType.U32, 0);
        Store(StackAddr(slot, 12), Const(IrShape.I32, 0), MemType.U32, 0);
        return StackAddr(slot, 0);
    }

    /// <summary>The id in the running kernel's BTF of the kernel structure that is the method's generic argument at <paramref name="argument"/>.</summary>
    private IrInst TypeId(MethodRef method, int argument)
    {
        var name = method.GenericArguments[argument] is NamedSig { Definition: { } definition }
            ? definition.Assembly.GetType(definition.Handle).CustomAttributes.FirstOrDefault(a => a.TypeName == "Nbpf.Kernel.KernelTypeAttribute")?.FixedArguments[0].Value as string
            : null;
        if (name is null)
            throw Unsupported(DiagnosticCodes.UnsupportedType, $"'{method.Name}' takes a kernel structure, of the generated types.");

        var id = Emit(Op.KernelTypeId, IrShape.I32);
        id.Aux = name;
        return id;
    }

    /// <summary>A string argument, which has to be a literal: the helper is given its bytes in read-only data.</summary>
    private IrInst Text(MethodRef method, IrInst value) =>
        value is { Op: Op.GlobalAddr, Aux: GlobalInfo { Literal: not null } }
            ? value
            : throw Unsupported(DiagnosticCodes.DisallowedCall, $"'{method.Name}' takes a string literal: the kernel reads the text from the program's read-only data.");

    /// <summary>The address of a copy of a literal in the object's writable data.</summary>
    private IrInst WritableText(MethodRef method, IrInst value)
    {
        var literal = (GlobalInfo)Text(method, value).Aux!;
        var copy = Emit(Op.GlobalAddr, IrShape.Ptr);
        copy.Aux = Object!.Literal(System.Text.Encoding.UTF8.GetString(literal.Literal!.AsSpan(0, literal.Literal!.Length - 1)), writable: true);
        return copy;
    }

    /// <summary>
    /// The arguments of a format string as an array of 8-byte values on the stack. With none it is null, given as the number 0: the same register, and not a pointer
    /// the program would be asked to check for null. A kfunc takes no null pointer (its arguments are trusted ones), so where <paramref name="neverNull"/> says so it
    /// is an array of one zero, as scx's <c>scx_bpf_bstr_preamble</c> passes.
    /// </summary>
    private IrInst Listed(IrInst[] values, bool neverNull, out int bytes)
    {
        if (values.Length == 0 && neverNull)
            values = [Const(IrShape.I64, 0)];
        bytes = values.Length * 8;
        if (values.Length == 0)
            return Const(IrShape.I64, 0);

        var slot = NewSlot("format arguments", bytes, 8, null);
        for (var i = 0; i < values.Length; i++)
            Store(StackAddr(slot, i * 8), values[i], MemType.U64, 0);
        return StackAddr(slot, 0);
    }

    /// <summary>The size of the <c>T</c> of the <c>MapValue&lt;T&gt;</c> the method returns.</summary>
    private int SizeOfResult(MethodRef method) =>
        method.Signature.ReturnType is GenericInstSig { Arguments: [GenericParamSig { IsMethod: true } generic] }
            ? SizeOfGeneric(method, generic.Index)
            : throw Unsupported(DiagnosticCodes.UnsupportedType, $"the size of what '{method.Name}' returns cannot be told.");

    /// <summary>The size of what a <c>ref</c> or <c>in</c> parameter refers to, its type being one of the method's generic parameters.</summary>
    private int SizeOfReferent(MethodRef method, int parameter)
    {
        // The registers number an instance method's arguments with "this" as 0.
        var type = method.Signature.Parameters[parameter - (method.Signature.HasThis ? 1 : 0)];
        while (type is ModifiedSig modified)
            type = modified.Unmodified;
        return type switch
        {
            ByRefSig { Element: GenericParamSig { IsMethod: true } generic } => SizeOfGeneric(method, generic.Index),
            ByRefSig { Element: var element } when TypeLayouts.Of(element, out _) is { } layout => layout.Size,
            _ => throw Unsupported(DiagnosticCodes.UnsupportedType, $"the size of parameter {parameter} of '{method.Name}' cannot be told."),
        };
    }
}

/// <summary>Marks a load of a kptr field (<c>Bpf.KptrRead</c>), whose pointer may be null.</summary>
internal sealed class KptrLoad
{
    internal static readonly KptrLoad Instance = new();
}

/// <summary>What <c>Sub</c> of a helper call says of its result.</summary>
internal static class HelperResults
{
    internal const int KernelPointer = 1;
}
