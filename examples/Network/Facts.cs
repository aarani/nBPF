using Nbpf.Core.Native;
using Nbpf.Testing;
using Xunit;

namespace NetworkTests;

// A test that makes a network of its own: skipped, with the reason, without root or one of the commands it runs. `dotnet nbpf test` has all of them.
public class NetworkFactAttribute : FactAttribute
{
    public NetworkFactAttribute(params string[] commands) => Skip = Reason(commands);

    protected static string? Reason(string[] commands)
    {
        if (!OperatingSystem.IsLinux() || !Environment.IsPrivilegedProcess)
            return "needs Linux and root";
        var path = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':');
        var missing = commands.Append("ip").FirstOrDefault(c => !path.Any(d => File.Exists(Path.Combine(d, c))));
        return missing is null ? null : $"needs {missing}";
    }
}

// One that loads a program too, which needs a kernel programs compiled from C# run on.
public sealed class AttachFactAttribute : NetworkFactAttribute
{
    public AttachFactAttribute(params string[] commands) : base(commands) => Skip ??= Requirements.All(
        Requirements.ProgramType(BpfProgType.Xdp),
        Requirements.KernelVersion("5.15"));
}
