using Nbpf.Tool.Kernels;
using Nbpf.Tool.Qemu;
using Nbpf.Tool.Run;

namespace Nbpf.Tool;

/// <summary>The command line of <c>dotnet nbpf</c>.</summary>
internal static class CommandLine
{
    public const string Usage = """
        usage: dotnet nbpf <command> [options]

        Boots Linux kernels in QEMU and runs eBPF programs on them, from Linux, macOS and Windows. QEMU is the one thing to install.

        commands:
          test [<project | solution | directory | test.dll>...]
              Build (the current directory by default), verify every program compiled from C# on each kernel, and run the test projects
              on it. A test assembly that is already built is run as it is. Reports for each kernel; the exit code is 1 if any failed.
          verify <file.bpf.o>...
              Load the objects into each kernel, so that its verifier reads them. A refusal is an error at the C# line, naming the
              kernel. This is what NbpfVerify runs where the host has no Linux kernel. NBPF_COMPILER names the Nbpf.Compiler.dll
              that wrote the objects, whose verify command loads them.
          kernels [--fetch]
              List the supported kernels; with --fetch, download the ones chosen (and the guest's image) for use without a network.

        which kernels:
          --kernels all           every supported series for what is run: the loader from 5.4, programs compiled from C# from 5.15
                                  (the default of test)
          --kernels target        the project's target alone, NbpfTargetKernel (the default of verify)
          --kernels 5.15,6.12     the series or releases named
          --arch x86_64|arm64     the kernel's architecture (the host's by default; another is emulated and slow)
          --target-kernel <x.y>   the target, when not read from a project

        what runs:
          --configuration <name>  the build configuration (Release)
          --filter <expression>   which tests, as dotnet test takes it
          --no-verify             tests only
          --no-tests              the verify step only
          --env <NAME=VALUE>      an environment variable in the guest
          --include <path>        a file or directory of the host the guest has too, at the same path
          --module <file.ko>      a kernel module to load in the guest
          --ima-policy <line>     a line of IMA policy written in the guest

        the machine:
          --memory <MiB>          its memory (2048)
          --cpus <n>              its processors (the host's, up to 8)
          --accel kvm|hvf|whpx|tcg  the accelerator (the host's where it works, else TCG emulation)
          --timeout <minutes>     for each kernel (10, and 45 when emulated)
          --qemu <path>           the qemu-system-* binary or its directory (or NBPF_QEMU)

        kernels and results:
          --results <dir>         keep each kernel's console log, step output and test reports there
          --offline               fetch nothing: everything must be cached
          --registry <repository> where kernels are published (ghcr.io/aarani/nbpf-kernels, or NBPF_KERNEL_REGISTRY)
          --kernel-dir <dir>      take kernels from eng/build-kernel.sh's output instead (or NBPF_KERNEL_DIR)
          --guest-registry <repository>  where the guest's image is published (ghcr.io/aarani/nbpf-guest, or NBPF_GUEST_REGISTRY)
          --guest-root <tar>      boot this root file system instead (or NBPF_GUEST_ROOT): eng/guest-image.cs -- root writes one
          --plan                  say what would be booted and run, and stop
          --verbose               print the guest's output as it comes

        Downloads are cached for the user (NBPF_CACHE).
        """;

    /// <returns>The command and its options.</returns>
    public static (string Command, RunOptions Options) Parse(string[] args)
    {
        if (args.Length == 0)
            throw new UsageException("no command");
        var command = args[0];
        var options = new RunOptions();
        for (var i = 1; i < args.Length; i++)
        {
            var argument = args[i];
            if (!argument.StartsWith('-'))
            {
                options.Inputs.Add(argument);
                continue;
            }

            // Both --name value and --name=value.
            string? inline = null;
            if (argument.StartsWith("--", StringComparison.Ordinal) && argument.IndexOf('=') is var equals and > 0)
                (argument, inline) = (argument[..equals], argument[(equals + 1)..]);

            string Value() => inline ?? (i + 1 < args.Length ? args[++i] : throw new UsageException($"{argument} needs a value"));

            bool Flag() => inline is null ? true : throw new UsageException($"{argument} takes no value");

            switch (argument)
            {
                case "--kernels" or "--kernel":
                    var named = Value();
                    options.Kernels = options.Kernels is null ? named : options.Kernels + "," + named;
                    break;
                case "--arch":
                    options.Architecture = GuestArchitectures.TryParse(Value(), out var architecture)
                        ? architecture
                        : throw new UsageException("--arch is x86_64 or arm64");
                    break;
                case "--target-kernel":
                    options.TargetKernel = Version.TryParse(Value(), out var target)
                        ? target
                        : throw new UsageException("--target-kernel needs a kernel version such as 5.15");
                    break;
                case "--configuration" or "-c":
                    options.Configuration = Value();
                    break;
                case "--filter":
                    options.Filter = Value();
                    break;
                case "--no-verify":
                    options.Verify = !Flag();
                    break;
                case "--no-tests":
                    options.Tests = !Flag();
                    break;
                case "--env":
                    var pair = Value();
                    var split = pair.IndexOf('=');
                    if (split <= 0)
                        throw new UsageException("--env needs NAME=VALUE");
                    options.Environment.Add((pair[..split], pair[(split + 1)..]));
                    break;
                case "--include":
                    options.Includes.Add(Value());
                    break;
                case "--module":
                    options.Modules.Add(Value());
                    break;
                case "--ima-policy":
                    options.ImaPolicy.Add(Value());
                    break;
                case "--memory":
                    options.MemoryMiB = Number(argument, Value(), 256);
                    break;
                case "--cpus":
                    options.Cpus = Number(argument, Value(), 1);
                    break;
                case "--timeout":
                    options.Timeout = TimeSpan.FromMinutes(Number(argument, Value(), 1));
                    break;
                case "--accel":
                    options.Accelerator = Value().ToLowerInvariant() switch
                    {
                        "auto" => null,
                        "kvm" => Accelerator.Kvm,
                        "hvf" => Accelerator.Hvf,
                        "whpx" => Accelerator.Whpx,
                        "tcg" => Accelerator.Tcg,
                        _ => throw new UsageException("--accel is auto, kvm, hvf, whpx or tcg"),
                    };
                    break;
                case "--qemu":
                    options.Qemu = Value();
                    break;
                case "--results":
                    options.ResultsDirectory = Value();
                    break;
                case "--offline":
                    options.Offline = Flag();
                    break;
                case "--registry":
                    options.Registry = Value();
                    break;
                case "--guest-registry":
                    options.GuestRegistry = Value();
                    break;
                case "--guest-root":
                    options.GuestRoot = Value();
                    break;
                case "--kernel-dir":
                    options.KernelDirectory = Value();
                    break;
                case "--plan":
                    options.Plan = Flag();
                    break;
                case "--verbose" or "-v":
                    options.Verbose = Flag();
                    break;
                case "--fetch" when command == "kernels":
                    options.Inputs.Add("--fetch");
                    break;
                default:
                    throw new UsageException($"unknown option '{argument}'");
            }
        }

        return (command, options);
    }

    private static int Number(string option, string text, int least) =>
        int.TryParse(text, out var number) && number >= least ? number : throw new UsageException($"{option} needs a number of at least {least}");
}

/// <summary>A command line that is not understood.</summary>
internal sealed class UsageException(string message) : Exception(message);
