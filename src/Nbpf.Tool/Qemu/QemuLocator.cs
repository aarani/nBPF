using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Qemu;

/// <summary>Finds the <c>qemu-system-*</c> the user installed.</summary>
/// <param name="System">The host's operating system.</param>
/// <param name="Host">The host's architecture.</param>
internal sealed record QemuLocator(
    HostSystem System,
    GuestArchitecture Host,
    Func<string, string?> Environment,
    Func<string, bool> FileExists)
{
    public static QemuLocator Current => new(HostSystems.Current, GuestArchitectures.Host, global::System.Environment.GetEnvironmentVariable, File.Exists);

    public static string BinaryName(GuestArchitecture architecture) => architecture == GuestArchitecture.X64 ? "qemu-system-x86_64" : "qemu-system-aarch64";

    /// <param name="chosen"><c>--qemu</c> or <c>NBPF_QEMU</c>: the binary, or the directory that holds it.</param>
    public string Find(GuestArchitecture architecture, string? chosen = null)
    {
        var name = BinaryName(architecture) + (System == HostSystem.Windows ? ".exe" : "");
        if (chosen is { Length: > 0 } || (chosen = Environment("NBPF_QEMU")) is { Length: > 0 })
        {
            // A directory holds the binaries of both architectures; a file is the one to use.
            var inDirectory = Path.Combine(chosen, name);
            if (FileExists(inDirectory))
                return inDirectory;
            return FileExists(chosen) ? chosen : throw new ToolException($"There is no QEMU at '{chosen}'.");
        }

        return Candidates(architecture, name).FirstOrDefault(FileExists) ?? throw new ToolException(Missing(architecture));
    }

    private IEnumerable<string> Candidates(GuestArchitecture architecture, string name)
    {
        var separator = System == HostSystem.Windows ? ';' : ':';
        foreach (var directory in (Environment("PATH") ?? "").Split(separator, StringSplitOptions.RemoveEmptyEntries))
            yield return Path.Combine(directory.Trim('"'), name);

        switch (System)
        {
            case HostSystem.Windows:
                foreach (var variable in (string[])["ProgramFiles", "ProgramW6432", "LOCALAPPDATA"])
                {
                    if (Environment(variable) is { Length: > 0 } root)
                        yield return Path.Combine(root, "qemu", name);
                }

                break;
            case HostSystem.MacOS:
                yield return "/opt/homebrew/bin/" + name; // Homebrew on Apple silicon
                yield return "/usr/local/bin/" + name; // Homebrew on Intel
                yield return "/opt/local/bin/" + name; // MacPorts
                break;
            default:
                // RHEL and its rebuilds ship QEMU as qemu-kvm, outside PATH, for the host's own architecture.
                if (architecture == Host)
                    yield return "/usr/libexec/qemu-kvm";
                break;
        }
    }

    public string Missing(GuestArchitecture architecture)
    {
        var how = System switch
        {
            HostSystem.Windows => "Install it with 'winget install SoftwareFreedomConservancy.QEMU', or from https://qemu.weilnetz.de/w64/.",
            HostSystem.MacOS => Host == GuestArchitecture.Arm64
                ? "Install it with 'brew install qemu' (https://brew.sh)."
                : "Install it with 'sudo port install qemu' (https://www.macports.org). Homebrew builds no bottles for Intel Macs any more, so 'brew install qemu' "
                    + "compiles it, which takes a long while.",
            _ => architecture == GuestArchitecture.X64
                ? "Install it with 'sudo apt install qemu-system-x86' (Debian, Ubuntu), 'sudo dnf install qemu-kvm' (Fedora, RHEL) or your distribution's package."
                : "Install it with 'sudo apt install qemu-system-arm' (Debian, Ubuntu), 'sudo dnf install qemu-system-aarch64' (Fedora) or your distribution's package.",
        };
        return $"{BinaryName(architecture)} was not found. {how} Or say where it is with --qemu or NBPF_QEMU.";
    }
}
