using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The split-privilege model (docs/attach/pinning-and-privileges.md): what a process without any capability can do with what a privileged one pinned, or passed to it as descriptors
/// over a Unix socket. The child drops to the user "nobody" and opens them. Before Linux 5.19 <c>kernel.unprivileged_bpf_disabled</c> refuses it every bpf(2) command, opening included; from
/// 5.19 it refuses only creating maps and loading programs, and the pin's file mode decides. No CI kernel before 5.19 boots with the sysctl set, so
/// in the QEMU guest the test sets it for a second child and clears it again.
/// </summary>
[SupportedOSPlatform("linux")]
public partial class UnprivilegedPinTests
{
    private const int EPERM = 1, EACCES = 13;

    private const string Sysctl = "/proc/sys/kernel/unprivileged_bpf_disabled";

    private const UnixFileMode Everyone = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite |
                                          UnixFileMode.OtherRead | UnixFileMode.OtherWrite;

    private const UnixFileMode Searchable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupExecute |
                                            UnixFileMode.OtherExecute;

    [KernelFeatureFact(MapType = BpfMapType.Array, ProgType = BpfProgType.Xdp, Pinning = true)]
    public void A_process_without_privileges_opens_what_the_pins_let_it()
    {
        // A bpffs of the test's own, where "nobody" can reach: the one at /sys/fs/bpf is often mode 0700.
        var mount = Directory.CreateTempSubdirectory("nbpf-bpffs-").FullName;
        File.SetUnixFileMode(mount, Searchable);
        Assert.True(Mount("bpf", mount, "bpf", 0, IntPtr.Zero) == 0, $"mounting bpffs failed with errno {Marshal.GetLastPInvokeError()}");
        try
        {
            Check(mount);
        }
        finally
        {
            Assert.True(Unmount(mount) == 0, $"unmounting failed with errno {Marshal.GetLastPInvokeError()}");
            Directory.Delete(mount);
        }
    }

