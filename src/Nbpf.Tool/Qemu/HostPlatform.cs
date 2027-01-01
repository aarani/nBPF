namespace Nbpf.Tool.Qemu;

/// <summary>The host's operating system, as far as QEMU cares.</summary>
internal enum HostSystem
{
    Linux,
    MacOS,
    Windows,
}

internal static class HostSystems
{
    public static HostSystem Current =>
        OperatingSystem.IsWindows() ? HostSystem.Windows : OperatingSystem.IsMacOS() ? HostSystem.MacOS : HostSystem.Linux;
}
