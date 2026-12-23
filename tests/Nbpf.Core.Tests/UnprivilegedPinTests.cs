using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The split-privilege model (DESIGN §9): what a process without any capability can do with what a privileged one pinned. The child drops to the user
/// "nobody" and opens the pins. Before Linux 5.19 <c>kernel.unprivileged_bpf_disabled</c> refuses it every bpf(2) command, opening included; from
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
