using System.Runtime.InteropServices;

namespace Nbpf.Tool.Kernels;

/// <summary>The architecture of the kernel that is booted, which need not be the host's.</summary>
internal enum GuestArchitecture
{
    X64,
    Arm64,
}

internal static class GuestArchitectures
{
    /// <summary>The name in kernel file names, published tags and messages.</summary>
    public static string Name(this GuestArchitecture architecture) => architecture == GuestArchitecture.X64 ? "x86_64" : "arm64";

    /// <summary>The name in a container image's platform list.</summary>
    public static string ImagePlatform(this GuestArchitecture architecture) => architecture == GuestArchitecture.X64 ? "amd64" : "arm64";

    public static bool TryParse(string text, out GuestArchitecture architecture)
    {
        switch (text.ToLowerInvariant())
        {
            case "x86_64" or "x64" or "amd64":
                architecture = GuestArchitecture.X64;
                return true;
            case "arm64" or "aarch64":
                architecture = GuestArchitecture.Arm64;
                return true;
            default:
                architecture = default;
                return false;
        }
    }

    /// <summary>The host's own, which is what runs at full speed.</summary>
    public static GuestArchitecture Host => RuntimeInformation.OSArchitecture switch
    {
        Architecture.X64 => GuestArchitecture.X64,
        Architecture.Arm64 => GuestArchitecture.Arm64,
        var other => throw new ToolException($"There are no kernels for this machine's architecture ({other}). Name one with --arch x86_64 or --arch arm64; it will be emulated."),
    };

    /// <summary>The file name <c>eng/build-kernel.sh</c> gives a kernel image, which is what <c>--kernel-dir</c> looks for.</summary>
    public static string ImageFileName(this GuestArchitecture architecture, string release) =>
        (architecture == GuestArchitecture.X64 ? "bzImage-" : "Image-") + release + "-nbpf";
}
