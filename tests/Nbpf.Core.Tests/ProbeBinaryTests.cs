using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>Where a uprobe or USDT probe's binary is looked for: libbpf's <c>resolve_full_path</c>. No kernel is needed.</summary>
public class ProbeBinaryTests
{
    private static string Resolve(string binary, string[] there, string? libraryPath = null, string? path = null, List<int>? modes = null) =>
        ProbeBinary.Resolve(
            binary,
            name => name == "LD_LIBRARY_PATH" ? libraryPath : name == "PATH" ? path : null,
            (candidate, mode) =>
            {
                modes?.Add(mode);
                return there.Contains(candidate);
            });

    [Theory]
    [InlineData("./app")]
    [InlineData("bin/app")]
    [InlineData("/usr/lib/libc.so.6")]
    public void A_name_with_a_slash_is_a_path(string binary) => Assert.Equal(Path.GetFullPath(binary), Resolve(binary, []));

    [Theory]
    [InlineData("libc.so.6")]
    [InlineData("libthing.so")]
    public void A_shared_library_is_found_in_the_library_directories_in_order(string library)
    {
        string[] all = [$"/opt/lib/{library}", $"/usr/lib64/{library}", $"/usr/lib/{library}", $"/lib64/{library}", $"/lib/{library}"];

        for (var i = 0; i < all.Length; i++)
            Assert.Equal(all[i], Resolve(library, all[i..], libraryPath: "/nothing::/opt/lib", path: "/opt/bin"));

        // A program's directories are not a library's.
        Assert.Throws<FileNotFoundException>(() => Resolve(library, [$"/opt/bin/{library}", $"/usr/bin/{library}"], path: "/opt/bin"));
    }

    [Fact]
    public void A_shared_library_is_found_in_the_architectures_directory()
    {
        var directory = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "/lib/x86_64-linux-gnu",
            Architecture.Arm64 => "/lib/aarch64-linux-gnu",
            _ => null,
        };
        if (directory is null)
            return;

        Assert.Equal($"{directory}/libc.so.6", Resolve("libc.so.6", [$"{directory}/libc.so.6", "/lib/libc.so.6"]));
    }

    [Fact]
    public void A_program_is_found_in_PATH_and_then_in_usr_and_must_be_executable()
    {
        var modes = new List<int>();

        Assert.Equal("/opt/bin/app", Resolve("app", ["/opt/bin/app", "/usr/bin/app"], libraryPath: "/opt/lib", path: "/opt/bin", modes: modes));
        Assert.Equal("/usr/sbin/app", Resolve("app", ["/usr/sbin/app", "/opt/lib/app"], libraryPath: "/opt/lib", path: "/opt/bin"));
        Assert.All(modes, mode => Assert.Equal(Libc.R_OK | Libc.X_OK, mode));
    }

    [Fact]
    public void The_current_directory_is_not_searched()
    {
        var here = Path.GetFullPath("app");

        var missing = Assert.Throws<FileNotFoundException>(() => Resolve("app", [here, "app", "/app"], path: "::/opt/bin"));

        Assert.Contains("'./app'", missing.Message);
        Assert.Contains("/opt/bin, /usr/bin, /usr/sbin", missing.Message);
    }

    [LinuxFact]
    public void The_machines_libc_and_shell_are_found()
    {
        var libc = ProbeBinary.Resolve("libc.so.6");
        Assert.True(Path.IsPathRooted(libc) && File.Exists(libc), libc);

        var shell = ProbeBinary.Resolve("sh");
        Assert.True(Path.IsPathRooted(shell) && File.Exists(shell), shell);

        Assert.Throws<FileNotFoundException>(() => ProbeBinary.Resolve("nbpf-no-such-program"));
    }
}
