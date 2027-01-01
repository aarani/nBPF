using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Nbpf.Tool.Guest;

/// <summary>
/// The half of the tool that runs in the guest (<c>dotnet dotnet-nbpf.dll guest job.json</c>, started by <c>init.sh</c>): it brings up loopback, loads the job's
/// modules, runs its steps, sends their output, exit codes and result files to the host and powers the machine off.
/// </summary>
[SupportedOSPlatform("linux")]
internal static partial class GuestAgent
{

    public static int Run(string jobPath)
    {
        var job = Job.FromBytes(File.ReadAllBytes(jobPath));
        using var port = OpenPort();
        var gate = new Lock();

        void Send(FrameType type, string name, ReadOnlySpan<byte> data)
        {
            var frame = Protocol.Encode(type, name, data);
            lock (gate)
                port.Write(frame);
        }

        void Problem(string message) => Send(FrameType.Problem, "", Encoding.UTF8.GetBytes(message));

        try
        {
            Send(FrameType.Hello, "kernel", Encoding.UTF8.GetBytes(File.ReadAllText("/proc/sys/kernel/osrelease").Trim()));
            Directory.CreateDirectory(Job.Results);
            BringUpLoopback(Problem);
            foreach (var module in job.Modules)
                LoadModule(module, Problem);
            WriteImaPolicy(job.ImaPolicy, Problem);

            foreach (var step in job.Steps)
            {
                var status = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(status, RunStep(job, step, bytes => Send(FrameType.Output, step.Name, bytes)));
                Send(FrameType.StepEnd, step.Name, status);
            }

            foreach (var file in Directory.EnumerateFiles(Job.Results, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                Send(FrameType.File, Path.GetRelativePath(Job.Results, file), File.ReadAllBytes(file));
        }
        catch (Exception e)
        {
            Problem(e.ToString());
        }

        Send(FrameType.Done, "", []);
        port.Dispose();
        Sync();
        const int PowerOff = 0x4321FEDC;
        _ = Reboot(PowerOff);
        return 0;
    }

    private static int RunStep(Job job, JobStep step, Action<byte[]> output)
    {
        var start = new ProcessStartInfo(step.Command[0])
        {
            WorkingDirectory = Directory.Exists(step.WorkingDirectory) ? step.WorkingDirectory : "/",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (var argument in step.Command.Skip(1))
            start.ArgumentList.Add(argument);
        foreach (var (name, value) in job.Environment)
            start.Environment[name] = value;

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new InvalidOperationException("no process");
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            output(Encoding.UTF8.GetBytes($"{step.Command[0]}: {e.Message}\n"));
            return 127;
        }

        using (process)
        {
            process.StandardInput.Close();
            var streams = Task.WhenAll(Copy(process.StandardOutput.BaseStream, output), Copy(process.StandardError.BaseStream, output));
            process.WaitForExit();
            // A process the step left running keeps the streams open; the step is over.
            streams.Wait(TimeSpan.FromSeconds(10));
            return process.ExitCode;
        }
    }

    /// <summary>Forwards whole lines, so the lines of the two streams do not split each other.</summary>
    private static async Task Copy(Stream source, Action<byte[]> output)
    {
        var buffer = new byte[64 * 1024];
        var pending = new MemoryStream();
        int read;
        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            var end = buffer.AsSpan(0, read).LastIndexOf((byte)'\n');
            if (end >= 0)
            {
                pending.Write(buffer, 0, end + 1);
                output(pending.ToArray());
                pending.SetLength(0);
                pending.Write(buffer, end + 1, read - end - 1);
            }
            else
            {
                pending.Write(buffer, 0, read);
                if (pending.Length > buffer.Length)
                {
                    output(pending.ToArray());
                    pending.SetLength(0);
                }
            }
        }

        if (pending.Length > 0)
            output(pending.ToArray());
    }

    private static FileStream OpenPort()
    {
        // The port shows up when the virtio console driver has probed, which may be a moment after init starts. Without udev, its name is in sysfs.
        var until = Stopwatch.StartNew();
        while (true)
        {
            if (Directory.Exists("/sys/class/virtio-ports"))
            {
                foreach (var port in Directory.EnumerateDirectories("/sys/class/virtio-ports"))
                {
                    var name = Path.Combine(port, "name");
                    if (File.Exists(name) && File.ReadAllText(name).Trim() == Protocol.PortName)
                        return new FileStream("/dev/" + Path.GetFileName(port), FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);
                }
            }

            if (until.Elapsed > TimeSpan.FromSeconds(60))
                throw new ToolException($"The guest has no virtio port named {Protocol.PortName} (CONFIG_VIRTIO_CONSOLE).");
            Thread.Sleep(50);
        }
    }

    private static void BringUpLoopback(Action<string> problem)
    {
        // struct ifreq: the interface's name in 16 bytes, then a union of which the flags are a short.
        const int AfInet = 2, SockDgram = 2;
        const nuint GetFlags = 0x8913, SetFlags = 0x8914;
        const short Up = 1;
        var request = new byte[40];
        "lo"u8.CopyTo(request);

        var socket = Socket(AfInet, SockDgram, 0);
        if (socket < 0)
        {
            problem($"loopback: socket: errno {Marshal.GetLastPInvokeError()}");
            return;
        }

        if (Ioctl(socket, GetFlags, request) == 0)
        {
            var flags = BinaryPrimitives.ReadInt16LittleEndian(request.AsSpan(16));
            BinaryPrimitives.WriteInt16LittleEndian(request.AsSpan(16), (short)(flags | Up));
            if (Ioctl(socket, SetFlags, request) != 0)
                problem($"loopback: SIOCSIFFLAGS: errno {Marshal.GetLastPInvokeError()}");
        }
        else
        {
            problem($"loopback: SIOCGIFFLAGS: errno {Marshal.GetLastPInvokeError()}");
        }

        _ = Close(socket);
    }

    private static void LoadModule(string path, Action<string> problem)
    {
        long number = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? 273 : 313; // finit_module
        using var module = File.OpenRead(path);
        if (Syscall(number, (int)module.SafeFileHandle.DangerousGetHandle(), "", 0) != 0)
            problem($"loading the module {Path.GetFileName(path)}: errno {Marshal.GetLastPInvokeError()}");
    }

    private static void WriteImaPolicy(List<string> lines, Action<string> problem)
    {
        const string Policy = "/sys/kernel/security/ima/policy";
        if (lines.Count == 0 || !File.Exists(Policy))
            return;
        try
        {
            using var policy = new FileStream(Policy, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);
            policy.Write(Encoding.UTF8.GetBytes(string.Concat(lines.Select(l => l + "\n"))));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problem($"writing the IMA policy: {e.Message}");
        }
    }

    [LibraryImport("libc", EntryPoint = "socket", SetLastError = true)]
    private static partial int Socket(int domain, int type, int protocol);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    private static partial int Ioctl(int fd, nuint request, [In, Out] byte[] argument);

    [LibraryImport("libc", EntryPoint = "close")]
    private static partial int Close(int fd);

    [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial long Syscall(long number, int fd, string parameters, int flags);

    [LibraryImport("libc", EntryPoint = "sync")]
    private static partial void Sync();

    [LibraryImport("libc", EntryPoint = "reboot", SetLastError = true)]
    private static partial int Reboot(int command);
}
