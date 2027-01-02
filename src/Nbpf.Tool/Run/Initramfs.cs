using System.IO.Compression;
using Nbpf.Tool.Images;

namespace Nbpf.Tool.Run;

/// <summary>
/// The initramfs of one boot: the guest image's archive followed by one of the job and what it runs. The kernel unpacks concatenated archives one after another,
/// so the image's is written once and reused.
/// </summary>
internal static class Initramfs
{
    public static void Write(string path, string guestImage, GuestPlan plan)
    {
        using var output = new FileStream(path, FileMode.Create, FileAccess.Write);
        using (var image = File.OpenRead(guestImage))
            image.CopyTo(output);

        using var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true);
        using var cpio = new CpioWriter(gzip);
        WritePayload(cpio, plan);
    }

    internal static void WritePayload(CpioWriter cpio, GuestPlan plan)
    {
        var written = new HashSet<string>(StringComparer.Ordinal);

        void Parents(string name)
        {
            for (var slash = name.IndexOf('/'); slash > 0; slash = name.IndexOf('/', slash + 1))
            {
                var directory = name[..slash];
                if (written.Add(directory))
                    cpio.Directory(directory);
            }
        }

        void AddFile(string name, string host)
        {
            // A link to what is not there, which a checkout may hold, is nothing to send.
            if (new FileInfo(host) is { LinkTarget: not null } link && link.ResolveLinkTarget(returnFinalTarget: true) is not { Exists: true })
                return;
            if (!written.Add(name))
                return;
            Parents(name);
            using var content = new FileStream(host, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            cpio.File(name, content, content.Length, ModeOf(host));
        }

        cpio.File("init", System.Text.Encoding.UTF8.GetBytes(Resources.Text("init.sh")), 0b111_101_101);
        written.Add("init");
        // The kernel gives init its console from here; devtmpfs is mounted over it by init.
        written.Add("dev");
        cpio.Directory("dev");
        cpio.CharacterDevice("dev/console", 5, 1);

        // A container's runtime writes this when it starts one, so no layer of the image has it; without it "localhost" is no one.
        Parents("etc/hosts");
        cpio.File("etc/hosts", "127.0.0.1 localhost\n::1 localhost ip6-localhost\n"u8);
        written.Add("etc/hosts");

        var job = plan.Job.ToBytes();
        Parents("nbpf/job.json");
        cpio.File("nbpf/job.json", job);
        written.Add("nbpf/job.json");

        foreach (var (guest, host) in plan.Files)
        {
            if (File.Exists(host))
            {
                AddFile(guest, host);
                continue;
            }

            if (!Directory.Exists(host))
                throw new ToolException($"There is no '{host}'.");
            foreach (var file in Files(host))
                AddFile(guest + "/" + Path.GetRelativePath(host, file).Replace('\\', '/'), file);
        }
    }

    /// <summary>Every file under a directory, but not a repository's own database.</summary>
    private static IEnumerable<string> Files(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory).Order(StringComparer.Ordinal))
            yield return file;
        foreach (var child in Directory.EnumerateDirectories(directory).Order(StringComparer.Ordinal))
        {
            if (Path.GetFileName(child) == ".git")
                continue;
            foreach (var file in Files(child))
                yield return file;
        }
    }

    private static int ModeOf(string host) =>
        !OperatingSystem.IsWindows() && (File.GetUnixFileMode(host) & UnixFileMode.UserExecute) != 0 ? 0b111_101_101 : 0b110_100_100;
}
