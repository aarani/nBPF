using Nbpf.Tool.Kernels;
using Nbpf.Tool.Qemu;

namespace Nbpf.Tool.Tests;

public class QemuTests
{
    private static MachineSpec Machine(GuestArchitecture architecture, Accelerator accelerator) => new()
    {
        Architecture = architecture,
        Accelerator = accelerator,
        MemoryMiB = 2048,
        Cpus = 4,
        Kernel = "kernel",
        Initramfs = "initramfs",
        ConsoleLog = "con,sole",
        Results = "results",
    };

    private static string Line(MachineSpec machine) => string.Join(' ', QemuCommand.Arguments(machine));

    [Fact]
    public void An_x86_64_machine_boots_the_initramfs_and_reports_over_a_virtio_port()
    {
        var line = Line(Machine(GuestArchitecture.X64, Accelerator.Kvm));

        Assert.StartsWith("-machine q35 -accel kvm -cpu host -m 2048 -smp 4 -nodefaults", line);
        Assert.Contains("-kernel kernel -initrd initramfs -append console=ttyS0 no_timer_check panic=-1 rdinit=/init nbpf.guest", line);
        Assert.Contains("-chardev file,id=console,path=con,,sole -serial chardev:console", line);
        Assert.Contains("virtserialport,chardev=results,name=nbpf.results", line);
        Assert.Contains("-no-reboot", line);
    }

    [Theory]
    [InlineData(nameof(GuestArchitecture.Arm64), nameof(Accelerator.Hvf), "-machine virt -accel hvf -cpu host")]
    [InlineData(nameof(GuestArchitecture.Arm64), nameof(Accelerator.Tcg), "-machine virt -accel tcg,thread=multi -cpu cortex-a72")]
    [InlineData(nameof(GuestArchitecture.X64), nameof(Accelerator.Tcg), "-machine q35 -accel tcg,thread=multi -cpu max")]
    [InlineData(nameof(GuestArchitecture.X64), nameof(Accelerator.Whpx), "-machine q35 -accel whpx,kernel-irqchip=off -cpu max")]
    [InlineData(nameof(GuestArchitecture.Arm64), nameof(Accelerator.Whpx), "-machine virt -accel whpx -cpu host")]
    public void Each_accelerator_gets_its_processor(string architecture, string accelerator, string expected)
    {
        var machine = Machine(Enum.Parse<GuestArchitecture>(architecture), Enum.Parse<Accelerator>(accelerator));

        Assert.StartsWith(expected, Line(machine));
        if (machine.Architecture == GuestArchitecture.Arm64)
            Assert.Contains("console=ttyAMA0", Line(machine));
    }

    [Theory]
    [InlineData(nameof(GuestArchitecture.X64), nameof(Accelerator.Whpx), true)]
    [InlineData(nameof(GuestArchitecture.X64), nameof(Accelerator.Kvm), false)]
    [InlineData(nameof(GuestArchitecture.X64), nameof(Accelerator.Tcg), false)]
    [InlineData(nameof(GuestArchitecture.Arm64), nameof(Accelerator.Whpx), false)]
    public void An_x86_64_guest_under_WHPX_alone_never_turns_XSAVE_on(string architecture, string accelerator, bool expected)
    {
        var line = Line(Machine(Enum.Parse<GuestArchitecture>(architecture), Enum.Parse<Accelerator>(accelerator)));

        Assert.Equal(expected, line.Contains(" noxsave ", StringComparison.Ordinal));
    }

    private static Acceleration Choose(HostSystem system, GuestArchitecture guest, string? failure, Accelerator? requested = null) =>
        AcceleratorProbe.Choose(system, GuestArchitecture.X64, guest, requested, _ => failure, () => false);

    [Theory]
    [InlineData(nameof(HostSystem.Linux), nameof(Accelerator.Kvm))]
    [InlineData(nameof(HostSystem.MacOS), nameof(Accelerator.Hvf))]
    [InlineData(nameof(HostSystem.Windows), nameof(Accelerator.Whpx))]
    public void The_hosts_own_accelerator_is_used_when_it_works(string system, string accelerator)
    {
        var chosen = Choose(Enum.Parse<HostSystem>(system), GuestArchitecture.X64, failure: null);

        Assert.Equal(Enum.Parse<Accelerator>(accelerator), chosen.Accelerator);
        Assert.Null(chosen.WhyEmulated);
    }

    [Fact]
    public void Without_one_the_kernel_is_emulated_and_the_reason_is_said()
    {
        var broken = Choose(HostSystem.Linux, GuestArchitecture.X64, failure: "Could not access KVM kernel module");
        Assert.Equal(Accelerator.Tcg, broken.Accelerator);
        Assert.Contains("Could not access KVM", broken.WhyEmulated);
        Assert.Contains("usermod", broken.WhyEmulated);

        var foreign = Choose(HostSystem.Linux, GuestArchitecture.Arm64, failure: null);
        Assert.Equal(Accelerator.Tcg, foreign.Accelerator);
        Assert.Contains("arm64 kernel on an x86_64 machine", foreign.WhyEmulated);
    }

