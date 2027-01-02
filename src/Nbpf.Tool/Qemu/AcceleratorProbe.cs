using System.ComponentModel;
using System.Diagnostics;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Qemu;

/// <param name="Accelerator">What the machine will run on.</param>
/// <param name="WhyEmulated">Why it is emulated, when it is.</param>
internal sealed record Acceleration(Accelerator Accelerator, string? WhyEmulated = null);

/// <summary>
/// Which accelerator this host offers, found by trying it: QEMU is started with a machine that runs nothing and told to quit. That is what counts, whatever the
/// host says it has (a virtual machine without nested virtualization, <c>/dev/kvm</c> closed to the user, a Windows feature that is off). A QEMU whose
/// accelerator does not work exits at once and says why; one that is still running has its machine. QEMU for Windows does not read the quit from a pipe: it
/// is stopped once its monitor has greeted, which is after the accelerator was set up.
///
/// One accelerator works and is still not chosen: HVF on an Intel Mac that is itself a virtual machine. There a guest boots and runs, and after a couple of dozen
/// of them, each gone before the next, the machine that holds them stops answering altogether (seen on GitHub's macOS runners).
/// </summary>
internal static class AcceleratorProbe
{
    public static Accelerator? Native(HostSystem system) => system switch
    {
        HostSystem.Linux => Accelerator.Kvm,
        HostSystem.MacOS => Accelerator.Hvf,
        HostSystem.Windows => Accelerator.Whpx,
        _ => null,
    };

    /// <param name="requested">The accelerator named with <c>--accel</c>, or null to choose.</param>
    /// <param name="tryOne">Starts QEMU with it and returns what it said when it failed, or null when it worked.</param>
    /// <param name="inVirtualMachine">Whether macOS says it runs in a virtual machine; asked on an Intel Mac alone.</param>
    public static Acceleration Choose(
        HostSystem system,
        GuestArchitecture host,
        GuestArchitecture guest,
        Accelerator? requested,
        Func<Accelerator, string?> tryOne,
        Func<bool> inVirtualMachine)
    {
        if (requested is { } chosen)
        {
            if (chosen != Accelerator.Tcg && tryOne(chosen) is { } failure)
                throw new ToolException($"{chosen.Name()} was asked for and does not work here: {failure}");
            return new Acceleration(chosen, chosen == Accelerator.Tcg ? "--accel tcg asked for it" : null);
        }

        if (guest != host)
            return new Acceleration(Accelerator.Tcg, $"a {guest.Name()} kernel on an {host.Name()} machine can only be emulated");

        if (Native(system) is not { } native)
            return new Acceleration(Accelerator.Tcg, "this system has no accelerator QEMU knows");

        if (native == Accelerator.Hvf && host == GuestArchitecture.X64 && inVirtualMachine())
        {
            return new Acceleration(Accelerator.Tcg,
                "this Intel Mac is itself a virtual machine, where Apple's hypervisor stops the whole machine after a number of guests; --accel hvf uses it anyway");
        }

        return tryOne(native) is { } why
            ? new Acceleration(Accelerator.Tcg, $"{native.Name()} does not work here ({why}). {Advice(native)}")
            : new Acceleration(native);
    }

    private static string Advice(Accelerator accelerator) => accelerator switch
    {
        Accelerator.Kvm => "On a machine with virtualization, give your user access to /dev/kvm ('sudo usermod -aG kvm $USER', then log in again).",
        Accelerator.Whpx => "Turn on 'Windows Hypervisor Platform' in 'Turn Windows features on or off' and restart, where the machine has virtualization.",
        _ => "A virtual machine has it only where its host offers nested virtualization.",
    };

    /// <summary>Whether macOS says it runs in a virtual machine (<c>kern.hv_vmm_present</c>).</summary>
    public static bool MacOSInVirtualMachine()
    {
        var start = new ProcessStartInfo("/usr/sbin/sysctl", ["-n", "kern.hv_vmm_present"]) { RedirectStandardOutput = true, RedirectStandardError = true };
        try
        {
            using var process = Process.Start(start)!;
            var said = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return said.Trim() == "1";
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>How long an accelerator is given to fail. A failure is immediate; this allows for a busy machine.</summary>
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    /// <summary>What the probe makes of how QEMU ended, or did not.</summary>
    /// <param name="exitCode">Its exit code, or null when it was still running after the wait.</param>
    /// <returns>
    /// Null when the accelerator works, else the last two lines QEMU said: the last is its summary, which for WHPX is "No space left on device" whatever
    /// happened, and the one before it says what did.
    /// </returns>
    internal static string? Judge(int? exitCode, string errors)
    {
        if (exitCode is null or 0)
            return null;
        var said = errors.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).TakeLast(2).ToList();
        return said.Count > 0 ? string.Join("; ", said) : $"exit code {exitCode}";
    }

    /// <summary>Runs the probe: null when QEMU started a machine with the accelerator, else the end of what it said.</summary>
    public static string? Try(string qemu, GuestArchitecture architecture, Accelerator accelerator)
    {
        var start = new ProcessStartInfo(qemu)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in (string[])[.. QemuCommand.Processor(architecture, accelerator), "-nodefaults", "-display", "none", "-S", "-monitor", "stdio"])
            start.ArgumentList.Add(argument);

        try
        {
            using var process = Process.Start(start)!;
            var greeted = new TaskCompletionSource();
            process.OutputDataReceived += (_, line) =>
            {
                // "QEMU 9.2.0 monitor - type 'help' for more information"
                if (line.Data?.Contains(" monitor ", StringComparison.Ordinal) == true)
                    greeted.TrySetResult();
            };
            process.BeginOutputReadLine();
            var error = process.StandardError.ReadToEndAsync();
            try
            {
                process.StandardInput.Write("quit\n");
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // It has exited, having refused the machine.
            }

            var exited = process.WaitForExitAsync();
            // Where the quit is read, the exit follows the greeting at once.
            if (Task.WaitAny([exited, greeted.Task], Wait) == 1)
                exited.Wait(TimeSpan.FromSeconds(1));
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                return Judge(null, "");
            }

            return Judge(process.ExitCode, error.Result);
        }
        catch (Win32Exception e)
        {
            throw new ToolException($"Can't run {qemu}: {e.Message}", e);
        }
    }
}
