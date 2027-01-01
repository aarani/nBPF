using System.ComponentModel;
using System.Diagnostics;
using Nbpf.Tool.Guest;

namespace Nbpf.Tool.Qemu;

/// <summary>A step of the job as it turned out.</summary>
internal sealed class StepOutcome
{
    public required string Name { get; init; }

    /// <summary>What it wrote to its output and error streams, together.</summary>
    public MemoryStream Output { get; } = new();

    /// <summary>Null when the guest ended before the step did.</summary>
    public int? ExitCode { get; set; }

    public string Text => System.Text.Encoding.UTF8.GetString(Output.ToArray());
}

/// <summary>What came back from one boot.</summary>
internal sealed class MachineOutcome
{
    public string? KernelRelease { get; set; }

    public bool Done { get; set; }

    public bool TimedOut { get; set; }

    public int? QemuExitCode { get; set; }

    public string QemuErrors { get; set; } = "";

    public List<StepOutcome> Steps { get; } = [];

    public List<string> Problems { get; } = [];

    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);

    public StepOutcome Step(string name)
    {
        var step = Steps.FirstOrDefault(s => s.Name == name);
        if (step is null)
            Steps.Add(step = new StepOutcome { Name = name });
        return step;
    }

    /// <summary>Takes in one frame of the guest's.</summary>
    public void Apply(Frame frame, Action<string, byte[]>? output = null)
    {
        switch (frame.Type)
        {
            case FrameType.Hello:
                KernelRelease = frame.Text;
                break;
            case FrameType.Output:
                Step(frame.Name).Output.Write(frame.Data);
                output?.Invoke(frame.Name, frame.Data);
                break;
            case FrameType.StepEnd when frame.Data.Length == 4:
                Step(frame.Name).ExitCode = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(frame.Data);
                break;
            case FrameType.File:
                Files[frame.Name] = frame.Data;
                break;
            case FrameType.Problem:
                Problems.Add(frame.Text);
                break;
            case FrameType.Done:
                Done = true;
                break;
        }
    }
}

/// <summary>Boots a machine and collects what the guest sends until it powers off, or until its time is up.</summary>
internal static class VirtualMachine
{
    public static async Task<MachineOutcome> RunAsync(
        string qemu,
        MachineSpec machine,
        TimeSpan timeout,
        Action<string, byte[]>? output = null,
        CancellationToken cancellationToken = default)
    {
        File.WriteAllBytes(machine.Results, []);
        File.WriteAllBytes(machine.ConsoleLog, []);

        var start = new ProcessStartInfo(qemu)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in QemuCommand.Arguments(machine))
            start.ArgumentList.Add(argument);

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (Win32Exception e)
        {
            throw new ToolException($"Can't run {qemu}: {e.Message}", e);
        }

        var outcome = new MachineOutcome();
        using (process)
        {
            process.StandardInput.Close();
            var standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var standardError = process.StandardError.ReadToEndAsync(cancellationToken);

            var reader = new Protocol.Reader();
            await using var results = new FileStream(machine.Results, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[64 * 1024];

            void Drain()
            {
                int read;
                while ((read = results.Read(buffer, 0, buffer.Length)) > 0)
                    reader.Append(buffer.AsSpan(0, read));
                while (reader.TryRead(out var frame))
                    outcome.Apply(frame, output);
            }

            try
            {
                var clock = Stopwatch.StartNew();
                var exited = process.WaitForExitAsync(cancellationToken);
                // The results file is read while the machine runs, so a long run is seen to progress and a hung one shows how far it got.
                while (!exited.IsCompleted)
                {
                    Drain();
                    if (clock.Elapsed > timeout)
                    {
                        outcome.TimedOut = true;
                        break;
                    }

                    await Task.WhenAny(exited, Task.Delay(200, cancellationToken));
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            finally
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }

            await process.WaitForExitAsync(CancellationToken.None);
            Drain();
            outcome.QemuExitCode = process.ExitCode;
            outcome.QemuErrors = (await standardError + await standardOutput).Trim();
        }

        return outcome;
    }
}
