using System.Security.Cryptography;
using System.Text;

namespace Nbpf.Tool.Kernels;

/// <summary>
/// What shapes a published kernel: <c>eng/build-kernel.sh</c>, the config fragments and the pinned releases. A kernel is published under a tag that holds a
/// hash of these, and the tool, which is built with a copy of them, asks for that tag: so it boots the kernels built from its own sources, and a kernel is
/// rebuilt exactly when one of them changes.
/// </summary>
internal static class Recipe
{
    private static readonly Lazy<string> Embedded = new(() => Hash(
        Resources.Names("recipe/").Select(name => (name["recipe/".Length..], Resources.Bytes(name)))));

    /// <summary>The hash of the recipe this build of the tool was made with.</summary>
    public static string Current => Embedded.Value;

    /// <summary>The same for a checkout's files, whose line ends a Windows checkout may have changed.</summary>
    public static string Hash(IEnumerable<(string Path, byte[] Content)> files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (path, content) in files.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            var normalized = Encoding.UTF8.GetString(content).Replace("\r\n", "\n");
            hash.AppendData(Encoding.UTF8.GetBytes($"{path}\0{normalized.Length}\0{normalized}\0"));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }

    /// <summary>The tag a kernel is published under.</summary>
    public static string Tag(string release, GuestArchitecture architecture) => $"{release}-{architecture.Name()}-{Current}";
}
