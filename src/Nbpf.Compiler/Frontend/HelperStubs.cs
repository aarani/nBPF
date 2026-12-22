using System.Reflection.Metadata;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

/// <summary>What the <c>[HelperStub]</c> of a method says: the helper it calls and what fills each register.</summary>
internal sealed record HelperStub(string Helper, IReadOnlyList<string> Registers, bool Kfunc = false);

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
        return new HelperStub((string)attribute.FixedArguments[0].Value!, registers.Split(',', StringSplitOptions.RemoveEmptyEntries), attribute.TypeName == KfuncAttributeName);
    }
}

internal sealed partial class FunctionBuilder
{
    /// <summary>A call of a helper through its stub: each register gets an argument as it is (a value, or the address a <c>ref</c> or <c>in</c> takes), or the size of what one refers to.</summary>
    private Entry? EmitHelperStub(MethodRef method, Entry[] args, HelperStub stub)
    {
        var values = args.Select(PopLike).ToArray();
        // The bytes of the array of the arguments from "v" on, which "z" is the size of.
        var listed = 0;
        var operands = stub.Registers
            .Select(register => register[0] switch
            {
                '#' => Const(IrShape.I64, long.Parse(register[1..])),
                's' => Const(IrShape.I32, SizeOfReferent(method, int.Parse(register[1..]))),
                'b' => TypedPointer(method, values[int.Parse(register[1..])], int.Parse(register[1..])),
                'i' => TypeId(method, int.Parse(register[1..])),
                't' => Text(method, values[int.Parse(register[1..])]),
                'n' => Const(IrShape.I32, Text(method, values[int.Parse(register[1..])]).Aux is GlobalInfo { Literal: { } bytes } ? bytes.Length : 0),
                'v' => Listed(values[int.Parse(register[1..])..], out listed),
                'z' => Const(IrShape.I32, listed),
                _ => values[int.Parse(register)],
            })
            .ToArray();

        var cls = TypeClass.Classify(method.Signature.ReturnType);
        var call = Emit(stub.Kfunc ? Op.CallKfunc : Op.CallHelper, cls.Kind == ClassKind.Void ? IrShape.Void : cls.Shape, operands);
        call.Aux = stub.Kfunc ? new KfuncCall(stub.Helper, cls.IsMapValue) : "bpf_" + stub.Helper;
        // An "s" register is the size of what a ref or in parameter refers to, and that parameter's own register is the memory of that size.
        call.Buffers = stub.Registers
            .Where(register => register[0] == 's')
            .Select(register => (Operand: stub.Registers.ToList().IndexOf(register[1..]), Size: operands[stub.Registers.ToList().IndexOf(register)].Imm))
            .Where(buffer => buffer.Operand >= 0)
            .Select(buffer => (buffer.Operand, (int)buffer.Size))
            .ToList();
        return cls.Kind == ClassKind.Void ? null : Entry.Of(call);
    }

    /// <summary>
    /// A <c>struct btf_ptr</c> on the stack for the pointer in <paramref name="value"/>: the address, the id of its type in the running kernel's BTF, and no flags.
    /// The type is the method's generic argument at <paramref name="parameter"/>, the <c>T</c> of its <c>KPtr&lt;T&gt;</c>.
    /// </summary>
    private IrInst TypedPointer(MethodRef method, IrInst value, int parameter)
    {
        var slot = NewSlot("btf_ptr", 16, 8, false, null);
        var id = TypeId(method, parameter);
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

    /// <summary>
    /// The arguments of a format string as an array of 8-byte values on the stack. With none it is null, given as the number 0: the same register, and not a pointer
    /// the program would be asked to check for null.
    /// </summary>
    private IrInst Listed(IrInst[] values, out int bytes)
    {
        bytes = values.Length * 8;
        if (values.Length == 0)
            return Const(IrShape.I64, 0);

        var slot = NewSlot("format arguments", bytes, 8, false, null);
        for (var i = 0; i < values.Length; i++)
            Store(StackAddr(slot, i * 8), values[i], MemType.U64, 0);
        return StackAddr(slot, 0);
    }

    /// <summary>The size of what a <c>ref</c> or <c>in</c> parameter refers to, its type being one of the method's generic parameters.</summary>
    private int SizeOfReferent(MethodRef method, int parameter)
    {
        var type = method.Signature.Parameters[parameter];
        while (type is ModifiedSig modified)
            type = modified.Unmodified;
        return type is ByRefSig { Element: GenericParamSig { IsMethod: true } generic }
            ? SizeOfGeneric(method, generic.Index)
            : throw Unsupported(DiagnosticCodes.UnsupportedType, $"the size of parameter {parameter} of '{method.Name}' cannot be told.");
    }
}
