using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>Delegates that stand for functions the kernel calls back (<c>[BpfCallback]</c>).</summary>
internal static class Callbacks
{
    private const string AttributeName = "Nbpf.Kernel.BpfCallbackAttribute";

    /// <summary>For a <c>newobj</c> of such a delegate, the register its first parameter arrives in; null for any other instruction.</summary>
    internal static int? FirstRegister(Instruction? newobj)
    {
        if (newobj is not { OpCode.Name: "newobj", Operand: MethodRef constructor })
            return null;
        var type = constructor.DeclaringType is GenericInstSig generic ? generic.Generic : constructor.DeclaringType as NamedSig;
        if (type?.Definition is not { } definition)
            return null;
        var attribute = definition.Assembly.GetType(definition.Handle).CustomAttributes.FirstOrDefault(a => a.TypeName == AttributeName);
        return attribute is null ? null : (int)attribute.FixedArguments[0].Value!;
    }
}
