using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

/// <summary>Network interface names and indexes, through libc's if_nametoindex and
/// if_indextoname. XDP and tc attach both check the interface before the kernel sees it,
/// so that an EINVAL from a link attempt can only mean the kernel lacks the link type.</summary>
internal static class NetworkInterfaces
{
    /// <summary>The index of the named interface.</summary>
    internal static int IndexOf(string interfaceName)
    {
        ArgumentException.ThrowIfNullOrEmpty(interfaceName);
        uint index = Libc.if_nametoindex(interfaceName);
        if (index == 0)
            throw new ArgumentException($"There is no network interface named '{interfaceName}'.",
                nameof(interfaceName));
        return (int)index;
    }

    /// <summary>The name of interface <paramref name="interfaceIndex"/>, which must exist.</summary>
    internal static unsafe string NameOf(int interfaceIndex)
    {
        if (interfaceIndex <= 0)
            throw new ArgumentOutOfRangeException(nameof(interfaceIndex), interfaceIndex,
                "Interface indexes start at 1.");

        byte* name = stackalloc byte[Libc.IF_NAMESIZE];
        if (Libc.if_indextoname((uint)interfaceIndex, name) is null)
            throw new ArgumentException($"There is no network interface with index {interfaceIndex}.",
                nameof(interfaceIndex));
        return Marshal.PtrToStringUTF8((nint)name) ?? "";
    }
}
