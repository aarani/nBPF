using System.Reflection.Metadata;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

/// <summary>What the <c>[HelperStub]</c> of a method says: the helper it calls and what fills each register.</summary>
internal sealed record HelperStub(string Helper, IReadOnlyList<string> Registers);

internal static class HelperStubs
{
    private const string AttributeName = "Nbpf.Kernel.HelperStubAttribute";

    internal static HelperStub? Find(MethodRef method)
    {
        if (method.Definition is not { } definition || definition.Handle.Kind != HandleKind.MethodDefinition
            || definition.Assembly.GetMethod((MethodDefinitionHandle)definition.Handle) is not { } callee
            || callee.CustomAttributes.FirstOrDefault(a => a.TypeName == AttributeName) is not { } attribute)
            return null;

        var registers = (string)attribute.FixedArguments[1].Value!;
        return new HelperStub((string)attribute.FixedArguments[0].Value!, registers.Split(',', StringSplitOptions.RemoveEmptyEntries));
    }
}

internal sealed partial class FunctionBuilder
{
    /// <summary>A call of a helper through its stub: each register gets an argument as it is (a value, or the address a <c>ref</c> or <c>in</c> takes), or the size of what one refers to.</summary>
    private Entry? EmitHelperStub(MethodRef method, Entry[] args, HelperStub stub)
    {
        var values = args.Select(PopLike).ToArray();
        var operands = stub.Registers
            .Select(register => register[0] == 's' ? Const(IrShape.I32, SizeOfReferent(method, int.Parse(register[1..]))) : values[int.Parse(register)])
            .ToArray();

        var cls = TypeClass.Classify(method.Signature.ReturnType);
        var call = Emit(Op.CallHelper, cls.Kind == ClassKind.Void ? IrShape.Void : cls.Shape, operands);
        call.Aux = "bpf_" + stub.Helper;
        return cls.Kind == ClassKind.Void ? null : Entry.Of(call);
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
