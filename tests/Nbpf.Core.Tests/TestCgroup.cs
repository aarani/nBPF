using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// A throwaway cgroup v2 child of the test process's own cgroup, for the cgroup attach
/// tests. A socket belongs to the cgroup of the process that created it, for life, so
/// <see cref="Inside{T}"/> moves this process into the test cgroup just long enough to
/// create one, then moves it back. Sockets created anywhere else are the control group.
/// </summary>
/// <remarks>
/// Moving the process moves every thread, so two tests doing it at once would create
/// sockets in each other's cgroups. Every test class that uses this belongs to the
/// <see cref="Collection"/> xunit collection, which runs its tests one at a time.
/// Programs attached to a test cgroup should still act only on what their own test does:
/// tests of other collections may create sockets while the process is inside.
/// </remarks>
internal sealed class TestCgroup : IDisposable
{
    /// <summary>The xunit collection of the tests that move the process between cgroups.</summary>
    internal const string Collection = "Moves the test process between cgroups";

    /// <summary>Where cgroup v2 is mounted, or null if it isn't (or this isn't Linux).</summary>
    internal static string? Root
    {
        get
        {
            if (!OperatingSystem.IsLinux() || !File.Exists("/proc/self/mounts"))
                return null;
            foreach (var line in File.ReadLines("/proc/self/mounts"))
            {
                var fields = line.Split(' ');
                if (fields.Length > 2 && fields[2] == "cgroup2")
                    return fields[1];
            }
            return null;
        }
    }

    /// <summary>The test cgroup's directory.</summary>
    public string Path { get; }

    private readonly string _home;

    private TestCgroup(string path, string home)
    {
        Path = path;
        _home = home;
    }

    public static TestCgroup Create()
    {
        string root = Root ?? throw new InvalidOperationException("cgroup v2 is not mounted.");

        // /proc/self/cgroup on a v2-only system is the single line "0::<path>", the path
        // relative to the mount (and to this process's cgroup namespace).
        string relative = File.ReadAllLines("/proc/self/cgroup")
            .Single(l => l.StartsWith("0::", StringComparison.Ordinal))["0::".Length..]
            .TrimStart('/');
        string home = System.IO.Path.Combine(root, relative);

        string path = System.IO.Path.Combine(home, $"nbpf-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new TestCgroup(path, home);
    }

    /// <summary>Runs <paramref name="create"/> with this process in the test cgroup, so
    /// that the sockets it creates belong to it.</summary>
    public T Inside<T>(Func<T> create)
    {
        MoveThisProcessTo(Path);
        try
        {
            return create();
        }
        finally
        {
            MoveThisProcessTo(_home);
        }
    }

    /// <summary>Removes the cgroup. The process is back home by now; sockets still
    /// pointing at the cgroup don't stop the removal.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path);
        }
        catch (IOException)
        {
            // Best effort: a leftover empty cgroup is harmless to later runs.
        }
    }

    private static void MoveThisProcessTo(string cgroup)
        => File.WriteAllText(System.IO.Path.Combine(cgroup, "cgroup.procs"), Environment.ProcessId.ToString());
}

/// <summary>
/// The tests that put the process in a cgroup run alone. <see cref="TestCgroup.Inside"/> writes the process's id to <c>cgroup.procs</c>, which moves every thread of it, so a test
/// running at the same time in another collection (an XDP test sending UDP over loopback, one reading <c>/proc/sys</c>) would be inside the cgroup too, under its hooks: its datagrams
/// redirected or dropped, its sysctl reads counted. That showed as a receive that timed out and a hook count of 2 where 1 was expected, in a different test of a different run each time.
/// </summary>
[CollectionDefinition(TestCgroup.Collection, DisableParallelization = true)]
public sealed class TestCgroupCollection;
