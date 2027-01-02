using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Qemu;

/// <summary>How the guest's instructions run.</summary>
internal enum Accelerator
{
    /// <summary>Linux's KVM.</summary>
    Kvm,

    /// <summary>macOS's Hypervisor framework.</summary>
    Hvf,

    /// <summary>The Windows Hypervisor Platform.</summary>
    Whpx,

    /// <summary>QEMU's emulator, on any machine and for either architecture.</summary>
    Tcg,
}

/// <summary>One machine to boot.</summary>
internal sealed record MachineSpec
{
    public required GuestArchitecture Architecture { get; init; }

    public required Accelerator Accelerator { get; init; }

    public required int MemoryMiB { get; init; }

    public required int Cpus { get; init; }

    public required string Kernel { get; init; }

    public required string Initramfs { get; init; }

    /// <summary>Where the serial console goes: the kernel's messages, and what init says.</summary>
    public required string ConsoleLog { get; init; }

    /// <summary>Where the virtio port the agent sends its results to goes.</summary>
    public required string Results { get; init; }
}

internal static class QemuCommand
{
    public static string Name(this Accelerator accelerator) => accelerator switch
    {
        Accelerator.Kvm => "KVM",
        Accelerator.Hvf => "HVF",
        Accelerator.Whpx => "WHPX",
        _ => "TCG emulation",
    };

    private static string MachineType(GuestArchitecture architecture) => architecture == GuestArchitecture.X64 ? "q35" : "virt";

    private static string AcceleratorOption(GuestArchitecture architecture, Accelerator accelerator) => accelerator switch
    {
        Accelerator.Kvm => "kvm",
        Accelerator.Hvf => "hvf",
        // On x86_64, the Windows platform's own interrupt controller is what QEMU's default does not work with on every release of it; on arm64 there is none
        // to turn off.
        Accelerator.Whpx => architecture == GuestArchitecture.X64 ? "whpx,kernel-irqchip=off" : "whpx",
        // One translation thread for each vCPU, where the host's memory model is at least as strong as the guest's; QEMU says so and ignores it where not.
        _ => "tcg,thread=multi",
    };

    private static string Cpu(GuestArchitecture architecture, Accelerator accelerator) => accelerator switch
    {
        Accelerator.Kvm or Accelerator.Hvf => "host",
        // WHPX on arm64 runs the host's processor (QEMU's docs/system/whpx.rst); on x86_64 it ignores most of the choice.
        Accelerator.Whpx => architecture == GuestArchitecture.X64 ? "max" : "host",
        // A CPU every arm64 kernel from 5.4 on boots on: "max" brings pointer authentication and other features that are very slow to emulate.
        _ => architecture == GuestArchitecture.X64 ? "max" : "cortex-a72",
    };

    /// <summary>The options that say what runs the machine, which <see cref="AcceleratorProbe"/> tries alone.</summary>
    public static IReadOnlyList<string> Processor(GuestArchitecture architecture, Accelerator accelerator) =>
    [
        "-machine", MachineType(architecture),
        "-accel", AcceleratorOption(architecture, accelerator),
        "-cpu", Cpu(architecture, accelerator),
    ];

    public static IReadOnlyList<string> Arguments(MachineSpec machine)
    {
        // no_timer_check: an x86 kernel counts the timer's interrupts over a few milliseconds at boot and panics ("IO-APIC + timer doesn't work") when too few
        // came, which happens to an emulated timer under a busy hypervisor. Kernels under KVM skip the check by themselves.
        var console = machine.Architecture == GuestArchitecture.X64 ? "ttyS0 no_timer_check" : "ttyAMA0";
        // noxsave: on some hosts (seen with AMX, on Intel's Emerald Rapids) WHPX describes the extended processor state to an x86 guest with sizes that contradict
        // each other, and a kernel from 6.18 on crashes while turning XSAVE off on finding that out. Never turned on, there is nothing to find. A test that
        // needs AVX has none there.
        var processor = machine is { Architecture: GuestArchitecture.X64, Accelerator: Accelerator.Whpx } ? " noxsave" : "";
        return
        [
            .. Processor(machine.Architecture, machine.Accelerator),
            "-m", machine.MemoryMiB.ToString(),
            "-smp", machine.Cpus.ToString(),
            "-nodefaults",
            "-display", "none",
            "-no-reboot",
            "-monitor", "none",
            "-kernel", machine.Kernel,
            "-initrd", machine.Initramfs,
            // nbpf.guest is how a test knows it runs in this machine; panic=-1 with -no-reboot turns a panic into an exit.
            "-append", $"console={console}{processor} panic=-1 rdinit=/init nbpf.guest",
            "-chardev", $"file,id=console,path={Escape(machine.ConsoleLog)}",
            "-serial", "chardev:console",
            "-device", "virtio-serial-pci",
            "-chardev", $"file,id=results,path={Escape(machine.Results)}",
            "-device", $"virtserialport,chardev=results,name={Guest.Protocol.PortName}",
        ];
    }

    /// <summary>A value inside a QEMU option: a comma is written twice.</summary>
    internal static string Escape(string value) => value.Replace(",", ",,");
}