    private static void Check(string mount)
    {
        string Pin(string name) => Path.Combine(mount, name);

        using var map = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1);
        map[0] = 42;
        map.Pin(Pin("shared"));
        map.Pin(Pin("private")); // mode 0600, as every pin is made
        using var program = BpfProgram.Load(BpfProgType.Xdp, [Asm.MovImm(Reg.R0, 2), Asm.Exit()]);
        program.Pin(Pin("program"));
        File.SetUnixFileMode(Pin("shared"), Everyone);
        File.SetUnixFileMode(Pin("program"), Everyone);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Pin("private")));

        Dictionary<string, string> Child() => TestChildProcess.Run(TestChildProcess.OpenUnprivileged, Pin("shared"), Pin("private"), Pin("program"));
        var seen = Child();

        var refusesAll = Environment.OSVersion.Version < new Version(5, 19);
        if (refusesAll && File.ReadAllText(Sysctl).Trim() != "0")
        {
            AssertRefused(seen);
            Assert.Equal(42UL, map[0]);
            return;
        }

        Assert.Equal("42", seen["read"]);
        Assert.Equal("written", seen["write"]);
        Assert.Equal(43UL, map[0]);
        Assert.StartsWith($"errno {EACCES}:", seen["private"]);
        Assert.Equal("Xdp", seen["program"]);

        // The same again with the sysctl set, where it refuses everything and where changing it disturbs nothing: the QEMU guest, whose tests are
        // all root's. 2 and not 1, which stays until the kernel boots again.
        if (!refusesAll || !InQemuGuest)
            return;
        File.WriteAllText(Sysctl, "2");
        try
        {
            AssertRefused(Child());
        }
        finally
        {
            File.WriteAllText(Sysctl, "0");
        }

        Assert.Equal(43UL, map[0]);
    }

    [KernelFeatureFact(MapType = BpfMapType.Queue)]
    public async Task A_process_without_privileges_uses_the_maps_it_is_passed()
    {
        var socketPath = Path.Combine(Directory.CreateTempSubdirectory("nbpf-fds-").FullName, "s");
        try
        {
            using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            listener.Bind(new UnixDomainSocketEndPoint(socketPath));
            listener.Listen(1);
            var refusesAll = Environment.OSVersion.Version < new Version(5, 19);
            var refused = refusesAll && File.ReadAllText(Sysctl).Trim() != "0";

            var (maps, seen) = await Pass(listener, socketPath);
            try
            {
                if (refused)
                    AssertRefusedDescriptors(seen);
                else
                    CheckUsed(maps, seen);
            }
            finally
            {
                maps.Dispose();
            }

            // Again with the sysctl set, as the pin test does.
            if (!refusesAll || refused || !InQemuGuest)
                return;
            File.WriteAllText(Sysctl, "2");
            try
            {
                var (again, seenRefused) = await Pass(listener, socketPath);
                again.Dispose();
                AssertRefusedDescriptors(seenRefused);
            }
            finally
            {
                File.WriteAllText(Sysctl, "0");
            }
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(socketPath)!, recursive: true);
        }
    }

    /// <summary>The maps a child is passed, as the parent keeps them to look at afterwards.</summary>
    private sealed class PassedMaps : IDisposable
    {
        internal readonly BpfMap<uint, ulong> Hash = BpfMap<uint, ulong>.Create(BpfMapType.Hash, maxEntries: 16, name: "t_passed");
        internal readonly BpfMapHandle PerCpu = BpfSyscall.CreateMap(BpfMapType.PerCpuArray, 4, 8, 2);
        internal readonly BpfMapHandle Queue = BpfSyscall.CreateMap(BpfMapType.Queue, 0, 8, 4);
        // Read-only as it is made: the descriptor refuses writes wherever it goes.
        internal readonly BpfMapHandle ReadOnly = BpfSyscall.CreateMap(BpfMapType.Array, 4, 8, 1, (uint)BpfMapAccess.ReadOnly);
        internal readonly BpfRingBuf<ulong>? Ring;

        internal PassedMaps()
        {
            Hash[1] = 41;
            Hash[3] = 3;
            using (var percpu = BpfPerCpuMap<uint, ulong>.Open(PerCpu))
                percpu.UpdateAll(0, 7);
            using (var queue = BpfSequenceMap<ulong>.Open(Queue))
                queue.Push(100);
            if (!KernelFeatures.Running.HasMapType(BpfMapType.RingBuf))
                return;
            Ring = BpfRingBuf<ulong>.Create((uint)Environment.SystemPageSize, "t_passed_ring");
            var (low, high) = Asm.LoadMapFd(Reg.R1, Ring.Handle.Fd);
            using var emit = BpfProgram.Load(BpfProgType.SocketFilter,
                [Asm.StoreDwordImm(Reg.R10, -8, 55), low, high, Asm.MovReg(Reg.R2, Reg.R10), Asm.AddImm(Reg.R2, -8), Asm.MovImm(Reg.R3, 8),
                 Asm.MovImm(Reg.R4, 0), Asm.CallHelper(Asm.HelperRingbufOutput), Asm.MovImm(Reg.R0, 0), Asm.Exit()]);
            emit.TestRun(new byte[64], repeat: 3);
        }

        internal SafeHandle[] Descriptors => Ring is null
            ? [Hash.Handle, PerCpu, Queue, ReadOnly]
            : [Hash.Handle, PerCpu, Queue, ReadOnly, Ring.Handle];

        public void Dispose()
        {
            Hash.Dispose();
            PerCpu.Dispose();
            Queue.Dispose();
            ReadOnly.Dispose();
            Ring?.Dispose();
        }
    }

    /// <summary>Starts a child, sends it two sets of maps (the first it uses as root, the second without privileges) and returns the second and what it saw.</summary>
    private static async Task<(PassedMaps Maps, Dictionary<string, string> Seen)> Pass(Socket listener, string socketPath)
    {
        using var warmup = new PassedMaps();
        var maps = new PassedMaps();
        var descriptors = maps.Descriptors;
        var run = Task.Run(() => TestChildProcess.Run(TestChildProcess.OpenPassed, socketPath, descriptors.Length.ToString()));
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var accept = listener.AcceptAsync(timeout.Token).AsTask();
        if (await Task.WhenAny(accept, run) == run)
            await run; // the child ended without connecting: say what it said
        using var connection = await accept;
        connection.Blocking = true;
        PassedDescriptors.Send(connection, [.. warmup.Descriptors, .. descriptors]);
        return (maps, await run);
    }

    private static void CheckUsed(PassedMaps maps, Dictionary<string, string> seen)
    {
        Assert.Equal(KernelFeatures.Running.HasMapBatchOperations ? "-9" : "-22", seen["probe"]);
        Assert.Equal("Hash t_passed 4 8 16", seen["object"]);
        Assert.Equal("41 True 4 4 1", seen["hash"]); // 1, 2, 4 and 5 after 3 is gone; then 4 is
        Assert.Equal(42UL, maps.Hash[2]);
        Assert.Equal([1u, 2u, 5u], maps.Hash.Enumerate().Select(p => p.Key).Order());

        Assert.Equal("7 2", seen["percpu"]);
        using (var percpu = BpfPerCpuMap<uint, ulong>.Open(maps.PerCpu))
            Assert.All(percpu[1], value => Assert.Equal(8UL, value));

        Assert.Equal("100", seen["queue"]);
        using (var queue = BpfSequenceMap<ulong>.Open(maps.Queue))
        {
            Assert.True(queue.TryPop(out var value));
            Assert.Equal(101UL, value);
        }

        Assert.Equal("0 1", seen["readonly-read"]);
        Assert.StartsWith($"errno {EPERM}:", seen["readonly-write"]);
        Assert.Contains("read-only", seen["readonly-write"]);
        if (maps.Ring is not null)
            Assert.Equal("55 55 55", seen["ring"]);
    }

    private static void AssertRefusedDescriptors(Dictionary<string, string> seen)
    {
        foreach (var (name, result) in seen.Where(s => s.Key != "probe"))
        {
            Assert.True(result.StartsWith($"errno {EPERM}:", StringComparison.Ordinal), $"{name}: {result}");
            Assert.Contains("unprivileged_bpf_disabled", result);
        }
    }

    /// <summary>Every attempt of the child was refused with EPERM, and the message names the sysctl.</summary>
    private static void AssertRefused(Dictionary<string, string> seen)
    {
        foreach (var attempt in new[] { "read", "write", "private", "program" })
        {
            Assert.StartsWith($"errno {EPERM}:", seen[attempt]);
            Assert.Contains("unprivileged_bpf_disabled", seen[attempt]);
        }
    }

    /// <summary>eng/qemu-test.sh boots its guest with the checkout's path on the kernel command line.</summary>
    private static bool InQemuGuest => File.ReadAllText("/proc/cmdline").Contains("NBPF_ROOT=", StringComparison.Ordinal);

    [LibraryImport("libc", EntryPoint = "mount", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Mount(string source, string target, string type, nuint flags, IntPtr data);

    [LibraryImport("libc", EntryPoint = "umount", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Unmount(string target);
}
