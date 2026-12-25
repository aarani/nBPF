using System.Text;

namespace Nbpf.Core;

internal static class ObjectInfo
{
    /// <summary>A NUL-padded name field of the kernel's.</summary>
    internal static string Name(ReadOnlySpan<byte> field)
    {
        int nul = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(nul < 0 ? field : field[..nul]);
    }
}
