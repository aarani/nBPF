using System.Reflection.Emit;

namespace Nbpf.Compiler.Frontend;

internal static class IlNames
{
    /// <summary>
    /// An opcode's family name with the short and numbered forms folded in: <c>ldloc.s</c> and
    /// <c>ldloc.2</c> are both <c>ldloc</c>, <c>blt.un.s</c> is <c>blt.un</c>, <c>ldc.i4.5</c> is
    /// <c>ldc.i4</c>. The number, when the name carries one, comes back in <paramref name="implicitValue"/>.
    /// </summary>
    internal static string Stem(OpCode op, out int? implicitValue)
    {
        var name = op.Name!;
        implicitValue = null;
        if (name.StartsWith("ldc.i4.", StringComparison.Ordinal) && name != "ldc.i4.s")
        {
            implicitValue = name == "ldc.i4.m1" ? -1 : int.Parse(name[7..], System.Globalization.CultureInfo.InvariantCulture);
            return "ldc.i4";
        }

        if (name.EndsWith(".s", StringComparison.Ordinal))
            return name[..^2];
        if (name.Length > 2 && name[^2] == '.' && char.IsDigit(name[^1])
            && (name.StartsWith("ldarg", StringComparison.Ordinal) || name.StartsWith("ldloc", StringComparison.Ordinal) || name.StartsWith("stloc", StringComparison.Ordinal)))
        {
            implicitValue = name[^1] - '0';
            return name[..^2];
        }

        return name;
    }
}
