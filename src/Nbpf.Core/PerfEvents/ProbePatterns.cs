using System.Globalization;

namespace Nbpf.Core;

/// <summary>The function patterns of the multi attachments, as libbpf reads them: <c>*</c> matches any run of characters and <c>?</c> any one.</summary>
internal static class ProbePatterns
{
    internal static bool IsPattern(string text) => text.AsSpan().IndexOfAny('*', '?') >= 0;

    internal static bool Matches(ReadOnlySpan<char> pattern, ReadOnlySpan<char> name)
    {
        // The last '*' seen, and how much of the name it has been given: on a mismatch it takes one character more.
        int p = 0, n = 0, star = -1, taken = 0;
        while (n < name.Length)
        {
            if (p < pattern.Length && pattern[p] == '*')
            {
                star = p++;
                taken = n;
            }
            else if (p < pattern.Length && (pattern[p] == '?' || pattern[p] == name[n]))
            {
                p++;
                n++;
            }
            else if (star >= 0)
            {
                p = star + 1;
                n = ++taken;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*')
            p++;
        return p == pattern.Length;
    }

    /// <summary>
    /// The kernel functions that can be traced and match <paramref name="pattern"/>, found as libbpf's
    /// <c>bpf_program__attach_kprobe_multi_opts</c> finds them: in tracefs's <c>available_filter_functions_addrs</c> where the kernel has it
    /// (Linux 6.5), and otherwise among the symbols of <c>/proc/kallsyms</c> whose names <c>available_filter_functions</c> lists.
    /// </summary>
    /// <exception cref="ArgumentException">None does.</exception>
    internal static KernelFunctionMatches KernelFunctions(string pattern)
    {
        foreach (var directory in new[] { "/sys/kernel/tracing", "/sys/kernel/debug/tracing" })
        {
            var withAddresses = Path.Combine(directory, "available_filter_functions_addrs");
            if (File.Exists(withAddresses))
                return FromAddressList(pattern, File.ReadLines(withAddresses));
            var names = Path.Combine(directory, "available_filter_functions");
            if (File.Exists(names))
                return FromKallsyms(pattern, File.ReadLines(names), File.ReadLines("/proc/kallsyms"));
        }

        return FromKallsyms(pattern, traceable: null, File.ReadLines("/proc/kallsyms"));
    }

    /// <summary>The matches among the lines of <c>available_filter_functions_addrs</c>, each "address name" or "address name [module]".</summary>
    internal static KernelFunctionMatches FromAddressList(string pattern, IEnumerable<string> lines)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        var addresses = new SortedSet<ulong>();
        foreach (var line in lines)
        {
            var parts = line.Split(Blank, 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !ulong.TryParse(parts[0], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var address))
                throw new InvalidDataException($"tracefs's available_filter_functions_addrs has a line that is no address and name: '{line}'.");
            if (!Matches(pattern, parts[1]))
                continue;
            names.Add(parts[1]);
            addresses.Add(address);
        }

        return Matched(pattern, names, addresses);
    }

    /// <summary>
    /// The matches among the symbols of <c>/proc/kallsyms</c> ("address type name" or "address type name [module]") that
    /// <paramref name="traceable"/>, the lines of <c>available_filter_functions</c> ("name" or "name [module]"), names too. Without tracefs
    /// (<paramref name="traceable"/> is null) they are every text symbol that matches, by name alone: nothing then says which of them ftrace
    /// knows, and the kernel refuses an address it does not.
    /// </summary>
    internal static KernelFunctionMatches FromKallsyms(string pattern, IEnumerable<string>? traceable, IEnumerable<string> kallsyms)
    {
        SortedSet<string>? listed = null;
        if (traceable is not null)
        {
            listed = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var line in traceable)
            {
                var name = line.IndexOf(' ') is var space and >= 0 ? line[..space] : line;
                if (Matches(pattern, name))
                    listed.Add(name);
            }
        }

        var names = new SortedSet<string>(StringComparer.Ordinal);
        var addresses = new SortedSet<ulong>();
        foreach (var line in kallsyms)
        {
            var parts = line.Split(Blank, 4, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !Matches(pattern, parts[2]))
                continue;
            if (listed is null)
            {
                if (parts[1] is "t" or "T" or "w" or "W")
                    names.Add(parts[2]);
                continue;
            }

            // Some kernels built with clang's LTO list a function without the .llvm.<hash> suffix that its symbol has.
            if (!listed.Contains(parts[2])
                && !(parts[2].IndexOf(".llvm.", StringComparison.Ordinal) is var suffix and > 0 && listed.Contains(parts[2][..suffix])))
                continue;
            if (ulong.TryParse(parts[0], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var address))
                addresses.Add(address);
        }

        return Matched(pattern, listed ?? names, addresses);
    }

    private static readonly char[] Blank = [' ', '\t'];

    /// <summary>
    /// The addresses are given only where they are all known: /proc/kallsyms shows zeros to who may not see kernel addresses (kptr_restrict),
    /// and the names then have to do.
    /// </summary>
    private static KernelFunctionMatches Matched(string pattern, SortedSet<string> names, SortedSet<ulong> addresses) =>
        names.Count == 0 ? throw new ArgumentException($"No kernel function that can be traced matches '{pattern}'.", nameof(pattern))
        : addresses.Count == 0 || addresses.Contains(0) ? new KernelFunctionMatches([.. names], null)
        : new KernelFunctionMatches([.. names], [.. addresses]);
}

/// <summary>What a pattern matched among the kernel's functions.</summary>
/// <param name="Names">Their names, sorted, each once.</param>
/// <param name="Addresses">
/// The address of every function with one of those names (two static functions may share one), which is what a kprobe_multi link is given: the
/// kernel does not find every name ftrace lists again by name. Null where the addresses cannot be known; the names are given then.
/// </param>
internal sealed record KernelFunctionMatches(IReadOnlyList<string> Names, IReadOnlyList<ulong>? Addresses);
