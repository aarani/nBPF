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

    /// <summary>The kernel functions that can be traced and match <paramref name="pattern"/>.</summary>
    /// <exception cref="ArgumentException">None does.</exception>
    internal static IReadOnlyList<string> KernelFunctions(string pattern)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in TraceableFunctions())
            if (Matches(pattern, name))
                found.Add(name);
        return found.Count > 0
            ? [.. found]
            : throw new ArgumentException($"No kernel function that can be traced matches '{pattern}'.", nameof(pattern));
    }

    /// <summary>ftrace's list, which is what can be probed; without tracefs, every text symbol in /proc/kallsyms.</summary>
    private static IEnumerable<string> TraceableFunctions()
    {
        foreach (var path in new[] { "/sys/kernel/tracing/available_filter_functions", "/sys/kernel/debug/tracing/available_filter_functions" })
        {
            if (!File.Exists(path))
                continue;
            // "name" or "name [module]".
            return File.ReadLines(path).Select(line => line.IndexOf(' ') is var space and >= 0 ? line[..space] : line);
        }

        // "address type name [module]"
        return File.ReadLines("/proc/kallsyms")
            .Select(line => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length >= 3 && parts[1] is "t" or "T" or "w" or "W")
            .Select(parts => parts[2]);
    }
}
