using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// The file a uprobe or USDT probe names, found as libbpf finds it (<c>resolve_full_path</c>): a name with a slash in it is a path; a bare name is
/// searched for, a shared library's (<c>libc.so.6</c>) where libraries are and any other where programs are. The current directory is not searched.
/// </summary>
internal static class ProbeBinary
{
    /// <summary>The absolute path of <paramref name="binary"/>. The kernel resolves a relative one against its own idea of the current directory.</summary>
    /// <exception cref="FileNotFoundException">A bare name that no directory searched has a usable file of.</exception>
    internal static string Resolve(string binary) => Resolve(binary, Environment.GetEnvironmentVariable, Libc.CanAccess);

    /// <summary>The same with the environment and the file system of a test.</summary>
    internal static string Resolve(string binary, Func<string, string?> environment, Func<string, int, bool> accessible)
    {
        if (binary.Contains('/'))
            return Path.GetFullPath(binary);

        var library = binary.EndsWith(".so", StringComparison.Ordinal) || binary.Contains(".so.", StringComparison.Ordinal);
        string?[] lists = library
            ? [environment("LD_LIBRARY_PATH"), "/usr/lib64:/usr/lib", ArchitectureLibraries, "/lib64:/lib"]
            : [environment("PATH"), "/usr/bin:/usr/sbin"];
        var mode = library ? Libc.R_OK : Libc.R_OK | Libc.X_OK;

        var directories = lists.SelectMany(list => (list ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries)).ToList();
        foreach (var directory in directories)
        {
            var candidate = $"{directory}/{binary}";
            if (accessible(candidate, mode))
                return Path.GetFullPath(candidate);
        }

        throw new FileNotFoundException(
            $"There is no {(library ? "library" : "executable program")} '{binary}' in {string.Join(", ", directories)}. " +
            $"A name without a slash is searched for and not looked up in the current directory: write './{binary}' for a file there.", binary);
    }

    /// <summary>Where Debian and its kin keep this architecture's libraries, as libbpf has it; null for one it has no directory for.</summary>
    private static string? ArchitectureLibraries => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => "/lib/x86_64-linux-gnu",
        Architecture.X86 => "/lib/i386-linux-gnu",
        Architecture.Arm64 => "/lib/aarch64-linux-gnu",
        Architecture.Arm => "/lib/arm-linux-gnueabihf",
        Architecture.S390x => "/lib/s390x-linux-gnu",
        Architecture.Ppc64le => "/lib/powerpc64le-linux-gnu",
        Architecture.RiscV64 => "/lib/riscv64-linux-gnu",
        _ => null,
    };
}
