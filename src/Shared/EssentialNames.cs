namespace Nbpf.Shared;

/// <summary>Names with a CO-RE flavour suffix (<c>task_struct___old</c>): a program's own declaration of a kernel name.</summary>
internal static class EssentialNames
{
    /// <summary>
    /// The name without its flavour suffix, as libbpf's <c>bpf_core_essential_name_len</c> cuts it: before the last "___" that has something other
    /// than an underscore on each side.
    /// </summary>
    internal static string Of(string name)
    {
        for (var i = name.Length - 5; i >= 0; i--)
            if (name[i] != '_' && name[i + 1] == '_' && name[i + 2] == '_' && name[i + 3] == '_' && name[i + 4] != '_')
                return name.Substring(0, i + 1);
        return name;
    }
}