    [Fact]
    public void An_accelerator_asked_for_that_does_not_work_is_an_error()
    {
        Assert.Throws<ToolException>(() => Choose(HostSystem.Linux, GuestArchitecture.X64, "no", Accelerator.Kvm));
        Assert.Equal(Accelerator.Tcg, Choose(HostSystem.Linux, GuestArchitecture.X64, "no", Accelerator.Tcg).Accelerator);
    }

    [Fact]
    public void Hvf_on_an_intel_mac_that_is_a_virtual_machine_is_used_only_when_asked_for()
    {
        Acceleration In(GuestArchitecture host, Accelerator? requested = null) =>
            AcceleratorProbe.Choose(HostSystem.MacOS, host, host, requested, _ => null, () => true);

        var chosen = In(GuestArchitecture.X64);
        Assert.Equal(Accelerator.Tcg, chosen.Accelerator);
        Assert.Contains("virtual machine", chosen.WhyEmulated);
        Assert.Contains("--accel hvf", chosen.WhyEmulated);
        Assert.Equal(Accelerator.Hvf, In(GuestArchitecture.X64, Accelerator.Hvf).Accelerator);
        Assert.Equal(Accelerator.Hvf, In(GuestArchitecture.Arm64).Accelerator);
    }

    [Theory]
    [InlineData(0, "", null)]
    [InlineData(null, "", null)] // still running: it has its machine
    [InlineData(1, "failed to initialize kvm: No such file or directory\n", "failed to initialize kvm: No such file or directory")]
    [InlineData(1, "earlier\nWHPX: No accelerator found\nfailed to initialize whpx: No space left on device\n", "WHPX: No accelerator found; failed to initialize whpx: No space left on device")]
    [InlineData(1, "", "exit code 1")]
    public void A_probe_that_exits_with_an_error_is_an_accelerator_that_does_not_work(int? exitCode, string errors, string? says)
    {
        Assert.Equal(says, AcceleratorProbe.Judge(exitCode, errors));
    }

    private static QemuLocator Locator(HostSystem system, Dictionary<string, string> environment, params string[] files) =>
        new(system, GuestArchitecture.X64, name => environment.GetValueOrDefault(name), path => files.Contains(path.Replace('\\', '/')));

    [Fact]
    public void QEMU_is_found_on_the_path_and_where_each_system_installs_it()
    {
        Assert.Equal(
            "/usr/bin/qemu-system-x86_64",
            Locator(HostSystem.Linux, new() { ["PATH"] = "/bin:/usr/bin" }, "/usr/bin/qemu-system-x86_64").Find(GuestArchitecture.X64).Replace('\\', '/'));
        Assert.Equal(
            "/usr/libexec/qemu-kvm",
            Locator(HostSystem.Linux, [], "/usr/libexec/qemu-kvm").Find(GuestArchitecture.X64));
        Assert.Equal(
            "/opt/homebrew/bin/qemu-system-aarch64",
            Locator(HostSystem.MacOS, [], "/opt/homebrew/bin/qemu-system-aarch64").Find(GuestArchitecture.Arm64));
        Assert.Equal(
            "C:/Program Files/qemu/qemu-system-x86_64.exe",
            Locator(HostSystem.Windows, new() { ["ProgramFiles"] = "C:/Program Files" }, "C:/Program Files/qemu/qemu-system-x86_64.exe")
                .Find(GuestArchitecture.X64).Replace('\\', '/'));
    }

    [Fact]
    public void A_chosen_binary_or_directory_wins()
    {
        var files = new[] { "/q/qemu-system-aarch64", "/other/my-qemu" };

        Assert.Equal("/q/qemu-system-aarch64", Locator(HostSystem.Linux, new() { ["NBPF_QEMU"] = "/q" }, files).Find(GuestArchitecture.Arm64).Replace('\\', '/'));
        Assert.Equal("/other/my-qemu", Locator(HostSystem.Linux, [], files).Find(GuestArchitecture.Arm64, "/other/my-qemu"));
        Assert.Throws<ToolException>(() => Locator(HostSystem.Linux, [], files).Find(GuestArchitecture.X64, "/nowhere"));
    }

    [Theory]
    [InlineData(nameof(HostSystem.Linux), "apt install qemu-system-x86")]
    [InlineData(nameof(HostSystem.MacOS), "sudo port install qemu")] // the locator of these tests is on x86_64
    [InlineData(nameof(HostSystem.Windows), "winget install")]
    public void A_missing_QEMU_says_how_to_get_it(string system, string how)
    {
        var error = Assert.Throws<ToolException>(() => Locator(Enum.Parse<HostSystem>(system), []).Find(GuestArchitecture.X64));

        Assert.Contains(how, error.Message);
        Assert.Contains("qemu-system-x86_64", error.Message);
    }
}
