using System.Reflection.Emit;

namespace Nbpf.Compiler.IL;

/// <summary>
/// The C# compiler turns a method group (<c>Bpf.Loop(n, Step, ref state)</c>) into a delegate that it keeps in a static field of a nested class, made the first
/// time: <c>ldsfld; dup; brtrue; pop; ldnull; ldftn; newobj; dup; stsfld</c>. A BPF program has neither the field nor the branch, so the cache is taken out,
/// each of its instructions made a <c>nop</c>, and what is left is <c>ldnull; ldftn; newobj</c>: the function, named.
/// </summary>
internal static class DelegateCaches
{
    internal static List<Instruction> Remove(List<Instruction> instructions)
    {
        for (var i = 0; i + 8 < instructions.Count; i++)
        {
            if (!IsCache(instructions, i))
                continue;

            foreach (var at in new[] { i, i + 1, i + 2, i + 3, i + 7, i + 8 })
                instructions[at] = new Instruction(instructions[at].Offset, instructions[at].Size, OpCodes.Nop, null, 0);
        }

        return instructions;
    }

    private static bool IsCache(List<Instruction> code, int i) =>
        code[i].OpCode == OpCodes.Ldsfld && code[i].Operand is FieldRef cache && cache.DeclaringType.ToString()!.Contains("<>O", StringComparison.Ordinal)
        && code[i + 1].OpCode == OpCodes.Dup
        && (code[i + 2].OpCode == OpCodes.Brtrue_S || code[i + 2].OpCode == OpCodes.Brtrue)
        && code[i + 3].OpCode == OpCodes.Pop
        && code[i + 4].OpCode == OpCodes.Ldnull
        && code[i + 5].OpCode == OpCodes.Ldftn
        && code[i + 6].OpCode == OpCodes.Newobj
        && code[i + 7].OpCode == OpCodes.Dup
        && code[i + 8].OpCode == OpCodes.Stsfld;
}
