using System.Reflection;

namespace Nbpf.Tool;

/// <summary>The files built into the tool.</summary>
internal static class Resources
{
    private static readonly Assembly Own = typeof(Resources).Assembly;

    public static IEnumerable<string> Names(string prefix) => Own.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal));

    public static byte[] Bytes(string name)
    {
        using var stream = Own.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"This build of the tool has no resource '{name}'.");
        var content = new MemoryStream();
        stream.CopyTo(content);
        return content.ToArray();
    }

    /// <summary>A text file, with the line ends it has in the repository: a Windows checkout may have turned them into CR LF.</summary>
    public static string Text(string name) => System.Text.Encoding.UTF8.GetString(Bytes(name)).Replace("\r\n", "\n");
}
