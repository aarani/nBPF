using System.Reflection;
using System.Reflection.Emit;

namespace Nbpf.Compiler.IL;

/// <summary>
/// Opcode lookup by encoding. The table is built from the runtime's own
/// <see cref="OpCodes"/>, so there is no hand-typed copy of the ECMA-335 opcode list to
/// get wrong.
/// </summary>
internal static class OpCodeTable
{
    private static readonly Dictionary<short, OpCode> ByValue = Build();

    private static Dictionary<short, OpCode> Build()
    {
        var table = new Dictionary<short, OpCode>();
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is OpCode op)
                table[op.Value] = op;
        }

        return table;
    }

    /// <summary>Looks up the opcode that starts with <paramref name="first"/> (and <paramref name="second"/> after 0xFE).</summary>
    internal static bool TryGet(byte first, byte second, out OpCode op) =>
        ByValue.TryGetValue(first == 0xFE ? (short)(0xFE00 | second) : first, out op);
}
