using System.Diagnostics;

namespace NetworkTests;

// A network of its own for one test: a veth pair whose other end is in a new network namespace, so that what is sent there arrives on `Here` as from another
// machine. Firewall rules go into the namespace, so nothing of this machine's own firewall is touched.
public sealed class Link : IDisposable
{
    public const string HereAddress = "10.203.0.1";
    public const string ThereAddress = "10.203.0.2";

    private static int s_links;

    private readonly string _namespace;

    public Link()
    {
        // Names no other test of this or another run has. An interface's name has at most 15 characters.
        var id = $"{Environment.ProcessId % 100000}-{Interlocked.Increment(ref s_links)}";
        _namespace = $"nbpf-{id}";
        Here = $"nbpf{id}";
        Run("ip", "netns", "add", _namespace);
        try
        {
            Run("ip", "link", "add", Here, "type", "veth", "peer", "name", "uplink", "netns", _namespace);
            Run("ip", "addr", "add", HereAddress + "/24", "dev", Here);
            Run("ip", "link", "set", Here, "up");
            There("ip", "addr", "add", ThereAddress + "/24", "dev", "uplink");
            There("ip", "link", "set", "uplink", "up");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Here { get; }

    // Runs a command inside the namespace.
    public string There(params string[] command) => Run(["ip", "netns", "exec", _namespace, .. command]);

    // Whether one ping gets its answer.
    public bool Answers(Func<string[], string> from, string address)
    {
        try
        {
            from(["ping", "-c", "1", "-W", "2", address]);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    // Deleting the namespace takes the pair with it, but only some time later: the end here is deleted first, which is at once.
    public void Dispose()
    {
        if (Directory.Exists($"/sys/class/net/{Here}"))
            Run("ip", "link", "del", Here);
        Run("ip", "netns", "del", _namespace);
    }

    // Runs a command and returns what it wrote; a command that fails is an error that says what it said.
    public static string Run(params string[] command)
    {
        var start = new ProcessStartInfo(command[0]) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in command.Skip(1))
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"{string.Join(' ', command)}: status {process.ExitCode}: {output}{errors.Result}");
    }
}
