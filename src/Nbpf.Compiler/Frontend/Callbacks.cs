using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>Delegates that stand for functions the kernel calls back (<c>[BpfCallback]</c>).</summary>
internal static class Callbacks
{
    private const string AttributeName = "Nbpf.Kernel.BpfCallbackAttribute";

    /// <summary>
    /// For a <c>newobj</c> of such a delegate, the register its first parameter arrives in, and where its parameters point at a node inside an object, the node's
    /// kernel name and the object's type; null for any other instruction.
    /// </summary>
    internal static (int FirstRegister, string? Node, TypeSig? Object)? Of(Instruction? newobj)
    {
        if (newobj is not { OpCode.Name: "newobj", Operand: MethodRef constructor })
            return null;
        var instance = constructor.DeclaringType as GenericInstSig;
        var type = instance is not null ? instance.Generic : constructor.DeclaringType as NamedSig;
        if (type?.Definition is not { } definition)
            return null;
        var attribute = definition.Assembly.GetType(definition.Handle).CustomAttributes.FirstOrDefault(a => a.TypeName == AttributeName);
        if (attribute is null)
            return null;
        var node = attribute.NamedArguments.FirstOrDefault(n => n.Name == "Node").Value as string;
        return ((int)attribute.FixedArguments[0].Value!, node, node is null ? null : instance!.Arguments[0]);
    }
}
